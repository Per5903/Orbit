using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    static string RouteLabel(PartyRoute mode){
        return mode==PartyRoute.Leader?"К лидеру":mode==PartyRoute.Gpo?"GPO":mode==PartyRoute.Invite?"Приватка":"Обычная игра";
    }
    string PartyCaption(List<Profile> roster,Journey run){
        if(run!=null)return "Шаг "+(run.Index+1)+" из "+run.Steps.Count+"    ·    @"+run.Current.Account.Name;
        if(roster.Count<2)return "Добавьте от двух до шести своих карточек.";
        if(partyRoute==PartyRoute.Gpo&&!gpoGroup.Active&&lobbyMode!=LobbyMode.Off)return LobbyTitle(lobbyMode)+"   ·   "+GpoTargetLabel()+"   ·   @"+roster[0].Name;
        if(partyRoute==PartyRoute.Gpo&&gpoGroup.Active)return "Лидер  @"+roster[0].Name+"    ·    "+GpoTargetLabel();
        if(seen.Count>0)return "Игра уже открыта. Новая группа не запустится.";
        if(partyRoute==PartyRoute.Invite&&partyLink=="")return "Добавьте новое приглашение Roblox.";
        return RouteLabel(partyRoute)+"    ·    Лидер  @"+(partyRoute==PartyRoute.Leader?partyLeaderName:roster[0].Name);
    }
    FrameworkElement PartyButtons(List<Profile> roster,Journey run,bool editable,Button pick){
        if(LobbyBusy)return Btn(watchingNames?"Остановить контроль":"Остановить автовход",StopLobby,"#492D3C","#FFC6CD");
        if(run==null&&gpoGroup.Active)return Btn("Завершить группу",EndGpoGroup,"#393251","#E6DAFF");
        if(run!=null){
            var stop=Btn("Остановить",()=>EndJourney(false),"#492D3C","#FFC6CD");
            var resume=Btn(run.Stopped||run.Opened==null?"Продолжить":"К странице",ContinueJourney,"#4A3E74","#E4DBFF");
            resume.IsEnabled=!pausedByUser&&!LaunchBusy;
            return Row(stop,resume);
        }
        var launch=LabelButton("\uE768","Запустить  ·  "+roster.Count,StartParty,"#7057EE");
        launch.IsEnabled=editable&&!pausedByUser&&seen.Count==0&&ValidRoster(roster)&&
            (partyRoute!=PartyRoute.Invite||partyLink!="")&&(partyRoute!=PartyRoute.Leader||partyLeaderName!="");
        launch.ToolTip="Запуск по одному после подтверждения предыдущего подключения. Уже открытые клиенты блокируют старт.";
        return Row(pick,launch);
    }
    void PartySelector(StackPanel top,List<Profile> roster,bool editable){
        var routeRow=Row();
        foreach(PartyRoute value in Enum.GetValues(typeof(PartyRoute))){
            PartyRoute route=value;
            var button=Btn(RouteLabel(route),()=>ChoosePartyRoute(route),route==partyRoute?"#483970":Line,route==partyRoute?"#F5F0FF":"#CCC9DE");
            button.IsEnabled=editable&&(route!=PartyRoute.Leader||roster.Count>1);
            button.Padding=new Thickness(10,6,10,6);button.FontSize=13;
            if(routeRow.Children.Count>0)button.Margin=new Thickness(6,0,0,0);
            if(gpoGroup.Active||LobbyBusy)button.IsEnabled=false;
            routeRow.Children.Add(button);
        }
        var choose=Btn("Сменить лидера",ChangePartyLeader,Line,"#D8CEFF");
        choose.FontSize=13;choose.IsEnabled=editable&&roster.Count>1&&partyMembers.Count==0&&!gpoGroup.Active;
        var versions=Btn(partyBuilds.Count==0?"Версии Player":"Версии · "+partyBuilds.Count,SelectPartyBuilds,Line,"#D8CEFF");
        versions.FontSize=13;versions.IsEnabled=choose.IsEnabled&&seen.Count==0;
        versions.ToolTip="Выбор установленной сборки на один запуск, если Roblox обновляется при смене аккаунта.";
        var controls=Split(routeRow,Row(versions,choose));Gap(top,controls,10);
        if(partyRoute==PartyRoute.Gpo){
            PartyCodeButtons(top);
            if(!gpoGroup.Active&&seen.Count==1)SingleMenuPanel(top);
        }
    }
    FrameworkElement PartyEcoOption(bool editable){
        if(partyMembers.Count>0)return Btn("Снять экономию",StopPartySavings,"#393251","#E6DAFF");
        if(gpoGroup.Active&&partyRoute==PartyRoute.Gpo&&plan==null){
            var apply=Btn("Экономия в игре",EnableWorldEconomy,"#393251","#E6DAFF");
            apply.ToolTip="После перехода в мир отметьте вход лидера и участников. Затем включите экономию для свёрнутых окон.";
            apply.IsEnabled=editable&&gpoGroup.Arrived>=2;
            return apply;
        }
        var eco=new CheckBox{Content="Экономия фона",IsChecked=partyEconomy,Foreground=B(White),IsEnabled=editable&&partyMembers.Count==0};
        eco.ToolTip="До отключения разрешает мягкую экономию для подтверждённых участников. Лидер и активное окно без ограничений. Кроме GPO, фон сворачивается однократно при переключении к другому участнику.";
        eco.Click+=delegate{partyEconomy=eco.IsChecked==true;};
        return eco;
    }
    void PartyFooter(List<Profile> roster,Journey run,bool editable){
        if(run!=null&&run.GroupRun){DrawPartyStatus(run);return;}
        string hint=partyRoute==PartyRoute.Leader?"После входа лидера выберите Join на его странице с каждой карточки.":
            partyRoute==PartyRoute.Gpo?GpoHint():partyRoute==PartyRoute.Invite?
                (partyLink!=""?"Приглашение действует для одной группы. Проверьте согласие владельца сервера.":"Для новой группы вставьте ссылку через «Приватка»."):
                "Для общего сервера используйте «К лидеру» или «Приватка». Лидер и активная игра сохраняют приоритет.";
        Gap(cards,Wrapped(hint,12),9);
    }
    void PartyCodeButtons(StackPanel body){
        lobbyLine=null;inviteLabels.Clear();
        if(LobbyBusy){
            lobbyLine=Wrapped(lobbyStatus==""?"Проверяем окна GPO…":lobbyStatus,13,"#CDC4FF");
            Gap(body,lobbyLine,10);
            if(watchingNames&&lobbyNames!=null)Gap(body,LiveInvitations(lobbyNames.Recipients),7);
            return;
        }
        var add=Btn(HasPartyCode?"Изменить код":"Ввести код",EditPartyCode);
        var copy=Btn("Копировать",CopyPartyCode,"#403762","#E9E0FF");copy.IsEnabled=HasPartyCode;
        var reset=Btn("Забыть",ClearPartyCode);reset.IsEnabled=HasPartyCode;
        var dest=Btn(GpoTargetLabel()+"  ▾",ChooseGpoTarget,"#413665","#F2EBFF");
        dest.IsEnabled=plan==null;
        var invites=Btn("Сбор пати",GpoInviteList,"#21403D",Mint);
        invites.IsEnabled=Roster(data).Count>1;
        foreach(var b in new[]{add,copy,reset,invites,dest}){b.Padding=new Thickness(9,6,9,6);b.FontSize=13;}
        var mode=Btn(LobbyTitle(lobbyMode)+"  ▾",LobbySettings,lobbyMode!=LobbyMode.Off?"#594496":"#35314B","#ECE5FF");
        mode.FontSize=13;mode.Padding=new Thickness(9,6,9,6);
        mode.ToolTip="Автовход и приглашения через доступные Windows элементы GPO. Экспериментальная функция.";
        if(gpoGroup.Active)mode.Visibility=Visibility.Collapsed;
        Gap(body,Split(Row(add,copy,reset),Row(dest,mode,invites)),8);
        if(lobbyStatus!="")Gap(body,Wrapped(lobbyStatus,12,"#D6C9FF"),7);
    }
    void DrawPartyStatus(Journey run){
        var body=new StackPanel();
        var label=T(RouteLabel(run.Route)+"    ·    "+(run.Index+1)+" / "+run.Steps.Count,15,White,true);
        var stop=Btn("Остановить очередь",()=>EndJourney(false),"#432C3D","#FFC2C9");
        if(tab==FiveTab)stop.Visibility=Visibility.Collapsed;
        body.Children.Add(Split(label,stop));
        bool unavailable=run.Stopped&&queuePhase==Browser.GameUnavailable;
        Gap(body,Wrapped(unavailable?UnavailableNotice(run.Place):
            run.Stopped&&queuePhase=="resource-wait"?resourceWaitStop:
            run.Stopped&&queuePhase!="gpo-unsupported"?"Остановлено. Проверьте сайт и игру перед продолжением.":run.Current.Help,13,"#C5BCD8"),8);
        if(!unavailable&&run.Route==PartyRoute.Gpo)Gap(body,Wrapped(lobbyMode==LobbyMode.Off?
            "Дождитесь загрузки всех меню. Затем выберите общее направление в каждом окне.":
            "После загрузки всех меню Orbit проверит окна и начнёт автовход. Оставьте Player развёрнутым.",12),7);
        Gap(cards,Framed(body,PanelBg,14,13),10);
    }
    void ChangePartyLeader(){
        if(PlayingBusy())return;
        if(partyMembers.Count>0||gpoGroup.Active){notice.Text="Для новой группы меняйте лидера до открытия окон.";return;}
        var roster=Roster(data);
        var f=new Form(this,"Лидер группы","Лидер начинает игру первым. Его окно защищено от ограничений группы.");
        foreach(var member in roster){
            var choose=Btn("@"+member.Name,delegate{
                if(member!=roster[0]){
                    roster.Remove(member);roster.Insert(0,member);
                    var next=data.CopyProfiles();next.FiveKeys=roster.Select(x=>x.Key).ToList();WriteFive(next);
                    ForgetLobby();gpoGroup.ClearMarks();partyLeaderName="";if(partyRoute==PartyRoute.Leader)partyRoute=PartyRoute.Game;
                }
                f.Close();Draw();
            },member==roster[0]?"#45346C":Line);
            Gap(f.Body,choose,8);
        }
        f.ShowDialog();
    }
    void ChoosePartyRoute(PartyRoute route){
        if(PlayingBusy())return;
        var roster=Roster(data);string nick="",relative="";
        if(route==PartyRoute.Invite&&Isolated){notice.Text="Приглашения доступны в обычном режиме.";return;}
        if(route==PartyRoute.Leader){
            if(roster.Count<2)return;
            var form=new Form(this,"К лидеру","Проверьте настоящий @ник первого игрока. Подпись в Orbit может отличаться. Кнопка Join доступна с разрешения лидера.");
            var field=form.Input("Ник на сайте Roblox",roster[0].Name,21);
            PreventSecretPaste(form,field,true);
            if(!form.Run(delegate{
                nick=Storage.NickOnly(field.Text);
                if(nick==""||roster.Skip(1).Any(x=>String.Equals(x.Name,nick,StringComparison.OrdinalIgnoreCase))){
                    form.Warn("Укажите уникальный ник лидера.");return false;
                }
                return true;
            },"Подтвердить"))return;
        }else if(route==PartyRoute.Invite){
            var form=new Form(this,"Приватный сервер","Вставьте приглашение с www.roblox.com. Оно действует в Orbit для одного запуска, до 15 минут. WebView2 может сохранить адрес в истории сайта.");
            var field=new PasswordBox{Background=B("#13151E"),Foreground=B(White),Padding=new Thickness(9),MaxLength=512};
            System.Windows.Automation.AutomationProperties.SetName(field,"Ссылка на приватный сервер Roblox");
            Gap(form.Body,field,14);
            Gap(form.Body,Wrapped("Игра   ·   "+PlaceLabel(data,FivePlace)+". Сверьте её на сайте перед входом. Владелец сервера должен дать доступ каждому профилю.",13),11);
            try{
                if(!form.Run(delegate{
                    string error;
                    if(!PartyInvite.TryParse(field.Password.Trim(),FivePlace,out relative,out error)){form.Warn(error);return false;}
                    return true;
                },"Использовать"))return;
            }finally{field.Clear();}
        }else if(route==PartyRoute.Gpo&&FivePlace!=GpoPlace){
            var next=data.CopyProfiles();next.FivePlace=GpoPlace;WriteFive(next);
        }
        if(route!=PartyRoute.Gpo){ForgetLobby();ResetPartyCode();gpoGroup.Clear();}
        partyLink=relative;partyLeaderName=nick;partyRoute=route;
        partyLinkTime=elapsed.Elapsed.TotalSeconds;
        Draw();
    }
}
