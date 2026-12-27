using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Controls;

partial class Orbit {
    // This passive comparison never enters the single-window trial's control
    // path. Changing a setting or minimizing a window is always the user's job.
    static bool GroupTrialCount(int n){return n>=3&&n<=GroupLimit;}

    sealed class GroupTrialScene {
        public string[] Keys;
        public string Fingerprint;
        public bool Marked;
        public bool Matches(GroupTrialScene other){
            return other!=null&&other.Marked==Marked&&other.Fingerprint==Fingerprint&&
                Keys.SequenceEqual(other.Keys,StringComparer.Ordinal);
        }
        public bool MatchesBatch(IDictionary<string,int> seen){
            if(seen==null||Keys==null||!GroupTrialCount(Keys.Length)||seen.Count!=Keys.Length)return false;
            var ids=new HashSet<int>();
            foreach(string k in Keys){
                int id;
                if(!LaunchFlight.Strong(k)||!seen.TryGetValue(k,out id)||!ids.Add(id)||
                    !k.StartsWith(id.ToString(CultureInfo.InvariantCulture)+"-",StringComparison.Ordinal))return false;
            }
            return true;
        }
    }

    sealed class GroupTrialPoint {
        public double Weight,Cpu,Followers,SystemCpu,Resident,Commit,Free;
        public double? Private,OrbitPrivate;
        public int Minimized,WithQos,WithLowMemory;
        public bool Valid(int count){
            return GroupTrialCount(count)&&Cpu>=0&&Cpu<=101&&Followers>=0&&Followers<=Cpu&&
                SystemCpu>=0&&SystemCpu<=100&&Free>=0&&Free<Double.PositiveInfinity&&
                Resident>0&&Resident<Double.PositiveInfinity&&Commit>0&&Commit<Double.PositiveInfinity&&
                (!Private.HasValue||Private.Value>=0&&Private.Value<=Resident)&&
                (!OrbitPrivate.HasValue||OrbitPrivate.Value>=0&&OrbitPrivate.Value<Double.PositiveInfinity)&&
                Minimized>=0&&Minimized<count&&WithQos>=0&&WithQos<=count&&WithLowMemory>=0&&WithLowMemory<=count;
        }
    }

    sealed class GroupTrial {
        public const int Warmup=12,Duration=30,WaitLimit=300;
        public readonly GroupTrialScene Scene;
        public readonly List<GroupTrialPoint> A=new List<GroupTrialPoint>(),B=new List<GroupTrialPoint>();
        public bool Waiting,Second,Finished;
        public double Since,Measured;
        long last;
        string policy;
        public GroupTrial(GroupTrialScene scene,double now,long stamp){Scene=scene;Since=now;last=stamp;}
        public bool BeginSecond(GroupTrialScene scene,double now,long stamp){
            if(!Waiting||!Scene.Matches(scene)||now<Since||now-Since>WaitLimit||stamp<last)return false;
            Waiting=false;Second=true;Since=now;Measured=0;last=stamp;policy=null;
            return true;
        }
        public string Step(double now,long stamp,string settings,bool leaderFocused,GroupTrialPoint point){
            if(Finished||stamp<last||now<Since)return "Нарушена последовательность замеров.";
            if(Waiting)return now-Since<=WaitLimit?"":"Истекли пять минут ожидания этапа B.";
            if(stamp==last)return "";
            double dt=(stamp-last)/(double)Stopwatch.Frequency;
            last=stamp;
            if(dt<=0||dt>5)return "Пропущен интервал измерения.";
            if(now-Since<Warmup)return "";
            if(!leaderFocused)return "Первое окно группы должно оставаться в фокусе.";
            if(point==null||!point.Valid(Scene.Keys.Length)||String.IsNullOrEmpty(settings))return "Не хватает данных Player.";
            // Establish the boundary after warmup. Never include a CPU interval
            // that started before focus and the applied policy were verified.
            if(policy==null){policy=settings;return "";}
            if(policy!=settings)return "Изменились свёрнутые окна или режим фона.";
            point.Weight=Math.Min(dt,Duration-Measured);
            (Second?B:A).Add(point);
            Measured+=point.Weight;
            if(Measured>=Duration){
                if(Second)Finished=true;
                else {Waiting=true;Since=now;}
            }
            return "";
        }
        public string Hint(double now){
            if(Waiting)return "Этап A готов. Измените один параметр фона и нажмите «Начать B» в течение пяти минут. Оставьте ту же сцену игры.";
            return "Группа  ·  "+(Second?"B":"A")+"   ·   "+(now-Since<Warmup?
                "Перейдите в первое окно группы. До замера "+Math.Ceiling(Warmup-now+Since)+" с.":
                "Оставьте первое окно активным. Осталось "+Math.Ceiling(Duration-Measured)+" с.");
        }
        public string Report(){
            if(!Finished||A.Count==0||B.Count==0)return "";
            Func<List<GroupTrialPoint>,Func<GroupTrialPoint,double>,double> avg=(rows,f)=>rows.Sum(v=>v.Weight*f(v))/rows.Sum(v=>v.Weight);
            Func<Func<GroupTrialPoint,double>,string,string> line=(f,unit)=>
                avg(A,f).ToString("0.00")+unit+" → "+avg(B,f).ToString("0.00")+unit;
            var both=A.Concat(B);
            bool priv=both.All(v=>v.Private.HasValue);
            string result="A → B    ·    "+Scene.Keys.Length+" Player    ·    по "+Duration+" с    ·    свёрнуто "+A[0].Minimized+" → "+B[0].Minimized+
                (Scene.Marked?"\nGPO    ·    вход отмечен участниками. Карта и сервер не проверялись.":"")+
                "\nCPU Player    "+line(v=>v.Cpu,"%")+"    ·    фон    "+line(v=>v.Followers,"%")+"    ·    ПК    "+line(v=>v.SystemCpu,"%")+
                "\n"+(priv?"Частная ОЗУ Player":"Сумма WS Player, включая общие страницы")+"    "+
                line(v=>(priv?v.Private.Value:v.Resident)/1024," ГиБ")+"    ·    commit    "+line(v=>v.Commit/1024," ГиБ")+
                "\nСвободно на ПК    "+line(v=>v.Free/1024," ГиБ")+
                (both.All(v=>v.OrbitPrivate.HasValue)?"    ·    частная ОЗУ Orbit    "+line(v=>v.OrbitPrivate.Value," МиБ"):"")+
                "\nОкон с EcoQoS    "+A[0].WithQos+" → "+B[0].WithQos+"    ·    со сниженным приоритетом памяти    "+A[0].WithLowMemory+" → "+B[0].WithLowMemory;
            return result;
        }
        public string Csv(){
            if(!Finished)return "";
            var csv=new StringBuilder("phase;interval_s;windows;gpo_user_marked;minimized;player_cpu_pct;background_cpu_pct;system_cpu_pct;sum_ws_MiB;player_private_ws_MiB;player_commit_MiB;free_ram_MiB;orbit_private_ws_MiB;ecoqos_windows;low_memory_windows\n");
            foreach(var rows in new[]{A,B})foreach(var p in rows)
                csv.AppendLine(String.Format(CultureInfo.GetCultureInfo("ru-RU"),
                    "{0};{1:0.000};{2};{3};{4};{5:0.000};{6:0.000};{7:0.000};{8:0.000};{9:0.000};{10:0.000};{11:0.000};{12:0.000};{13};{14}",
                    rows==A?"A":"B",p.Weight,Scene.Keys.Length,Scene.Marked?1:0,p.Minimized,p.Cpu,p.Followers,p.SystemCpu,p.Resident,
                    p.Private,p.Commit,p.Free,p.OrbitPrivate,p.WithQos,p.WithLowMemory));
            return csv.ToString();
        }
    }
    GroupTrial groupTrial;
    TextBlock groupTrialProgress;
    GroupTrialScene CurrentGroupTrialScene(){
        if(Isolated||testingMode||closedApp||!GroupTrialCount(seen.Count)||TestBusy||sampling!=null||LobbyBusy||
            restorePending||unverifiedExit||IncompleteSnapshot(resources)||resources.Stamp!=meter.SampleStamp||
            !meter.SystemFresh||!meter.PlayerCpuReady||!meter.RamReady||!meter.PoolComplete||
            resources.Game.Count!=seen.Count||resources.Dialog.Count!=0||resources.Web.Count!=0)return null;
        var list=Roster(data);
        if(!ValidRoster(list)||list.Count!=seen.Count)return null;
        string place=FivePlace;
        bool gpo=place==GpoPlace;
        if(gpo&&(partyRoute!=PartyRoute.Gpo||gpoGroup.Arrived!=list.Count))return null;
        double now=elapsed.Elapsed.TotalSeconds;
        var stamp=new StringBuilder(place).Append('|').Append((int)partyRoute).Append('|').Append((int)gpoGroup.Target);
        var keys=new List<string>();
        foreach(var p in list){
            SiteGame site;
            string k=LinkedKey(p);
            if(k==null||!gameLinks.TryGetValue(k,out site)||site.Owner!=p.Key||site.NativeIdentity!=k||site.Place!=place||
                site.Checked<0||now-site.Checked<0||now-site.Checked>5||site.Evidence.Duplicate||site.Evidence.RateLimited)return null;
            // A GPO teleport can end the original menu connection. Accept only
            // the manually acknowledged bound world in a passive run. Freeze the
            // status below so a new disconnect or transition aborts the pair.
            if(gpo){
                if(!ConfirmedGpo(p,k)||!gpoGroup.OnServer(p.Key))return null;
            }else if(site.Since<0||now-site.Since<15||!site.Evidence.ConfirmedForStatistics||ConnectionIssue(site)!="")return null;
            keys.Add(k);
            stamp.Append('|').Append(p.Key).Append('/').Append(site.Since.ToString("R",CultureInfo.InvariantCulture))
                .Append('/').Append(site.Evidence.Lost).Append('/').Append(site.Evidence.Uncertain);
        }
        var result=new GroupTrialScene{Keys=keys.ToArray(),Marked=gpo,Fingerprint=stamp.ToString()};
        return result.MatchesBatch(seen)?result:null;
    }
    void GroupTrialActions(StackPanel actions){
        var run=groupTrial;
        if(run==null||run.Waiting){
            var start=PlayButton(run==null?"Сравнить группу":"Начать B",()=>OfferGroupTrial(run),"#393553");
            start.IsEnabled=!Isolated&&!testingMode;
            start.ToolTip="Два пассивных замера по 30 секунд для 3–6 окон текущей группы. Orbit не переключает окна и режимы.";
            actions.Children.Add(start);
        }
        if(run==null)return;
        actions.Children.Add(PlayButton("Отменить A/B",delegate{if(groupTrial==run)EndGroupTrial("Сравнение отменено.");},"#603F47"));
        groupTrialProgress=Wrapped(run.Hint(elapsed.Elapsed.TotalSeconds),13,"#DAD3FE");
        Gap(cards,Framed(groupTrialProgress,"#211F32",14,12,"#393357"),0,12);
    }
    void OfferGroupTrial(GroupTrial prior){
        if(groupTrial!=prior||prior!=null&&!prior.Waiting||testingMode||Isolated||closingPrompt)return;
        var scene=CurrentGroupTrialScene();
        if(scene==null||prior!=null&&!prior.Scene.Matches(scene)){
            Warn("Нужны все окна одной группы из Orbit без посторонних Player, диалогов и открытых сайтов. Дождитесь загрузки игры. В GPO отметьте «Я на сервере» у каждого участника только после перехода в мир.");
            return;
        }
        string message=(prior==null?"Начать A? После замера измените один параметр и начните B.":"Начать B в той же сцене игры?")+
            "\n\nПроверяем только нагрузку группы. Окна и настройки останутся под вашим управлением."+
            "\nПервое окно    PID "+seen[scene.Keys[0]]+
            "\nФон    PID "+String.Join(", ",scene.Keys.Skip(1).Select(k=>seen[k].ToString()))+
            (scene.Marked?"\nВ GPO вход отмечен вручную. Проверьте, что все участники в одном мире.":"")+
            "\n\nПосле подтверждения вернитесь к первому окну за 12 секунд и оставьте его активным на 30 секунд.";
        if(!Confirm(message)||groupTrial!=prior||closingPrompt)return;
        if(!scene.Matches(CurrentGroupTrialScene())){notice.Text="Группа или условия изменились. Сравнение не начато.";return;}
        double now=elapsed.Elapsed.TotalSeconds;
        if(prior==null){
            groupTrial=new GroupTrial(scene,now,meter.SampleStamp);
            lastComparison=lastComparisonCsv=comparisonSummary="";
        }else if(!prior.BeginSecond(scene,now,meter.SampleStamp)){
            EndGroupTrial("Время ожидания B истекло.");return;
        }
        notice.Text=groupTrial.Hint(now);Draw();
    }
    void EndGroupTrial(string reason){
        groupTrial=null;groupTrialProgress=null;
        notice.Text=reason;
        if(!closedApp&&tab=="В игре")Draw();
    }
    void RecordGroupTrial(Players.Batch batch){
        var run=groupTrial;
        if(run==null)return;
        try{
            if(!batch.Complete||batch.WithoutWindow.Length!=0||!run.Scene.Matches(CurrentGroupTrialScene())){
                EndGroupTrial("A/B остановлено. Проверьте состав группы, подключения и доступность счётчиков.");return;
            }
            double now=elapsed.Elapsed.TotalSeconds;
            long stamp=meter.SampleStamp;
            bool waiting=run.Waiting;
            string settings=null;
            bool focused=false;
            GroupTrialPoint point=null;
            if(!waiting&&meter.CurrentCounters!=null){
                if(!meter.CurrentCounters.Matches(stamp,seen)){EndGroupTrial("Состав окон изменился.");return;}
                int first=seen[run.Scene.Keys[0]];
                focused=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow())==first;
                int mask=0;
                for(int i=0;i<batch.Windows.Length;i++){
                    var p=batch.Windows[i];
                    var hwnd=p.MainWindowHandle;
                    if(hwnd==IntPtr.Zero||LoadMeter.ForegroundPid(hwnd)!=p.Id){EndGroupTrial("Окно Player недоступно.");return;}
                    if(LoadMeter.IsIconic(hwnd)){
                        mask|=1<<i;
                        if(p.Id==first)focused=false;
                    }
                }
                settings=mask+"|"+meter.AppliedPolicy+"|"+meter.PoolSignature;
                double main=meter.CpuFor(run.Scene.Keys[0]);
                var mem=resources.Game;
                if(main>=0&&main<=meter.PlayerCpu&&mem.WS.HasValue&&mem.Commit.HasValue){
                    point=new GroupTrialPoint{Cpu=meter.PlayerCpu,Followers=meter.PlayerCpu-main,SystemCpu=meter.Cpu,
                        Resident=mem.WS.Value,Private=mem.Private,Commit=mem.Commit.Value,Free=meter.FreeMB,
                        OrbitPrivate=resources.Orbit.Private,Minimized=Enumerable.Range(0,seen.Count).Count(i=>(mask&(1<<i))!=0),
                        WithQos=run.Scene.Keys.Count(meter.EcoApplied),WithLowMemory=run.Scene.Keys.Count(meter.HasLowMemory)};
                }
            }
            string error=run.Step(now,stamp,settings,focused,point);
            if(error!=""){EndGroupTrial("Сравнение остановлено. "+error);return;}
            if(run.Finished){
                comparisonSummary=run.Report();
                lastComparisonCsv=run.Csv();
                lastComparison="Group-AB-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv";
                EndGroupTrial("Результат A/B и CSV доступны в «Окна Player».");return;
            }
            if(run.Waiting&&!waiting){
                notice.Text=run.Hint(now);
                if(tab=="В игре")Draw();
            }else if(groupTrialProgress!=null&&tab=="В игре")groupTrialProgress.Text=run.Hint(now);
        }catch{EndGroupTrial("Сравнение остановлено. Не удалось проверить данные окон.");}
    }
}
