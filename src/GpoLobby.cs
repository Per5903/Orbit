using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Op=GpoFlow.Op;
using Result=GpoAccessible.Result;
using MenuCheck=GpoAccessible.MenuCheck;

// Shared by the read-only compatibility check and the ordinary menu step.
internal static class GpoMenu {
    internal static readonly string[] Panels={"Grand Piece Online","Main Menu"};
    internal static readonly string[] Buttons={"Private Servers","Private Servers / Friends Join"};
    internal static string Player(string nick){return "Player: @"+nick;}
    internal static string Reason(MenuCheck result){
        switch(result){
            case MenuCheck.NoControls:return "Windows не видит доступных элементов внутри окна GPO.";
            case MenuCheck.NoPanel:return "В окне GPO не найдена доступная панель главного меню.";
            case MenuCheck.NoPlayer:return "В главном меню GPO не удалось подтвердить ник текущего игрока.";
            case MenuCheck.NoButton:return "В меню GPO нет доступной кнопки Private Servers.";
            case MenuCheck.Ambiguous:return "В меню GPO несколько совпадений. Однозначный выбор невозможен.";
            case MenuCheck.Ready:return "Меню GPO доступно.";
            default:return "Не удалось проверить окно GPO. Проверьте, что оно открыто и отвечает.";
        }
    }
}

partial class Orbit {
    enum LobbyMode { Off, Server, Team }
    LobbyMode lobbyMode;
    LobbyNames lobbyNames,preparedNames;
    CancellationTokenSource gpoStop,menuStop;
    bool LobbyBusy {get{return gpoStop!=null;}}
    string lobbyStatus="";
    GpoWindow[] activeLobby;
    long freshUntil;
    static bool CanMinimizePeer(bool watching,int main,int slot){
        return watching&&main>0&&slot>0&&slot!=main;
    }
    void CheckLobbyState(){
        if(menuStop!=null&&(plan==null||!StillChecking(plan,plan.Index)))menuStop.Cancel();
        if(!LobbyBusy||activeLobby==null)return;
        if(!CurrentLobby(activeLobby,gpoGroup.Target)){StopLobby();return;}
        for(int i=0;i<activeLobby.Length;i++){
            // Keep checking every enrolled identity, but the observer only
            // needs the two windows participating in this invitation visible.
            if(!activeLobby[i].Same(CanMinimizePeer(watchingMain,lobbyNames.MainSlot,i))){StopLobby();return;}
        }
        Interlocked.Exchange(ref freshUntil,Stopwatch.GetTimestamp()+4L*Stopwatch.Frequency);
    }
    TextBlock lobbyLine;
    Task activeRead;
    sealed class LobbyNames {
        readonly string[] keys,names,accounts;
        public readonly int MainSlot;
        public LobbyNames(IList<Profile> list,string[] aliases=null,int mainSlot=0){
            if(mainSlot<0||mainSlot!=0&&mainSlot>=list.Count)throw new ArgumentException();
            MainSlot=mainSlot;
            keys=list.Select(p=>p.Key).ToArray();names=list.Select(p=>p.Name).ToArray();
            if(aliases!=null&&(aliases.Length!=keys.Length||aliases.Any(n=>!InviteNick(n))||
                aliases.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=keys.Length))throw new ArgumentException();
            accounts=aliases==null?names:aliases.ToArray();
        }
        public string Actual(string key){
            int index=Array.IndexOf(keys,key);
            return index<0?"":accounts[index];
        }
        public bool Same(IList<Profile> list){
            return list!=null&&keys.SequenceEqual(list.Select(p=>p.Key))&&names.SequenceEqual(list.Select(p=>p.Name));
        }
        public bool Contains(string key){return Array.IndexOf(keys,key)>=0;}
    }
    bool LobbyCard(string key){return lobbyNames!=null&&lobbyNames.Contains(key);}
    static bool CanUseLobby(LobbyMode mode,GpoTarget target){
        return mode==LobbyMode.Off||mode==LobbyMode.Server&&target!=GpoTarget.InGame||
            mode==LobbyMode.Team&&(target==GpoTarget.FirstSea||target==GpoTarget.SecondSea);
    }
    static string LobbyTitle(LobbyMode mode){
        return mode==LobbyMode.Team?"Вход + пати":mode==LobbyMode.Server?"Автовход":"Авто · выкл";
    }
    void LobbySettings(){
        if(PlayingBusy()||partyRoute!=PartyRoute.Gpo||gpoGroup.Active)return;
        var f=new Form(this,"Автовход в GPO","Выберите режим для этой группы. Перед запуском Orbit попросит подтвердить состав.");
        f.Width=590;
        var title=Split(T(GpoTargetLabel(),15,White,true),T(HasPartyCode?"Код готов":"Нужен код",13,HasPartyCode?Mint:"#FFCE91"));
        Gap(f.Body,Framed(title,"#211E31",12,11),15,4);
        var list=Roster(data);var fields=new List<TextBox>();
        var section=new StackPanel();
        foreach(var p in list){
            var field=Field(preparedNames!=null&&preparedNames.Same(list)?preparedNames.Actual(p.Key):p.Name,21);
            field.Width=189;field.FontSize=13;
            PreventSecretPaste(f,field,true);fields.Add(field);
            System.Windows.Automation.AutomationProperties.SetName(field,"Ник в GPO для @"+p.Name);
            Gap(section,Split(T("@"+p.Name,13,White,true),field),6);
        }
        var names=new Expander{Header="Ники в игре   ·   "+list.Count,Content=section,Foreground=B(White),Padding=new Thickness(4)};
        names.ToolTip="При несовпадении подписи задайте настоящий @ник для этого запуска. Карточка не изменится.";
        Gap(f.Body,names,12,4);
        Gap(f.Body,Wrapped("Если подпись отличается от @ника в игре, укажите его выше только для этого запуска.",12),4,2);
        int mainSlot=lobbyMode==LobbyMode.Team&&preparedNames!=null&&preparedNames.Same(list)?preparedNames.MainSlot:0;
        foreach(LobbyMode m in new[]{LobbyMode.Off,LobbyMode.Server,LobbyMode.Team}){
            if(m==LobbyMode.Team&&CanUseLobby(m,gpoGroup.Target)&&ValidRoster(list)){
                var panel=new StackPanel();
                var options=new WrapPanel();
                var choices=new List<Button>();
                var help=Wrapped("",12,"#CCC8E4");
                Func<int,string> nick=slot=>Storage.NickOnly(fields[slot].Text);
                Action<int> select=slot=>{
                    mainSlot=slot;
                    for(int i=0;i<choices.Count;i++)choices[i].Background=B(i==slot?"#564391":"#292B3B");
                    help.Text=slot==0?"Выберите основу, чтобы лидер снова пригласил её после выхода из пати.":
                        "@"+nick(0)+"  →  @"+nick(slot)+"   ·   Одно приглашение после каждого подтверждённого выхода. Основа примет его автоматически.";
                };
                for(int i=0;i<list.Count;i++){
                    int slot=i;
                    var item=Btn(i==0?"Выкл":"@"+list[i].Name,()=>select(slot));
                    item.FontSize=12;item.Padding=new Thickness(10,6,10,6);item.Margin=new Thickness(0,0,6,5);
                    options.Children.Add(item);choices.Add(item);
                }
                for(int i=0;i<fields.Count;i++){
                    int slot=i;
                    if(i>0)choices[i].Content="@"+nick(i);
                    fields[i].TextChanged+=delegate{
                        if(slot>0)choices[slot].Content="@"+nick(slot);
                        select(mainSlot);
                    };
                }
                select(mainSlot);
                panel.Children.Add(Split(T("Возвращать основу в пати",14,White,true),T("Только для «Вход + пати»",12,Mint)));
                Gap(panel,options,9);Gap(panel,help,2);
                Gap(f.Body,Framed(panel,"#1C1D2C",12,10),14,2);
            }
            LobbyMode pick=m;
            var hint=m==LobbyMode.Off?"Ввод кода, выбор мира и приглашения вручную.":
                m==LobbyMode.Server?"Сначала лидер, затем остальные. Сверка сервера по ID.":
                "В First Sea или Second Sea лидер приглашает каждого по @нику. Участники принимают только от него.";
            var button=Btn("",delegate{
                if(pick!=LobbyMode.Off){
                    if(!ValidRoster(list)||!list.SequenceEqual(Roster(data))){
                        f.Warn("Сначала выберите 2–5 карточек.");return;
                    }
                    try{preparedNames=new LobbyNames(list,fields.Select(x=>Storage.NickOnly(x.Text)).ToArray(),pick==LobbyMode.Team?mainSlot:0);}
                    catch(ArgumentException){names.IsExpanded=true;f.Warn("Укажите разные @ники Roblox, без лишних символов.");return;}
                }else preparedNames=null;
                lobbyMode=pick;f.Close();Draw();
            },m==lobbyMode?"#3D3265":PanelBg);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new Thickness(12,10,12,10);
            button.Content=Col(T(m==LobbyMode.Off?"Вручную":LobbyTitle(m),15,White,true),Wrapped(hint,13,"#CDC8DF"));
            button.IsEnabled=CanUseLobby(m,gpoGroup.Target);
            System.Windows.Automation.AutomationProperties.SetName(button,LobbyTitle(m));
            Gap(f.Body,button,8);
        }
        Gap(f.Body,Wrapped("Нужны доступные Windows элементы меню, точные @ники и ID сервера. Если игра рисует только картинку, Orbit остановится. Совместимость с GPO пока не подтверждена.",13,"#EEC284"),15);
        var close=Btn("Закрыть",f.Close);close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        Gap(f.Body,close,13);f.ShowDialog();
    }
    bool LobbyReady(List<Profile> list){
        if(partyRoute!=PartyRoute.Gpo||lobbyMode==LobbyMode.Off)return true;
        if(!HasPartyCode||!CanUseLobby(lobbyMode,gpoGroup.Target)){
            notice.Text="Для автовхода введите код и выберите подходящий мир.";return false;
        }
        if(!ValidRoster(list)||preparedNames==null||!preparedNames.Same(list)||list.Any(p=>!InviteNick(preparedNames.Actual(p.Key)))){
            notice.Text="Сверьте настоящие @ники всех участников в карточках.";return false;
        }
        if(activeRead!=null&&!activeRead.IsCompleted){
            notice.Text="Предыдущее обращение к окну ещё не завершено.";return false;
        }
        return true;
    }
    void StopLobby(){
        if(singleMenuStop!=null)singleMenuStop.Cancel();
        if(menuStop!=null)menuStop.Cancel();
        if(gpoStop!=null&&!gpoStop.IsCancellationRequested)gpoStop.Cancel();
    }
    void ForgetLobby(){
        StopLobby();lobbyMode=LobbyMode.Off;lobbyNames=preparedNames=null;lobbyStatus="";
    }
    void EndGpoGroup(){
        if(plan!=null)return;
        ForgetLobby();ClearPreviousMembers();gpoGroup.Clear();ResetPartyCode();Draw();
        notice.Text="Сопровождение завершено. Код и отметки удалены. Игры остались открыты.";
    }
    bool ConfirmedGpo(Profile p,string key){
        int id;string owner;SiteGame game;
        return p!=null&&LaunchFlight.Strong(key)&&LobbyCard(p.Key)&&gpoGroup.Bound(p.Key,key)&&
            key==LinkedKey(p)&&seen.TryGetValue(key,out id)&&labels.TryGetValue(key,out owner)&&owner==p.Key&&
            gameLinks.TryGetValue(key,out game)&&game.Owner==p.Key&&game.NativeIdentity==key&&game.Place==GpoPlace&&
            !game.Evidence.Duplicate&&!game.Evidence.RateLimited;
    }
    bool CurrentLobby(GpoWindow[] group,GpoTarget world){
        if(Isolated||testingMode||closedApp||closingPrompt||!IsEnabled||!LobbyBusy||gpoStop.IsCancellationRequested||
            pausedByUser||playerDialogOpen||!goodSnapshot||elapsed.Elapsed.TotalSeconds-snapshotAt>5||!HasPartyCode||
            plan!=null||sampling!=null||comparison!=null||sessions.Count!=0||LaunchBusy||
            gpoGroup.Target!=world||partyRoute!=PartyRoute.Gpo||FivePlace!=GpoPlace||lobbyNames==null)return false;
        var roster=Roster(data);
        if(!lobbyNames.Same(roster)||!ValidRoster(roster)||roster.Count!=seen.Count||group.Length!=roster.Count)return false;
        for(int i=0;i<group.Length;i++){
            var w=group[i];var p=roster[i];
            if(lobbyNames.Actual(p.Key)!=w.Nick||p.Key!=w.Owner||!ConfirmedGpo(p,w.Native)||seen[w.Native]!=w.Pid)return false;
        }
        return true;
    }
    bool NeedsLobbyCheck(Journey run){
        return run!=null&&run.GroupRun&&run.Route==PartyRoute.Gpo&&lobbyMode!=LobbyMode.Off&&
            run.Index>0&&run.LobbyChecks<run.Index;
    }
    bool StillChecking(Journey run,int index){
        return !Isolated&&!testingMode&&!closedApp&&!closingPrompt&&!playerDialogOpen&&!pausedByUser&&!run.Stopped&&
            plan==run&&run.Index==index&&run.Opened==null&&NeedsLobbyCheck(run)&&lobbyNames!=null&&
            goodSnapshot&&elapsed.Elapsed.TotalSeconds-snapshotAt<5&&lobbyNames.Same(Roster(data))&&
            ExactWindows(run.Expected,stableKeys)&&PreviousIssue(run)=="";
    }
    // A read-only probe on the previously enrolled menu avoids spending RAM
    // on four more players when the first client only exposes a render surface.
    async Task<bool> CheckPriorMenu(Journey run,int index){
        var result=await InspectPriorMenu(run,index);
        if(result==MenuCheck.Ready)return true;
        if(plan==run&&run!=null&&run.Index==index&&!run.Stopped)run.Current.Help=GpoMenu.Reason(result);
        return false;
    }
    async Task<MenuCheck> InspectPriorMenu(Journey run,int index){
        if(run==null||!StillChecking(run,index)||menuStop!=null||activeRead!=null&&!activeRead.IsCompleted)return MenuCheck.Window;
        var p=run.Steps[index-1].Account;
        var key=LinkedKey(p);
        if(!ConfirmedGpo(p,key))return MenuCheck.Window;
        int pid=seen[key];
        string nick=lobbyNames.Actual(p.Key);
        notice.Text="Проверяем меню GPO перед следующим запуском   ·   окно "+index;
        using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(9))){
            menuStop=stop;
            try{
                IntPtr handle;
                using(var process=Process.GetProcessById(pid)){
                    if(process.SessionId!=Players.Session||LoadMeter.Key(process)!=key)return MenuCheck.Window;
                    handle=process.MainWindowHandle;
                }
                var item=new GpoWindow(pid,handle,key,p.Key,nick);
                for(int attempt=0;attempt<5;attempt++){
                    if(stop.IsCancellationRequested||!StillChecking(run,index)||!ConfirmedGpo(p,key)||!item.Same())return MenuCheck.Window;
                    var token=stop.Token;
                    var trial=Task.Run(()=>GpoAccessible.InspectMenu(handle,pid,
                        ()=>!token.IsCancellationRequested&&item.Same(),nick),token);
                    activeRead=trial;
                    if(await Task.WhenAny(trial,Task.Delay(4000,token))!=trial)return MenuCheck.Window;
                    var result=await trial;
                    if(stop.IsCancellationRequested||!StillChecking(run,index)||!ConfirmedGpo(p,key)||!item.Same())return MenuCheck.Window;
                    if(result==MenuCheck.Ready||result==MenuCheck.Window||result==MenuCheck.Ambiguous||attempt==4)return result;
                    await Task.Delay(900,token);
                }
            }catch(Exception){return MenuCheck.Window;}
            finally{menuStop=null;stop.Cancel();}
        }
        return MenuCheck.Window;
    }
    GpoWindow[] GetLobbyTargets(){
        if(Isolated||testingMode||!goodSnapshot||lobbyNames==null||plan!=null)return null;
        var roster=Roster(data);
        if(!ValidRoster(roster)||!lobbyNames.Same(roster)||seen.Count!=roster.Count)return null;
        var group=new List<GpoWindow>();
        foreach(var p in roster){
            var key=LinkedKey(p);
            if(!ConfirmedGpo(p,key))return null;
            int id=seen[key];
            using(var process=Process.GetProcessById(id)){
                if(process.SessionId!=Players.Session||LoadMeter.Key(process)!=key||process.ProcessName!="RobloxPlayerBeta")return null;
                var w=new GpoWindow(id,process.MainWindowHandle,key,p.Key,lobbyNames.Actual(p.Key));
                if(!w.Same())return null;
                group.Add(w);
            }
        }
        return group.ToArray();
    }
    static string Phase(Op op){
        switch(op){
            case Op.Menu:return "Проверка меню и @ника";
            case Op.Open:return "Private Servers";
            case Op.CheckField:return "Проверка поля Server Code";
            case Op.CheckJoin:return "Проверка кнопки входа";
            case Op.Fill:return "Ввод кода";
            case Op.Join:return "Вход в приватку";
            case Op.Destination:return "Выбор мира";
            case Op.PickServer:return "Выбор сервера лидера";
            case Op.World:return "Сверка сервера и мира";
            case Op.OpenParty:return "Открытие Party";
            case Op.CreateParty:return "Создание пати";
            case Op.LeaderParty:return "Проверка лидера";
            case Op.Invite:return "Приглашение участника";
            case Op.Accept:return "Проверка приглашения от лидера";
            case Op.Membership:return "Сверка состава пати";
            default:return "Готово";
        }
    }
    void ReportLobby(string message){
        lobbyStatus=message;
        if(closedApp)return;
        if(lobbyLine!=null)lobbyLine.Text=message;
        notice.Text=message;
        RefreshFiveCards();
    }
    async Task<LobbyPort.Answer> LobbyCall(LobbyPort port,GpoFlow.Step step,bool execute,CancellationToken cancel){
        if(activeRead!=null&&!activeRead.IsCompleted)throw new InvalidOperationException();
        cancel.ThrowIfCancellationRequested();
        var task=Task.Run(()=>port.Perform(step,execute),cancel);
        activeRead=task;
        if(await Task.WhenAny(task,Task.Delay(5000,cancel))!=task){
            cancel.ThrowIfCancellationRequested();StopLobby();throw new TimeoutException();
        }
        cancel.ThrowIfCancellationRequested();
        return await task;
    }
    async Task<GpoFlow.Reply> LobbyAction(GpoWindow[] group,GpoTarget target,LobbyPort port,GpoFlow.Step step,CancellationToken cancel){
        string stage=Phase(step.Kind)+"   ·   @"+group[step.Kind==Op.Invite?step.Peer:step.Slot].Nick;
        ReportLobby(stage);
        var wait=Stopwatch.StartNew();
        int seconds=step.Kind==Op.World||step.Kind==Op.PickServer?45:step.Kind==Op.Accept||step.Kind==Op.Membership?20:7;
        while(true){
            cancel.ThrowIfCancellationRequested();
            if(!CurrentLobby(group,target)){ReportLobby(stage+"   ·   Состав окон или условия изменились.");return new GpoFlow.Reply(false);}
            var answer=await LobbyCall(port,step,false,cancel);
            if(answer.ResultCode==Result.Missing&&wait.Elapsed.TotalSeconds<seconds){
                await Task.Delay(wait.ElapsedMilliseconds<1800?450:950,cancel);continue;
            }
            if(answer.ResultCode==Result.Ready&&step.Writes){
                if(!CurrentLobby(group,target))return new GpoFlow.Reply(false);
                answer=await LobbyCall(port,step,true,cancel);
            }
            if(answer.ResultCode==Result.Ready||answer.ResultCode==Result.Done){
                if(!CurrentLobby(group,target))return new GpoFlow.Reply(false);
                return new GpoFlow.Reply(true,answer.Server);
            }
            ReportLobby(stage+"   ·   "+(answer.ResultCode==Result.Missing?"Windows не видит нужный элемент или @ник.":
                answer.ResultCode==Result.Ambiguous?"Найдено несколько совпадений.":"Действие не подтверждено."));
            return new GpoFlow.Reply(false);
        }
    }
    async void BeginLobby(){
        if(Isolated||testingMode||closedApp||LobbyBusy||lobbyMode==LobbyMode.Off||!HasPartyCode||partyRoute!=PartyRoute.Gpo)return;
        var world=gpoGroup.Target;bool team=lobbyMode==LobbyMode.Team;
        int mainSlot=team&&lobbyNames!=null?lobbyNames.MainSlot:0;
        if(!CanUseLobby(lobbyMode,world))return;
        lobbyMode=LobbyMode.Off;preparedNames=null;
        var source=gpoStop=new CancellationTokenSource(TimeSpan.FromMinutes(6));
        var cancel=source.Token;
        bool completed=false;
        SecureString code=null;
        try{
            var group=GetLobbyTargets();
            if(group==null||!CurrentLobby(group,world)){ReportLobby("Автовход остановлен. Нужны все подтверждённые окна GPO без сворачивания.");return;}
            code=partyCode.Copy();code.MakeReadOnly();
            activeLobby=group;
            CheckLobbyState();
            var port=new LobbyPort(group,TargetName(world),cancel,()=>Stopwatch.GetTimestamp()<Interlocked.Read(ref freshUntil),()=>ReadGpoCode(code));
            var flow=new GpoFlow(group.Length,team,step=>LobbyAction(group,world,port,step,cancel),(slot,inParty)=>{
                if(!CurrentLobby(group,world))throw new OperationCanceledException();
                var w=group[slot];
                if(inParty){if(!gpoGroup.InTeam(w.Owner))gpoGroup.MarkTeam(w.Owner,w.Native,group[0].Owner);}
                else if(!gpoGroup.OnServer(w.Owner))gpoGroup.MarkServer(w.Owner,w.Native,group[0].Owner);
            },cancel);
            Draw();
            completed=await flow.Run();
            if(completed&&mainSlot>0){
                cancel.ThrowIfCancellationRequested();
                source.CancelAfter(Timeout.Infinite);
                code.Dispose();code=null;
                await WatchMain(group,world,port,mainSlot,flow.Current.Server,cancel);
            }else if(completed)ReportLobby(team?"Сервер и состав пати подтверждены во всех окнах.":"Все участники на сервере лидера.");
            else ReportLobby(flow.Error??("Стоп   ·   "+lobbyStatus));
        }catch(TimeoutException){
            ReportLobby("Окно не ответило. Последнее действие не повторяется.");
        }catch(OperationCanceledException){
            ReportLobby(watchingMain?"Контроль пати остановлен. Проверьте состав в GPO.":"Автовход остановлен. Проверьте уже выполненные шаги в GPO.");
        }catch(Exception){
            ReportLobby(watchingMain?"Контроль пати прерван. Сверьте состав вручную.":"Автовход прерван. Повторных действий не было.");
        }finally{
            source.Cancel();activeLobby=null;watchingMain=false;
            Interlocked.Exchange(ref freshUntil,0L);
            if(!completed)gpoGroup.ClearMarks();
            if(code!=null)code.Dispose();
            gpoStop=null;source.Dispose();
            if(!closedApp)Draw();
        }
    }
}
