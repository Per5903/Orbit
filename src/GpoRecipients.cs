using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Op=GpoFlow.Op;
using Result=GpoAccessible.Result;

partial class Orbit {
    sealed class InviteEntry {
        public readonly string Name;
        public readonly int LocalSlot;
        public string Status="Ожидание";
        public bool Pending,Blocked;
        int revision,busy;
        public int Revision {get{return Volatile.Read(ref revision);}}
        public bool Enabled {get{return (Revision&1)!=0;}}
        public InviteEntry(string name,bool enabled,string[] accounts){
            if(!InviteNick(name)||accounts.Length<1)throw new ArgumentException();
            LocalSlot=Array.FindIndex(accounts,n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase));
            if(LocalSlot==0)throw new ArgumentException();
            Name=LocalSlot>0?accounts[LocalSlot]:name;
            revision=enabled?1:0;
        }
        public void Enable(bool value){
            if(value!=Enabled)Interlocked.Increment(ref revision);
        }
        public bool Current(int turn){return (turn&1)!=0&&turn==Revision;}
        public bool MayCheck {get{return Enabled&&!Blocked;}}
        public InviteEntry Copy(string[] accounts){return new InviteEntry(Name,Enabled,accounts);}
        public async Task<string> Probe(string room,Func<GpoFlow.Step,bool,Task<Result>> visit,CancellationToken cancel){
            if(Interlocked.CompareExchange(ref busy,1,0)!=0)return "Идёт проверка";
            try{return await CheckOnce(room,visit,cancel);}
            finally{Interlocked.Exchange(ref busy,0);}
        }
        async Task<string> CheckOnce(string room,Func<GpoFlow.Step,bool,Task<Result>> visit,CancellationToken cancel){
            var turn=Revision;
            if(!MayCheck)return Blocked?"Требуется сверка":"Выкл";
            var membership=new GpoFlow.Step(0,Op.NickMembership,-1,room,Name);
            var invite=new GpoFlow.Step(0,Op.NickInvite,-1,room,Name);
            Func<GpoFlow.Step,bool,Task<Result>> ask=async (step,send)=>{
                cancel.ThrowIfCancellationRequested();
                if(!Current(turn))return Result.Unsafe;
                var r=await visit(step,send);
                cancel.ThrowIfCancellationRequested();
                return Current(turn)?r:Result.Unsafe;
            };
            var member=await ask(membership,false);
            if(member==Result.Ready){Pending=false;return "В пати";}
            if(!Current(turn))return "Пауза";
            if(member!=Result.Missing){Blocked=true;return "Состав не подтверждён";}
            if(Pending)return "Приглашён · ждём";
            var ready=await ask(invite,false);
            if(ready==Result.Missing)return "Нет кнопки приглашения";
            if(!Current(turn))return "Пауза";
            if(ready!=Result.Ready){Blocked=true;return "Сверьте приглашение";}
            member=await ask(membership,false);
            if(member==Result.Ready)return "В пати";
            if(!Current(turn))return "Пауза";
            if(member!=Result.Missing){Blocked=true;return "Нужна сверка";}
            // Latch before dispatch. A toggle or late result cannot repeat a write.
            Pending=true;
            var sent=await ask(invite,true);
            if(sent!=Result.Done){Blocked=true;return "Доставка не подтверждена";}
            return "Приглашён · ждём";
        }
    }

    static string RecipientNick(string raw){
        string value=(raw??"").Trim();
        if(value.StartsWith("@"))value=value.Substring(1);
        return InviteNick(value)?value:"";
    }
    static bool AddRecipient(List<InviteEntry> list,string raw,string[] accounts){
        var nick=RecipientNick(raw);
        if(nick==""||accounts.Length==0||String.Equals(nick,accounts[0],StringComparison.OrdinalIgnoreCase)||
           list.Any(x=>String.Equals(x.Name,nick,StringComparison.OrdinalIgnoreCase)))return false;
        list.Add(new InviteEntry(nick,true,accounts));return true;
    }
    static FrameworkElement InviteEditor(Form form,List<InviteEntry> entries,List<TextBox> fields){
        var panel=new StackPanel();
        var rows=new StackPanel();
        var input=Field("",64);
        input.ToolTip="Введите точный ник Roblox с @ или без него";
        AutomationProperties.SetName(input,"Кого приглашать в пати");
        PreventSecretPaste(form,input,true);
        Func<string[]> aliases=()=>fields.Select(x=>Storage.NickOnly(x.Text)).ToArray();
        var hint=Wrapped("",12,Muted);
        Action refresh=null;
        refresh=delegate{
            rows.Children.Clear();
            foreach(var entry in entries){
                var item=entry;
                var check=new CheckBox{Content="@"+item.Name,IsChecked=item.Enabled,VerticalAlignment=VerticalAlignment.Center};
                var state=T(item.Enabled?"Вкл":"Выкл",12,item.Enabled?Mint:Muted);
                check.Click+=delegate{
                    item.Enable(check.IsChecked==true);
                    state.Text=item.Enabled?"Вкл":"Выкл";state.Foreground=B(item.Enabled?Mint:Muted);
                };
                var remove=IconButton("\uE8BB","Удалить @"+item.Name,delegate{entries.Remove(item);refresh();},"Transparent",Muted,13);
                Gap(rows,Split(check,Row(state,remove)),2);
            }
            hint.Text=entries.Count==0?"Пустой список — один сбор выбранной группы без повторов.":
                "Приглашения получат только отмеченные игроки. Игроки вне группы принимают сами.";
            hint.Foreground=B(Muted);
        };
        Action add=delegate{
            if(!AddRecipient(entries,input.Text,aliases())){
                hint.Text="Укажите уникальный @ник, отличный от ника лидера.";hint.Foreground=B("#FFC297");return;
            }
            input.Clear();refresh();input.Focus();
        };
        input.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;add();}};
        var buttons=Row(Btn("Добавить",add,"#514094"),Btn("Из группы",delegate{
            var names=aliases();
            foreach(var n in names.Skip(1))AddRecipient(entries,n,names);
            refresh();
        }));
        buttons.Margin=new Thickness(9,0,0,0);
        panel.Children.Add(Split(T("Кого приглашать в пати",14,White,true),T("Вход + пати",12,Mint)));
        Gap(panel,Split(input,buttons),10);
        Gap(panel,rows,4);
        Gap(panel,hint,5);
        refresh();
        return Framed(panel,"#1C1D2C",12,10);
    }

    bool watchingNames;
    readonly Dictionary<InviteEntry,TextBlock> inviteLabels=new Dictionary<InviteEntry,TextBlock>();
    static void RenderInvite(InviteEntry entry,TextBlock text){
        text.Text=!entry.Enabled?"Выкл":entry.Status;
        text.Foreground=B(!entry.Enabled?Muted:entry.Blocked?"#FFC297":entry.Pending?"#D6CAFF":Mint);
    }
    FrameworkElement LiveInvitations(InviteEntry[] entries){
        var row=new WrapPanel();
        foreach(var item in entries){
            var check=new CheckBox{IsChecked=item.Enabled,Content="@"+item.Name,VerticalAlignment=VerticalAlignment.Center};
            var status=T("",12,Mint);RenderInvite(item,status);
            inviteLabels[item]=status;
            check.Click+=delegate{
                item.Enable(check.IsChecked==true);RenderInvite(item,status);
            };
            var cell=Framed(Row(check,status),PanelBg,7,9);
            cell.Margin=new Thickness(0,0,7,5);row.Children.Add(cell);
        }
        return new ScrollViewer{Content=row,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=98};
    }
    async Task WatchNicknames(GpoWindow[] group,GpoTarget world,InviteEntry[] entries,string room,CancellationToken cancel){
        watchingNames=true;
        ReportLobby("Проверка пати   ·   лидер @"+group[0].Nick);
        Draw();
        while(true){
            cancel.ThrowIfCancellationRequested();
            foreach(var entry in entries){
                if(!entry.MayCheck)continue;
                int turn=entry.Revision;
                var port=new LobbyPort(group,TargetName(world),cancel,
                    ()=>entry.Current(turn)&&StopwatchGuard(),()=>{throw new InvalidOperationException();});
                Func<GpoFlow.Step,bool,Task<Result>> visit=async (step,send)=>{
                    if(!CurrentLobby(group,world))throw new OperationCanceledException();
                    if(!entry.Current(turn))return Result.Unsafe;
                    var reply=await LobbyCall(port,step,send,cancel);
                    if(!CurrentLobby(group,world))throw new OperationCanceledException();
                    return reply.ResultCode;
                };
                entry.Status=entry.LocalSlot>0?await CheckLocalNick(entry,group,room,turn,visit,cancel):
                    await entry.Probe(room,visit,cancel);
                TextBlock status;
                if(inviteLabels.TryGetValue(entry,out status))RenderInvite(entry,status);
                await Task.Delay(350,cancel);
            }
            if(entries.All(e=>e.Blocked)){
                ReportLobby("Контроль остановлен. Сверьте состав и приглашения в GPO вручную.");return;
            }
            await Task.Delay(12000,cancel);
        }
    }
    bool StopwatchGuard(){return System.Diagnostics.Stopwatch.GetTimestamp()<Interlocked.Read(ref freshUntil);}
}
