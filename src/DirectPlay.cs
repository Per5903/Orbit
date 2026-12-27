using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Browser {
    bool quietPlayer;
    public bool Quiet {get{return quietPlayer&&!released&&WindowState==WindowState.Minimized;}}
    // A game page runs in its existing WebView2 profile. Keep the minimized window
    // accessible on the taskbar in case the site requires user interaction.
    public void StartInPlayer(){
        quietPlayer=true;ShowActivated=false;
        View.MinWidth=1060;View.MinHeight=650;
        WindowState=WindowState.Minimized;
    }
    public void RevealPage(){
        if(!quietPlayer||released)return;
        quietPlayer=false;
        View.MinWidth=View.MinHeight=0;
        if(!IsVisible)return;
        Dispatcher.BeginInvoke(new Action(delegate{
            if(!released&&IsVisible){WindowState=WindowState.Normal;if(fixture==null)Activate();}
        }));
    }
}

partial class Orbit {
    readonly HashSet<string> detectedLabels=new HashSet<string>();
    static bool ExactWindows(string[] expected,string[] current){
        return expected!=null&&current!=null&&expected.Length==current.Length&&
            expected.All(LaunchFlight.Strong)&&current.All(LaunchFlight.Strong)&&
            expected.Distinct().Count()==expected.Length&&new HashSet<string>(expected).SetEquals(current);
    }
    static string NativeLink(string place){
        string id=Storage.Place(place);
        if(id==""||id!=place)throw new ArgumentException("Нужен числовой Place ID.");
        return "roblox://placeId="+id;
    }
    void OpenNative(string place){
        if(DemoBlocked())return;
        try{
            NativeLink(place);
            if(testingMode||closedApp)return;
            UpdatePlayers();
            if(PlayingBusy()||sessions.Count!=0||webLife.Draining!=0){notice.Text="Завершите текущий запуск и закройте страницы сайта.";return;}
            if(seen.Count!=0||resources!=null&&resources.Idle.Count>0){notice.Text="Player уже работает. Новый запуск может сменить игру в открытом клиенте.";return;}
            string wait=HoldLaunch(0,false);
            if(wait!=""){notice.Text=wait;return;}
            if(!flight.Begin(stableKeys,"",elapsed.Elapsed.TotalSeconds))return;
            try{
                using(var target=PlayerTarget.Find()){
                    if(target==null)throw new InvalidOperationException("Проверьте установку и цифровую подпись Roblox Player.");
                    using(var item=target.OpenPlace(place)){
                        if(item==null)throw new InvalidOperationException("Не удалось открыть Player.");
                    }
                }
                MarkStart();notice.Text="Игра передана в приложение Roblox. Используется текущий вход Player.";
                RequestFlowUpdate();
            }catch{flight.Reset();throw;}
        }catch(Exception e){notice.Text="Не удалось открыть приложение Roblox. "+e.Message;}
    }
    enum DirectStage { Wait,Advance,Stop }
    static DirectStage DirectStatus(bool pending,bool failed,bool identity,bool connected,double age,double online){
        if(failed||age>65||age<0)return DirectStage.Stop;
        if(pending)return DirectStage.Wait;
        if(!identity)return DirectStage.Stop;
        return connected&&online>=10&&age>=16?DirectStage.Advance:DirectStage.Wait;
    }
    bool StillCurrent(Journey run,Browser b,int index,int epoch){
        return !closedApp&&!closingPrompt&&plan==run&&run.Index==index&&run.Opened==b&&b.IsVisible&&!pausedByUser&&epoch==pauseEpoch&&!run.Stopped;
    }
    internal static string UnavailableNotice(string place){
        // Title-Unavailable describes the game page. It does not identify a cause.
        return place==GpoPlace?"GPO сейчас недоступна. Возможно, идёт обновление. Код VIP пока не нужен.":
            "Игра сейчас недоступна. Проверьте объявления разработчиков.";
    }
    bool StopUnavailable(Journey run,string result,string prefix){
        if(result!=Browser.GameUnavailable||run.Requested)return false;
        StopDirect(run,Browser.GameUnavailable,prefix+UnavailableNotice(run.Place),true);
        return true;
    }
    async void FollowDirect(Journey run,Browser b){
        if(testingMode||!run.Fast)return;
        int index=run.Index,epoch=pauseEpoch;
        double start=elapsed.Elapsed.TotalSeconds,pressed=-1;
        string control="wait",waitingReason="";
        try{
            while(StillCurrent(run,b,index,epoch)){
                await Task.Delay(600);
                if(!StillCurrent(run,b,index,epoch))return;
                double t=elapsed.Elapsed.TotalSeconds;
                string prefix=(1+index)+" / "+run.Steps.Count+"    ";
                string problem=PreviousIssue(run);
                if(problem!=""){
                    StopDirect(run,"previous",prefix+problem,false);return;
                }
                if(StopUnavailable(run,b.DirectResult,prefix))return;
                if(b.DirectResult!=null&&b.DirectResult!="sent"){
                    StopDirect(run,"blocked",prefix+b.Status.Text,true);return;
                }
                if(!run.Requested){
                    if(GuidedMember(run)){
                        queuePhase="joining";
                        if(!ExactWindows(run.Expected,stableKeys)||playerDialogOpen){
                            StopDirect(run,"windows",prefix+"Состав окон изменился.",false);return;
                        }
                        if(t-start>=300){StopDirect(run,"timeout",prefix+"Проверьте страницу Roblox и продолжите вручную.",true);return;}
                        continue;
                    }
                    if(!b.Quiet){StopDirect(run,"user",prefix+"Проверьте страницу игры или вход в Roblox.",false);return;}
                    if(!ExactWindows(run.Expected,stableKeys)||flight.Pending||playerDialogOpen){
                        StopDirect(run,"windows",prefix+"Изменился состав окон. Проверьте Player.",false);return;
                    }
                    if(pressed>=0){
                        if(t-pressed>=20){StopDirect(run,"no-request",prefix+"Roblox не передал игру. Проверьте страницу.",true);return;}
                        continue;
                    }
                    if(t-start>=150){
                        if(queuePhase=="load"&&waitingReason!="")StopResourceWait(run,prefix+waitingReason,true);
                        else StopDirect(run,"timeout",prefix+"Запуск приостановлен. Проверьте нагрузку и страницу игры.",true);
                        return;
                    }
                    if(!b.PageReady){queuePhase="site";continue;}
                    string wait=HoldLaunch(sessions.Count,false,index>0);
                    if(wait==""&&meter.Cpu>Math.Min(80,data.CpuLimit-4))wait="Ждём запаса CPU для запуска Player";
                    if(wait!=""){
                        waitingReason=wait;queuePhase="load";notice.Text=QueueWaitMessage(prefix+wait);continue;
                    }
                    waitingReason="";
                    if(control!="ready"){
                        control=await b.PlayControl(false);
                        if(!StillCurrent(run,b,index,epoch))return;
                        if(StopUnavailable(run,b.DirectResult,prefix))return;
                        if(control!="ready"){
                            queuePhase="check-"+control;
                            if(t-start>=45&&control!="wait"){
                                StopDirect(run,"page",prefix+"Проверьте кнопку Play на странице игры.",true);return;
                            }
                            continue;
                        }
                    }
                    if(!b.Quiet||run.Requested||!goodSnapshot||elapsed.Elapsed.TotalSeconds-snapshotAt>3.5||
                        !ExactWindows(run.Expected,stableKeys)||PreviousIssue(run)!=""||meter.Cpu>Math.Min(80,data.CpuLimit-4)||
                        HoldLaunch(sessions.Count,false,index>0)!="")continue;
                    pressed=elapsed.Elapsed.TotalSeconds;
                    queuePhase="play";
                    notice.Text=prefix+"Открываем выбранную игру в Player…";
                    var result=await b.PlayControl(true);
                    if(!StillCurrent(run,b,index,epoch))return;
                    if(StopUnavailable(run,b.DirectResult,prefix))return;
                    if(result!="pressed"&&!run.Requested){StopDirect(run,"button",prefix+"Кнопка Play изменилась. Проверьте страницу.",true);return;}
                    continue;
                }
                string candidate=goodSnapshot?LaunchFlight.Candidate(run.Before,stableKeys):null;
                bool identity=b.LaunchNumber==1&&b.DirectResult=="sent"&&b.WebsiteLaunch&&CanBind(run,flight,candidate)&&flight.NativeKey==candidate;
                SiteGame link=null;
                if(candidate!=null)gameLinks.TryGetValue(candidate,out link);
                string issue=link==null?"":ConnectionIssue(link);
                var state=DirectStatus(flight.Active,flight.Unclear||playerDialogOpen||issue!="",identity,link!=null&&link.Evidence.Connected,
                    t-flight.Started,link!=null&&link.Since>=0?t-link.Since:-1);
                if(state==DirectStage.Stop){
                    StopDirect(run,"player",prefix+(issue!=""?issue:"Новое подключение не подтверждено. Проверьте Player."),false);return;
                }
                queuePhase=flight.Active?"window":link!=null&&link.Evidence.Connected?"verify":"connect";
                notice.Text=prefix+(flight.Active?"Ждём окно Player…":link!=null&&link.Evidence.Connected?"Сервер принял подключение. Проверяем связь…":"Ждём подключения к выбранной игре…");
                if(state==DirectStage.Advance){
                    if(!goodSnapshot||t-snapshotAt>3.5||!IsEnabled||!b.IsEnabled)continue;
                    if(run.GroupRun&&!PartyConnectionReady(run,candidate))continue;
                    AdvanceJourney(run,b,true);
                    if(run.Opened==b)StopDirect(run,"binding",prefix+"Проверьте подпись окна.",true);
                    return;
                }
            }
        }catch(Exception){
            if(StillCurrent(run,b,index,epoch))StopDirect(run,"error","Проверьте окно Player и страницу игры.",true);
        }
    }
}
