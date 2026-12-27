using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Globalization;
using System.Runtime.InteropServices;

partial class Orbit {
    // Compares a single background window. The other window stays on its original settings.
    sealed class BackgroundTrial {
        public string Key,All,Scene;
        public int Pid,Phase;
        public IntPtr Handle;
        public Placement Placement;
        public double Start,Since;
        public bool MinimizedByUs,WasMinimized,HadFocus;
        public long LastStamp;
        public readonly List<TrialPoint> Points=new List<TrialPoint>();
        public static string[] Names={"Открыто","Свёрнуто","Мягкий","Свёрнуто","Открыто"};
        public static bool Hidden(int step){return step>=1&&step<=3;}
        public static string PhaseCode(int step){return "ABCDE"[step].ToString();}
    }
    sealed class TrialPoint {
        public int Phase;
        public double Time,Cpu,Total,System,Weight;
        public long Ws;
        public long? Private,Commit,FreeCommit;
        public double? Gpu;
        public bool Low,Focus,Qos,Timers,Efficient,MemoryLow;
        public long? Free;
    }
    BackgroundTrial comparison;
    Button compareButton;
    string lastComparison="",lastComparisonCsv="",comparisonSummary="";
    static bool TrialCount(int count){return count==1||count==2;}
    static bool TrialGameReady(string key,string actual,string label,string owner,string place,string previous,
                               bool confirmed,bool world,double age,double sinceCheck){
        return LaunchFlight.Strong(key)&&actual==key&&!String.IsNullOrEmpty(owner)&&label==owner&&
            !String.IsNullOrEmpty(place)&&(previous==null||place==previous)&&confirmed&&
            (place!=GpoPlace||world)&&age>=15&&sinceCheck>=0&&sinceCheck<=5;
    }
    // A window title or a manually attached label is not connection evidence.
    // Keep this fingerprint only in memory through the confirmation and trial.
    string TrialScene(){
        if(!goodSnapshot||playerDialogOpen||LobbyBusy||!TrialCount(seen.Count))return null;
        double now=elapsed.Elapsed.TotalSeconds;
        string place=null,priorOwner=null;
        var scene=new StringBuilder();
        foreach(var key in seen.Keys.OrderBy(x=>x,StringComparer.Ordinal)){
            string owner;SiteGame game;
            if(!labels.TryGetValue(key,out owner)||!gameLinks.TryGetValue(key,out game)||
                owner==priorOwner||game.Since<0||
                !TrialGameReady(key,game.NativeIdentity,owner,game.Owner,game.Place,place,
                    game.Evidence.ConfirmedForStatistics&&ConnectionIssue(game)=="",
                    game.Place==GpoPlace&&gpoGroup.Bound(owner,key)&&gpoGroup.OnServer(owner),
                    now-game.Since,now-game.Checked))return null;
            place=game.Place;priorOwner=owner;
            scene.Append(key).Append('/').Append(owner).Append('/').Append(game.Since.ToString("R",CultureInfo.InvariantCulture)).Append('|');
        }
        return scene.Append(place).ToString();
    }
    void OfferTrial(){
        if(comparison!=null){StopComparison("Сравнение остановлено.");return;}
        if(testingMode||Isolated||groupTrial!=null)return;
        var selected=seen.Keys.ToArray();
        if(!TrialCount(selected.Length)||selected.Any(k=>!MayManage(k))){Warn("Для сравнения нужен доступ к одному или двум окнам. Нажмите на замок в карточке нужного Player.");return;}
        string scene=TrialScene();
        if(scene==null){Warn("Для сравнения нужна подтверждённая игра из Orbit во всех окнах. Дождитесь загрузки одной карты. Для ручного замера откройте «Тест игры».");return;}
        if(!Confirm("Проверьте, что во всех окнах загружена одна игра. Orbit сравнит открытое окно, свёрнутое и экономию в фоне. Замер займёт около 100 секунд. Окно свернётся на минуту, затем вернётся. Не переключайтесь в него во время замера. Начать?"))return;
        StartComparison(selected,scene);
    }
    void StartComparison(string[] selected,string scene){
        if(testingMode||Isolated||closedApp||comparison!=null||groupTrial!=null)return;
        UpdatePlayers();
        if(TestBusy||sampling!=null||!TrialCount(seen.Count)||restorePending||(singleFocus&&seen.Count>1)){
            notice.Text="Для сравнения оставьте открытым Player и закройте сайты Orbit. Для двух окон отключите автосворачивание.";return;
        }
        if(scene==null||TrialScene()!=scene||!ExactWindows(selected,seen.Keys.ToArray())){
            notice.Text="Состав окон или подключение к игре изменились. Запустите сравнение заново.";return;
        }
        using(var batch=Players.Capture()){
            var wins=batch.Windows;
            if(!TrialCount(wins.Length)||wins.Length!=seen.Count||!batch.Complete||batch.WithoutWindow.Length!=0||
                wins.Any(p=>PlayerDialog(p)||LoadMeter.IsIconic(p.MainWindowHandle)||!seen.ContainsKey(WindowKey(p)))){
                notice.Text="Откройте окно Player без диалога и не сворачивайте его до начала замера.";return;
            }
            if(wins.Any(p=>!MayManage(p,WindowKey(p)))){
                notice.Text="Сравнение доступно для окон с разрешённым управлением.";return;
            }
            int front=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
            var target=wins.Where(p=>p.Id!=front&&WindowKey(p)!=primaryKey&&WindowKey(p)!=partyState.Leader).OrderByDescending(p=>p.StartTime).FirstOrDefault();
            var initial=new Placement{length=Marshal.SizeOf(typeof(Placement))};
            if(target==null||!GetWindowPlacement(target.MainWindowHandle,ref initial)||(initial.show!=1&&initial.show!=3)){
                notice.Text="Нет подходящего фонового окна для сравнения.";return;
            }
            if(!meter.Restore()){restorePending=true;notice.Text="Дождитесь восстановления настроек Player.";return;}
            double time=elapsed.Elapsed.TotalSeconds;
            comparison=new BackgroundTrial{Key=WindowKey(target),Pid=target.Id,Handle=target.MainWindowHandle,Placement=initial,
                All=String.Join(",",wins.Select(WindowKey)),Scene=scene,Start=time,Since=time,LastStamp=meter.SampleStamp};
            lastComparison=lastComparisonCsv=comparisonSummary="";
            Log("Начато сравнение сворачивания и мягкого режима.");
        }
        Draw();UpdatePlayers();
    }
    bool ReturnTrial(BackgroundTrial trial,Process p){
        if(!trial.MinimizedByUs)return true;
        if(!MayManageWindow(p,trial.Key,trial.Handle))return false;
        if(!LoadMeter.IsIconic(trial.Handle)){trial.MinimizedByUs=false;return true;}
        if(PlayerDialog(p))return false;
        var place=trial.Placement;
        // SW_SHOWNOACTIVATE restores the normal size. Keep the saved placement for a maximized window.
        if(place.show==1?!ShowWindowAsync(trial.Handle,4):!SetWindowPlacement(trial.Handle,ref place))return false;
        trial.MinimizedByUs=false;return true;
    }
    void StopComparison(string reason,bool final=false){
        var run=comparison;
        if(run==null)return;
        comparison=null;
        bool restored=true;
        try{
            using(var p=Process.GetProcessById(run.Pid)){
                if(MayManageWindow(p,run.Key,run.Handle)){
                    meter.Adjust(p,run.Key,false);
                    restored=ReturnTrial(run,p);
                }else if(run.MinimizedByUs)restored=false;
            }
        }catch(ArgumentException){}catch{restored=false;}
        if(!meter.Restore())restorePending=true;
        policy.Reset();
        if(run.Points.Count>0){
            try{
                bool complete=final&&CompleteTrial(run.Points);
                string dir=Storage.Root;Directory.CreateDirectory(dir);
                string file=System.IO.Path.Combine(dir,"Background-"+(complete?"":"partial-")+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv");
                var csv=TrialCsv(run.Points,complete);
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))writer.Write(csv);
                lastComparison=System.IO.Path.GetFileName(file);
                lastComparisonCsv=csv;
                if(complete){
                    comparisonSummary=TrialReport(run.Points);
                    reason="Сравнение завершено. Итог и CSV доступны в «Окна Player».";
                }else reason=(final?"Не хватает замеров без фокуса.":reason)+" Частичный CSV сохранён.";
            }catch(Exception e){reason="Не удалось сохранить сравнение. "+e.Message;}
        }else if(final)reason="Нет стабильных замеров для сравнения.";
        if(!restored)reason+=" Проверьте видимость окна.";
        notice.Text=reason;Log(reason);
        if(!closedApp&&tab=="В игре")Draw();
        WakeQueue();
    }
    static string TrialReport(List<TrialPoint> points){
        if(!CompleteTrial(points))return "";
        var valid=points.Where(x=>!x.Focus&&x.Weight>0).ToArray();
        Func<int,Func<TrialPoint,double>,double> average=(phase,measure)=>{
            var slice=valid.Where(x=>x.Phase==phase).ToArray();
            return slice.Sum(x=>measure(x)*x.Weight)/slice.Sum(x=>x.Weight);
        };
        Func<Func<TrialPoint,double>,string,string> compare=(select,unit)=>{
            double open=(average(0,select)+average(4,select))/2;
            double mini=(average(1,select)+average(3,select))/2;
            double soft=average(2,select);
            return open.ToString("0.00")+unit+"    →    "+mini.ToString("0.00")+unit+"    →    "+soft.ToString("0.00")+unit;
        };
        var intro="Открыто    →    свёрнуто    →    свёрнуто с экономией";
        string text=intro+"\nCPU Player    "+compare(v=>v.Cpu,"%");
        if(valid.All(v=>v.Private.HasValue))text+="\nЧастная ОЗУ    "+compare(v=>v.Private.Value/1024.0," ГиБ");
        else text+="\nРабочий набор    "+compare(v=>v.Ws/1024.0," ГиБ");
        var softRows=valid.Where(v=>v.Phase==2).ToList();
        string applied=String.Join(", ",new[]{softRows.All(v=>v.Low)?"приоритет CPU":null,
            softRows.All(v=>v.Qos)?"EcoQoS":null,softRows.All(v=>v.Efficient)?"эко-ядра":null,
            softRows.All(v=>v.Timers)?"таймеры":null,softRows.All(v=>v.MemoryLow)?"приоритет памяти":null}.Where(x=>x!=null));
        text+="\n"+(applied==""?"Нет подтверждённых изменений планирования.":"Весь экономный этап действовали   ·   "+applied);
        return text;
    }
    static bool CompleteTrial(List<TrialPoint> values){
        return Enumerable.Range(0,5).All(i=>values.Count(x=>x.Phase==i&&!x.Focus&&x.Weight>0)>=3);
    }
    static string TrialCsv(List<TrialPoint> values,bool complete){
        var csv=new StringBuilder("phase;seconds;interval_s;target_cpu_pct;all_player_cpu_pct;system_cpu_pct;target_ws_MiB;target_private_ws_MiB;target_private_commit_MiB;system_commit_free_MiB;target_3d_previous_pct;below_normal;ecoqos;efficient_sets;reduced_timer_requests;low_memory_priority;free_ram_MiB;target_focus_or_transition;complete\n");
        var lang=CultureInfo.GetCultureInfo("ru-RU");
        foreach(var v in values)csv.AppendLine(String.Format(lang,"{0};{1:0.000};{2:0.000};{3:0.000};{4:0.000};{5:0.000};{6};{7};{8};{9};{10:0.00};{11};{12};{13};{14};{15};{16};{17};{18}",BackgroundTrial.PhaseCode(v.Phase),v.Time,v.Weight,v.Cpu,v.Total,v.System,v.Ws,v.Private,v.Commit,v.FreeCommit,v.Gpu,v.Low?1:0,v.Qos?1:0,v.Efficient?1:0,v.Timers?1:0,v.MemoryLow?1:0,v.Free,v.Focus?1:0,complete?1:0));
        return csv.ToString();
    }
    void TrialPolicy(Players.Batch batch,ref Dictionary<string,PlayPolicy.Decision> decisions){
        var run=comparison;
        if(run==null)return;
        try{
            var wins=batch.Windows;
            var target=wins.FirstOrDefault(p=>WindowKey(p)==run.Key);
            double t=elapsed.Elapsed.TotalSeconds;
            if(wins.Any(p=>!MayManage(p,WindowKey(p)))){
                StopComparison("Сравнение остановлено. Для одного из окон нет разрешения.");return;
            }
            if(run.Scene==null||TrialScene()!=run.Scene){
                StopComparison("Сравнение остановлено. Игра или подключение больше не подтверждены.");return;
            }
            if(!batch.Complete||batch.WithoutWindow.Length!=0||target==null||target.MainWindowHandle!=run.Handle||String.Join(",",wins.Select(WindowKey))!=run.All||
               pausedByUser||playerDialogOpen||sessions.Count!=0||busy||LaunchBusy||queueRunning||sampling!=null||restorePending||
               (run.Phase<4&&LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow())==run.Pid)||
               wins.Any(p=>p.Id!=run.Pid&&LoadMeter.IsIconic(p.MainWindowHandle))||t-run.Since>28){
                StopComparison("Сравнение остановлено. Изменились окна или условия.");return;
            }
            bool hidden=LoadMeter.IsIconic(run.Handle);
            if(hidden!=BackgroundTrial.Hidden(run.Phase)&&(t-run.Since>2.8||run.Phase==0||run.WasMinimized)){
                if(!hidden)run.MinimizedByUs=false;
                StopComparison("Состояние окна изменилось. Сравнение остановлено.");return;
            }
            run.WasMinimized=hidden;
            if(t-run.Since>=20){
                run.Phase++;run.Since=t;
                if(run.Phase>=5){StopComparison("",true);return;}
                if(run.Phase==1){
                    if(!MayManageWindow(target,run.Key,run.Handle)||!SafeToPark(target.Id,LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow()))||!ShowWindowAsync(run.Handle,6)){
                        StopComparison("Windows не приняла запрос на сворачивание.");return;
                    }
                    run.MinimizedByUs=true;
                }else if(run.Phase==4){
                    if(!MayManageWindow(target,run.Key,run.Handle)){StopComparison("Управление окном больше недоступно.");return;}
                    meter.Adjust(target,run.Key,false);
                    if(!ReturnTrial(run,target)){StopComparison("Проверьте видимость окна Player.");return;}
                    run.WasMinimized=false;
                }
            }
            decisions=new Dictionary<string,PlayPolicy.Decision>();
            foreach(var p in wins){
                bool soft=p.Id==run.Pid&&run.Phase==2&&hidden;
                decisions[WindowKey(p)]=new PlayPolicy.Decision(soft?"Сравнение · мягкий":"Сравнение · обычный",!soft,soft,soft,0);
            }
            notice.Text="Сравнение   "+(run.Phase+1)+" / 5    ·    "+BackgroundTrial.Names[run.Phase]+"    ·    "+Math.Ceiling(20-(t-run.Since))+" с до следующего этапа";
        }catch{StopComparison("Не удалось проверить окно Player. Сравнение остановлено.");}
    }
    void RecordTrial(Players.Batch batch){
        if(groupTrial!=null)RecordGroupTrial(batch);
        var run=comparison;
        if(run==null)return;
        if(!MayManage(run.Key)||batch.Windows.Any(p=>!MayManage(p,WindowKey(p)))){
            StopComparison("Сравнение остановлено. Управление окном больше недоступно.");return;
        }
        if(meter.SampleStamp==run.LastStamp)return;
        double dt=(meter.SampleStamp-run.LastStamp)/(double)Stopwatch.Frequency;
        run.LastStamp=meter.SampleStamp;
        double t=elapsed.Elapsed.TotalSeconds;
        bool front=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow())==run.Pid;
        bool exclude=front||run.HadFocus;run.HadFocus=front;
        if(t-run.Since<5||dt<1.4||dt>4||!meter.SystemFresh||!meter.PlayerCpuReady)return;
        try{
            var p=batch.Windows.FirstOrDefault(x=>WindowKey(x)==run.Key);
            if(p==null||LoadMeter.IsIconic(run.Handle)!=BackgroundTrial.Hidden(run.Phase))return;
            ResourceRead.Bytes stats;
            if(resources==null||resources.Stamp!=meter.SampleStamp||!resources.TryGame(run.Key,out stats))return;
            double v;
            double? gpuNow=t-gpuCompleted<3&&gpuValues.TryGetValue(run.Key,out v)?(double?)v:null;
            run.Points.Add(new TrialPoint{Phase=run.Phase,Focus=exclude,Time=t-run.Start,Weight=dt,Cpu=meter.CpuFor(run.Key),Total=meter.PlayerCpu,
                System=meter.Cpu,Ws=stats.Resident/1048576,Private=stats.KnownPrivate?(long?)(stats.Private/1048576):null,
                Commit=stats.Commit/1048576,Free=meter.FreeMB,FreeCommit=meter.CommitRoomMB,Gpu=gpuNow,Low=p.PriorityClass==ProcessPriorityClass.BelowNormal,
                Efficient=meter.UsesEfficientSet(run.Key),Timers=meter.TimerApplied(run.Key),Qos=meter.EcoApplied(run.Key),MemoryLow=meter.HasLowMemory(run.Key)});
        }catch{StopComparison("Остановлено из-за недоступного счётчика.");}
    }
    void SaveTrialCopy(){
        // Export the numeric result we generated, never the contents of a file
        // another application may have replaced or edited since the trial.
        if(lastComparison==""||lastComparisonCsv==""){Warn("Повторите сравнение.");return;}
        ExportNumericCsv("Сохранить сравнение",lastComparison,lastComparisonCsv);
    }
}
