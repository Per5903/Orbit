using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;

partial class Orbit {
    enum InviteStage { Ready, NeedLeader, Waiting, Joined, Trading }
    static InviteStage InviteStatus(GpoGroup group,string leader,string member){
        if(!group.OnServer(member))return InviteStage.Waiting;
        if(group.Target==GpoTarget.TradeHub)return InviteStage.Trading;
        if(group.InTeam(member))return InviteStage.Joined;
        // A first manual invitation needs both players on the server. It is
        // not evidence that either player has entered the party.
        return group.OnServer(leader)?InviteStage.Ready:InviteStage.NeedLeader;
    }
    static List<Profile> GpoQueue(List<Profile> roster,GpoGroup group){
        // Keep the user's slot order within each section. Never enqueue the leader.
        return roster.Skip(1).OrderBy(p=>InviteStatus(group,roster[0].Key,p.Key)).ToList();
    }
    static bool InviteNick(string nick){
        return !String.IsNullOrEmpty(nick)&&nick.Length>=3&&Storage.Valid(nick)&&
            !Storage.Sensitive(nick)&&!nick.StartsWith("_")&&!nick.EndsWith("_")&&nick.Count(x=>x=='_')<=1;
    }
    static bool ConfirmedInvite(List<Profile> roster,GpoGroup group,GpoTarget target,string leader,
                                string key,string nick,bool confirmed){
        return confirmed&&roster.Count>=2&&roster.Count<=GroupLimit&&roster[0].Key==leader&&leader!=key&&
            group.Target==target&&InviteNick(nick)&&roster.Count(p=>p.Key==key)==1&&
            roster.Count(p=>String.Equals(p.Name,nick,StringComparison.OrdinalIgnoreCase))==1&&
            roster.Any(p=>p.Key==key&&p.Name==nick)&&InviteStatus(group,leader,key)==InviteStage.Ready;
    }
    bool CopyInviteNick(string nick){
        // Same opt-outs and conditional cleanup as a manual GPO code copy.
        if(Isolated||closedApp||!InviteNick(nick))return false;
        AttachPartyCleanup();
        var owner=new WindowInteropHelper(this).Handle;
        uint stamp;
        using(var value=new SecureString()){
            foreach(char c in nick)value.AppendChar(c);
            value.MakeReadOnly();
            if(!PartyClipboard.TrySet(owner,value,out stamp))return false;
        }
        partyOwner=owner;partyStamp=stamp;
        partyExpiry.Stop();partyExpiry.Interval=TimeSpan.FromSeconds(30);partyExpiry.Start();
        if(notice.Text==CodeCopied)notice.Text="";
        return true;
    }
    void GpoInviteList(){
        var roster=Roster(data);
        var target=gpoGroup.Target;
        var form=new Form(this,"Сбор пати",target==GpoTarget.TradeHub?"В Trade Hub отмечайте только вход на сервер.":
            "В окне лидера внизу экрана GPO откройте «Группа» → «Имя пользователя» → «Пригласить». Orbit показывает ваши отметки.");
        form.Width=574;
        var result=Wrapped(Isolated?"В демо копирование отключено.":"Сверьте @ник в самой игре. Если подпись отличается, укажите верный ник вручную в GPO.",13,"#D0C6EE");
        if(roster.Count<2){
            Gap(form.Body,Wrapped("Выберите лидера и хотя бы одного участника."),14);
        }else{
            string leader=roster[0].Key;
            string direction=target==GpoTarget.TradeHub?"Сверьте сервер с лидером.":
                !gpoGroup.OnServer(leader)||gpoGroup.Arrived<2?"На карточках лидера и участника отметьте «Я на сервере».":
                !gpoGroup.InTeam(leader)?"Когда приглашение примут, сверьте состав в GPO. Закройте список и отметьте «Я в пати» сначала у лидера, затем у участника.":
                "Отмечайте вступление после сверки состава в меню «Группа» в GPO.";
            var name=T("Лидер   @"+roster[0].Name,15,White,true);
            name.ToolTip=name.Text;
            Gap(form.Body,Framed(Col(Split(name,T(TargetName(target),12,Mint)),Wrapped(direction)),"#211E31",12,11),15,4);
            int generation=gpoGroup.WatchGeneration;
            bool available=gpoGroup.Active&&target!=GpoTarget.TradeHub&&plan==null&&!LobbyBusy;
            var watch=new CheckBox{Content="Следить за составом",IsChecked=gpoGroup.Watching,
                IsEnabled=available,VerticalAlignment=VerticalAlignment.Center};
            var choose=new ComboBox{Width=232,Height=34,IsEnabled=available,VerticalContentAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(choose,"Кого приглашать в пати");
            choose.Items.Add("Все участники");
            foreach(var member in roster.Skip(1))choose.Items.Add("@"+member.Name);
            choose.SelectedIndex=Math.Max(0,roster.FindIndex(p=>p.Key==gpoGroup.WatchTarget));
            Gap(form.Body,Split(watch,choose),10);
            Gap(form.Body,Wrapped(!available?"Слежение доступно после запуска группы вне Trade Hub.":
                "Вручную отмечайте приглашения и вступления. Orbit сам ничего не отправляет.",12),6);
            var rows=new StackPanel();form.Body.Children.Add(rows);
            Func<bool> current=()=>!closedApp&&generation==gpoGroup.WatchGeneration&&target==gpoGroup.Target&&
                Roster(data).SequenceEqual(roster)&&!LobbyBusy&&plan==null&&partyRoute==PartyRoute.Gpo&&FivePlace==GpoPlace;
            Action refresh=null;
            refresh=delegate{
            rows.Children.Clear();
            if(gpoGroup.Watching)Gap(rows,Wrapped(WatchHint(roster,gpoGroup),12,Mint),10);
            foreach(var p in GpoQueue(roster,gpoGroup)){
                string key=p.Key,nick=p.Name;
                var stage=InviteStatus(gpoGroup,leader,key);
                bool sent=gpoGroup.Invited(key);
                if(gpoGroup.Watching&&(!gpoGroup.Watched(key)||stage==InviteStage.Joined))continue;
                var state=stage==InviteStage.Ready?(sent?"Приглашён · ждём ответа":"Сверьте состав в игре"):stage==InviteStage.Joined?"В пати":
                    stage==InviteStage.Waiting?"Ждём входа":stage==InviteStage.Trading?"На сервере":"Ждём лидера";
                var title=T("@"+nick,14,White,true);
                title.ToolTip=title.Text;
                var info=Col(title,T(state,12,stage==InviteStage.Ready?Mint:Muted));
                FrameworkElement row=info;
                if(stage==InviteStage.Ready&&!sent&&InviteNick(nick)){
                    // Read-only label + explicit check. No free-text box for credentials,
                    // display names or usernames outside this exact roster.
                    var verified=new CheckBox{Content="Сверил",VerticalAlignment=VerticalAlignment.Center,IsEnabled=!Isolated};
                    AutomationProperties.SetName(verified,"Сверил ник @"+nick+" в GPO");
                    var copy=Btn("Копировать",delegate{
                        if(Isolated||!current()||gpoGroup.Invited(key)||
                           !CanMarkGpo(roster[0],LinkedKey(roster[0]))||!CanMarkGpo(p,LinkedKey(p))||
                            !ConfirmedInvite(Roster(data),gpoGroup,target,leader,key,nick,verified.IsChecked==true)){
                            result.Text="Состав или отметки изменились. Закройте список и откройте его заново.";
                            return;
                        }
                        bool copied=CopyInviteNick(nick);
                        result.Text=copied?"Ник @"+nick+" скопирован без @ на 30 секунд. Вставьте его в игре.":"Буфер Windows занят. Повторите вручную.";
                        if(copied)verified.IsChecked=false;
                    },"#433861","#E6DFFF");
                    copy.IsEnabled=false;copy.FontSize=12;
                    AutomationProperties.SetName(copy,"Скопировать ник @"+nick+" без знака @");
                    verified.Checked+=delegate{copy.IsEnabled=!Isolated;};
                    verified.Unchecked+=delegate{copy.IsEnabled=false;};
                    row=Split(info,Row(verified,copy));
                }
                if(gpoGroup.Watching&&stage==InviteStage.Ready){
                    var joined=Btn("Уже в пати",delegate{
                        if(!current()||!CanMarkGpo(p,LinkedKey(p))||!CanMarkGpo(roster[0],LinkedKey(roster[0]))||
                           gpoGroup.InTeam(key)||!gpoGroup.MarkTeam(key,LinkedKey(p),leader)){
                            result.Text="Состав изменился. Откройте список заново.";return;
                        }
                        result.Text="Вступление отмечено вручную. При выходе снимите отметку «В пати» на карточке.";
                        refresh();
                    },"#21403D",Mint);
                    joined.IsEnabled=!Isolated&&gpoGroup.InTeam(leader);
                    joined.Margin=new Thickness(8,0,0,0);
                    var actions=Row(joined);
                    if(!sent){
                        var note=Btn("Отметить приглашение",delegate{
                            if(!current()||!CanMarkGpo(p,LinkedKey(p))||!CanMarkGpo(roster[0],LinkedKey(roster[0]))||
                               !gpoGroup.NoteInvite(leader,key,LinkedKey(p))){
                                result.Text="Состав изменился. Откройте список заново.";return;
                            }
                            result.Text="Вы отметили приглашение. Orbit ничего не отправляет.";
                            refresh();
                        });
                        note.ToolTip="Нажмите после ручной отправки в GPO.";
                        note.IsEnabled=!Isolated;actions.Children.Insert(0,note);
                    }else{
                        var ended=Btn("Отказ или истёк срок",delegate{
                            if(!current()||!CanMarkGpo(p,LinkedKey(p))||!CanMarkGpo(roster[0],LinkedKey(roster[0]))||
                               !gpoGroup.EndInvite(leader,key,LinkedKey(p))){
                                result.Text="Состав изменился. Откройте список заново.";return;
                            }
                            result.Text="Отметка снята. Перед новым приглашением проверьте состав в GPO.";
                            refresh();
                        });
                        ended.IsEnabled=!Isolated;actions.Children.Insert(0,ended);
                    }
                    actions.HorizontalAlignment=HorizontalAlignment.Right;
                    var content=Col(row);Gap(content,actions,7);row=content;
                }
                Gap(rows,Framed(row,PanelBg,10,10),7);
            }
            if(gpoGroup.Watching&&roster.Skip(1).Any(p=>gpoGroup.Watched(p.Key)&&gpoGroup.InTeam(p.Key)))
                Gap(rows,Wrapped("Если игрок вышел, снимите «В пати» на его карточке. Он снова появится здесь.",12),8);
            };
            Action change=delegate{
                if(!current()||choose.SelectedIndex<0||!gpoGroup.SetWatch(roster,watch.IsChecked==true,
                    choose.SelectedIndex==0?null:roster[choose.SelectedIndex].Key)){
                    result.Text="Состав изменился. Откройте список заново.";return;
                }
                refresh();
            };
            watch.Click+=delegate{change();};
            choose.SelectionChanged+=delegate{change();};
            refresh();
            Gap(form.Body,result,12);
        }
        Gap(form.Body,Wrapped("Roblox Party в меню Chat → Start Party ведёт отдельный состав. Вступление в пати GPO проверяйте в самой игре.",12),12);
        var close=Btn("Закрыть",form.Close);
        close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        Gap(form.Body,close,16);form.ShowDialog();
        if(!closedApp&&!Isolated&&tab==FiveTab)Draw();
    }

    static void GpoInviteTests(Action<bool,string> check){
        var roster=Enumerable.Range(1,5).Select(i=>new Profile{Key="member"+i,Name="Mock_"+i}).ToList();
        var group=new GpoGroup();
        group.SetTarget(GpoTarget.FirstSea);
        for(int i=1;i<=5;i++)group.Add("member"+i,i+"-123");
        group.MarkServer("member3","3-123","member1");
        check(InviteStatus(group,"member1","member3")==InviteStage.NeedLeader,"GPO invitations wait for the leader");
        group.MarkServer("member1","1-123","member1");
        check(ConfirmedInvite(roster,group,GpoTarget.FirstSea,"member1","member3","Mock_3",true)&&
            !ConfirmedInvite(roster,group,GpoTarget.FirstSea,"member1","member3","Mock_3",false)&&
            !ConfirmedInvite(roster,group,GpoTarget.FirstSea,"member1","member3","Mock_4",true)&&
            !group.MarkTeam("member3","3-123","member1")&&group.PartyCount==0,
            "The reviewed first invitation is available before anyone is marked in the party");
        group.MarkTeam("member1","1-123","member1");
        group.MarkServer("member4","4-123","member1");
        group.MarkTeam("member4","4-123","member1");
        group.MarkServer("member5","5-123","member1");
        check(GpoQueue(roster,group).Select(x=>x.Key).SequenceEqual(new[]{"member3","member5","member2","member4"}),
            "GPO queue excludes leader, preserves slot order and separates pending and joined players");
        Func<string,string,bool,bool> can=(key,nick,ok)=>ConfirmedInvite(roster,group,GpoTarget.FirstSea,"member1",key,nick,ok);
        check(can("member3","Mock_3",true)&&!can("member3","Mock_3",false)&&!can("member3","Mock_4",true)&&
            !can("member2","Mock_2",true)&&!can("member1","Mock_1",true)&&!can("member4","Mock_4",true),
            "Only the reviewed pending GPO nickname is eligible");
        check(!InviteNick("Mock:fake")&&!InviteNick("@Mock_3")&&!InviteNick("x\ny")&&!InviteNick("x__x")&&!InviteNick(new string('x',21)),
            "No arbitrary input, separators, links or credentials in GPO nickname copy");
        group.SetTarget(GpoTarget.TradeHub);
        check(!can("member3","Mock_3",true)&&GpoQueue(new List<Profile>(),group).Count==0,
            "Stale GPO queue and empty roster are inert");
    }
}
