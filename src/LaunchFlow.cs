using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

internal sealed class LaunchFlight {
    public string[] Before=new string[0];
    public string Owner="",Detected="";
    public int NativeId;
    public string NativeKey="";
    public double Started,SeenAt;
    public double WindowTimeout=35;
    public bool Active,Unclear;
    public bool Pending {get{return Active||Unclear;}}
    public static bool Strong(string key){
        int id;long ticks;
        if(String.IsNullOrEmpty(key))return false;
        string[] pair=key.Split('-');
        return pair.Length==2&&int.TryParse(pair[0],out id)&&id>0&&long.TryParse(pair[1],out ticks)&&ticks>0;
    }
    public static string Candidate(string[] before,string[] now){
        if(before==null||now==null||now.Length!=before.Length+1||!before.All(Strong)||!now.All(Strong))return null;
        var a=new HashSet<string>(before);var b=new HashSet<string>(now);
        if(a.Count!=before.Length||b.Count!=now.Length||!a.IsSubsetOf(b))return null;
        return now.First(x=>!a.Contains(x));
    }
    public bool Begin(string[] before,string owner,double time,int nativeId=0,string nativeKey=""){
        if(Pending||before==null||!before.All(Strong)||before.Distinct().Count()!=before.Length)return false;
        WindowTimeout=35;Before=before.ToArray();Owner=owner;Started=time;NativeId=nativeId;NativeKey=nativeKey;
        Active=true;Detected="";SeenAt=0;return true;
    }
    public bool DispatchFailed(string owner,bool beforeStart){
        if(!Active||Owner!=owner)return false;
        if(beforeStart&&NativeId==0&&NativeKey==""&&Detected==""){Reset();return true;}
        Ambiguous();return false;
    }
    public void Ambiguous(){Active=false;Unclear=true;}
    public void Reset(){Active=Unclear=false;Before=new string[0];Owner=Detected=NativeKey="";NativeId=0;}
    public bool Observe(string[] now,double time,bool reliable,bool dialog){
        if(!Active)return false;
        if(!reliable||dialog||time<Started){Ambiguous();return false;}
        if(Detected==""&&Before.Length==now.Length&&new HashSet<string>(Before).SetEquals(now)){
            if(time-Started>WindowTimeout)Ambiguous();
            return false;
        }
        var candidate=Candidate(Before,now);
        if(candidate==null||NativeId>0&&(!candidate.StartsWith(NativeId+"-",StringComparison.Ordinal)||
           Strong(NativeKey)&&candidate!=NativeKey)||Detected!=""&&Detected!=candidate){Ambiguous();return false;}
        if(Detected==""){Detected=candidate;SeenAt=time;}
        if(time-SeenAt<(NativeId>0?1.5:3.5))return false;
        Active=false;return true;
    }
}

internal sealed class LaunchBudget {
    class Entry {public double Time,Cpu;public long Free,Commit;}
    readonly Queue<Entry> recent=new Queue<Entry>();
    double until=-1;long baseFree,baseCommit;
    long fall,rise;
    public long WorstRam {get;private set;}
    public long WorstCommit {get;private set;}
    public int Count {get;private set;}
    public bool Watching {get{return until>=0;}}
    public void Break(){recent.Clear();until=-1;}
    public void Track(double now,long available,long? commit,double cpu=-1){
        if(available<0||!commit.HasValue||commit.Value<0){Break();return;}
        if(recent.Count>0&&(now-recent.Last().Time>6||now<recent.Last().Time))Break();
        if(recent.Count>0&&now-recent.Last().Time<1.4)return;
        while(recent.Count>0&&now-recent.Peek().Time>10.2)recent.Dequeue();
        recent.Enqueue(new Entry{Time=now,Free=available,Commit=commit.Value,Cpu=cpu});
        if(Watching){
            fall=Math.Max(fall,baseFree-available);rise=Math.Max(rise,baseCommit-commit.Value);
            if(now>=until)Finish();
        }
    }
    static long Median(IEnumerable<long> seq){
        var a=seq.OrderBy(x=>x).ToArray();
        return a[(a.Length-1)/2]+(a[a.Length/2]-a[(a.Length-1)/2])/2;
    }
    public void Begin(double now){
        Finish();
        if(recent.Count<3||now-recent.Last().Time>4)return;
        baseFree=Median(recent.Select(x=>x.Free));baseCommit=Median(recent.Select(x=>x.Commit));
        fall=rise=0;until=now+25;
    }
    public void Finish(){
        if(!Watching)return;
        if(fall>0||rise>0){
            WorstRam=Math.Max(WorstRam,fall);WorstCommit=Math.Max(WorstCommit,rise);Count++;
        }
        until=-1;
    }
    // Use the same three distinct readings as the launch gate. This is
    // system-wide pressure, not an estimate of the next Player's cost.
    public string WaitSummary(string reason,double now){
        if(recent.Count<3)return reason;
        var last=recent.Skip(recent.Count-3).ToArray();
        double age=now-last[2].Time;
        if(!(age>=0&&age<=5)||last.Any(x=>!(x.Cpu>=0&&x.Cpu<=100)))return reason;
        return reason+"\nЗа 3 замера   ·   пик CPU ПК "+last.Max(x=>x.Cpu).ToString("0")+
            "%   ·   свободно ОЗУ от "+(last.Min(x=>x.Free)/1024.0).ToString("0.0")+
            " ГиБ   ·   запас выделений Windows от "+(last.Min(x=>x.Commit)/1024.0).ToString("0.0")+" ГиБ";
    }
    public string Hold(int reserveGiB,double now){
        if(recent.Count<3||now-recent.Last().Time>5)return "Ждём 3 свежих замера памяти";
        var last=recent.Skip(recent.Count-3);
        if(last.Min(x=>x.Free)<reserveGiB*1024L+Math.Ceiling(1.2*Math.Max(fall,WorstRam)))return "Недостаточно запаса ОЗУ для пика запуска";
        if(last.Min(x=>x.Commit)<1024+Math.Ceiling(1.2*Math.Max(rise,WorstCommit)))return "Мало запаса до предела памяти Windows";
        return "";
    }
}

partial class Orbit {
    readonly LaunchFlight flight=new LaunchFlight();
    readonly LaunchBudget launches=new LaunchBudget();
    string[] stableKeys=new string[0];
    bool goodSnapshot;
    double snapshotAt=-100;
    int stableLaunchSamples;
    long launchStamp=-1;
    bool flowUpdate;
    TextBlock flightHint;
    Button clearFlight;
    bool LaunchBusy {get{return flight.Pending;}}
    void AttachFlight(DockPanel parent){
        flightHint=Wrapped("",13,"#D4C9FF");
        clearFlight=Btn("Проверил окна",ClearFlight,"#493F68");
        var bar=Box(Split(flightHint,clearFlight),"#232037",8,8);
        bar.Margin=new Thickness(0,8,0,0);bar.Visibility=Visibility.Collapsed;
        flowBar=bar;Put(parent,bar,Dock.Top);
    }
    Border flowBar;
    void ClearFlight(){
        if(!flight.Unclear||pausedByUser||playerDialogOpen)return;
        if(!Confirm("Проверьте окна Roblox. Завершить ожидание без повторного запуска? Окна Player останутся открытыми."))return;
        flight.Reset();launches.Finish();UpdatePlayers();WakeQueue();
    }
    void UpdateFlight(Players.Batch batch){
        snapshotAt=elapsed.Elapsed.TotalSeconds;
        stableKeys=seen.Keys.ToArray();
        goodSnapshot=batch.Complete&&!playerDialogOpen&&stableKeys.All(LaunchFlight.Strong);
        if(flight.Active){
            if(flight.NativeId>0&&batch.Complete&&batch.All.All(p=>p.Id!=flight.NativeId))flight.Ambiguous();
            if(flight.Observe(stableKeys,snapshotAt,goodSnapshot,playerDialogOpen)){
                Log("Новое окно после запроса Player   ·   "+(flight.SeenAt-flight.Started).ToString("0.0")+" с. Проверьте карту.");
                WakeQueue();
            }
        }
        if(!pausedByUser&&flight.Pending){
            flowBar.Visibility=Visibility.Visible;
            clearFlight.Visibility=flight.Unclear?Visibility.Visible:Visibility.Collapsed;
            flightHint.Text=flight.Unclear?"Запуск не подтверждён. Проверьте окна перед следующим запуском.":
                flight.Detected!=""?"Окно Player появилось. Проверяем, что оно остаётся открытым…":"Ждём окно Player   ·   "+(int)(snapshotAt-flight.Started)+" с";
        }else flowBar.Visibility=Visibility.Collapsed;
    }
    void UpdateLaunchMeasurements(){
        if(launchStamp!=meter.SampleStamp){
            launchStamp=meter.SampleStamp;
            if(meter.SystemFresh&&goodSnapshot){
                launches.Track(snapshotAt,meter.FreeMB,meter.CommitRoomMB,meter.Cpu);
                int threshold=Math.Min(70,data.CpuLimit-1);
                stableLaunchSamples=meter.PlayerCpuReady&&meter.Cpu<=threshold&&!meter.Pool.Alert?stableLaunchSamples+1:0;
            }else {stableLaunchSamples=0;launches.Break();}
            WakeQueue();
        }
    }
    void RequestFlowUpdate(){
        if(flowUpdate||closedApp)return;
        flowUpdate=true;
        Dispatcher.BeginInvoke(new Action(delegate{flowUpdate=false;if(!closedApp)UpdatePlayers();}));
    }
    void MarkStart(){
        stableLaunchSamples=0;launchStamp=meter.SampleStamp;
        launches.Begin(elapsed.Elapsed.TotalSeconds);
    }
    bool closingPrompt;
    void AbortDispatch(Browser b,string owner,bool definite){
        if(!flight.Active||flight.Owner!=owner)return;
        var run=plan;
        bool refused=flight.DispatchFailed(owner,definite);
        if(refused)launches.Break();
        if(run==null||run.Opened!=b||!run.Fast)return;
        run.Stopped=true;b.CancelAuto();
        Dispatcher.BeginInvoke(new Action(delegate{
            if(closedApp||plan!=run||run.Opened!=b)return;
            EndJourney(false);
            notice.Text=refused?"Состав окон изменился. Запрос не отправлен.":
                "Не удалось подтвердить отправку. Проверьте Player перед новым запуском.";
        }));
    }
    string AuthorizeWebsite(Browser b,string key){
        // Runs inside LaunchingExternalUriScheme. Only consult published samples, no process scans or URI storage.
        Browser known;
        if(closedApp||closingPrompt||testingMode||pausedByUser||playerDialogOpen||!sessions.TryGetValue(key,out known)||known!=b)return "Запуск на паузе";
        if(plan!=null&&(plan.Opened!=b||plan.Current.Account.Key!=key))return "Активен другой шаг";
        if(plan!=null&&plan.Five){
            if((plan.Solo?stableKeys.Length!=0:!ReadyForPartyStep(plan))||resources!=null&&resources.Idle.Count>0)
                return "Проверьте состав окон Player.";
            if(plan.Fast){
                if(plan.Requested||plan.Stopped||b.Quiet&&!b.PlayAttempted)return "Запуск не разрешён для этого этапа";
                if(!ExactWindows(plan.Expected,stableKeys)||PreviousIssue(plan)!="")return "Проверьте предыдущие окна и подключения.";
            }
            if(plan.Requested&&!flight.Pending&&stableKeys.Contains(flight.Detected))return "Окно уже открыто. Проверьте игру и нажмите «Я в игре»";
        }
        if(busy||sampling!=null||LaunchBusy)return "Дождитесь предыдущего запуска или замера";
        if(!goodSnapshot||elapsed.Elapsed.TotalSeconds-snapshotAt>4){RequestFlowUpdate();return "Обновляем список окон. Проверьте его перед запуском";}
        string reason=HoldLaunch(sessions.Count,false,plan!=null&&plan.Fast&&plan.Index>0);
        if(reason!="")return reason;
        if(!flight.Begin(stableKeys,key,elapsed.Elapsed.TotalSeconds))return "Ждём точных данных Player";
        MarkStart();
        if(plan!=null&&plan.Opened==b){
            plan.Before=stableKeys.ToArray();plan.Requested=true;
            if(plan.Fast){flight.WindowTimeout=55;queuePhase="window";}
        }
        RequestFlowUpdate();return "";
    }
    void NativeStarted(Process p,string[] before,double started){
        if(!flight.Begin(before,"",started,p.Id,LoadMeter.Key(p)))flight.Ambiguous();
        MarkStart();
    }
    async void SaveUsage(){
        try{
            if(testingMode)Save();else await Storage.SaveUsage(data);
        }catch(Exception e){usageChanged=true;if(!closedApp)notice.Text="Не удалось сохранить статистику профилей. "+e.Message;}
    }
    bool JourneyHold {get{return webLife.Draining>0||LaunchBusy;}}
    Journey waitingForNext;
    string resourceWaitStop="";
    string QueueWaitMessage(string reason){
        return goodSnapshot&&meter.SystemFresh?launches.WaitSummary(reason,elapsed.Elapsed.TotalSeconds):reason;
    }
    void StopResourceWait(Journey run,string reason,bool reveal){
        resourceWaitStop=QueueWaitMessage(reason+". Для повторной проверки нажмите «Продолжить».");
        StopDirect(run,"resource-wait",resourceWaitStop,reveal);
    }
    const int GroupSpacing=90;
    static int RemainingSpacing(bool enabled,int index,double previous,double now){
        if(!enabled||index<=0)return 0;
        return (int)Math.Ceiling(Math.Max(0,GroupSpacing-Math.Max(0,now-previous)));
    }
    int GroupDelay(Journey run){
        return RemainingSpacing(run.GroupRun&&run.Spaced,run.Index,run.LastGroupLaunch,elapsed.Elapsed.TotalSeconds);
    }
    async void ContinueWhenReady(Journey run){
        if(waitingForNext==run)return;
        waitingForNext=run;
        double start=elapsed.Elapsed.TotalSeconds;
        int index=run.Index;
        try{
            while(!closedApp&&!closingPrompt&&IsVisible&&plan==run&&index==run.Index&&run.Opened==null&&!pausedByUser&&!run.Stopped){
                var prior=PreviousIssue(run);
                if(prior!=""){StopDirect(run,"previous",prior,false);return;}
                if(NeedsLobbyCheck(run)){
                    bool compatible=await CheckPriorMenu(run,index);
                    if(closedApp||closingPrompt||plan!=run||index!=run.Index||run.Opened!=null||pausedByUser||run.Stopped)return;
                    if(!compatible){
                        lobbyMode=LobbyMode.Off;preparedNames=null;
                        run.Current.Help+=" Очередь остановлена. «Продолжить» откроет остальные окна без автовхода.";
                        StopDirect(run,"gpo-unsupported",run.Current.Help,false);return;
                    }
                    run.LobbyChecks=index;
                    continue;
                }
                string why=HoldLaunch(sessions.Count,true,true);
                int delay=GroupDelay(run);
                if(why==""&&delay>0)why="Интервал группы · до следующего запуска "+delay+" с";
                if(run.Fast&&why==""&&stableLaunchSamples<3)why="Ждём 3 стабильных замера CPU перед следующим Player";
                if(why==""&&!JourneyHold){
                    ContinueJourney();return;
                }
                string reason=why!=""?why:"Ждём завершения запуска Player";
                notice.Text=run.Fast&&why!=""?QueueWaitMessage(reason):reason;
                double age=elapsed.Elapsed.TotalSeconds-start;
                if(flight.Unclear||webLife.TimedOut(WebLifetime.Now)&&(!run.Fast||age>45)||age>=(run.Fast?180:15)){
                    if(run.Fast)StopResourceWait(run,reason,false);
                    else notice.Text+=". Продолжите вручную кнопкой «Открыть шаг».";
                    return;
                }
                await WaitQueue(700);
            }
        }catch(Exception e){if(!closedApp)notice.Text="Очередь остановлена. "+e.Message;}
        finally{if(waitingForNext==run)waitingForNext=null;}
    }
}
