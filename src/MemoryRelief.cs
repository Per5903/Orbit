using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

partial class Orbit {
    // Opt-in, under genuine memory pressure only. A single request for one eligible
    // process at a time. Never use recurring working set caps.
    sealed class ReliefPolicy {
        readonly Dictionary<string,long> since=new Dictionary<string,long>(StringComparer.Ordinal);
        readonly HashSet<string> attempted=new HashSet<string>(StringComparer.Ordinal);
        long previous=-1;
        int low;
        public void Break(){since.Clear();low=0;previous=-1;}
        public bool Tried(string key){return attempted.Contains(key);}
        public void Mark(string key){attempted.Add(key);since.Remove(key);low=0;}
        internal static long Threshold(long total,int reserve){
            if(total<=0||reserve<1)return 0;
            return Math.Min(reserve*1024L,total/10);
        }
        public string Select(long stamp,bool valid,double cpu,int cpuLimit,long available,long threshold,Dictionary<string,long> eligible){
            if(!valid||stamp<0||!(cpu>=0&&cpu<Math.Min(77,cpuLimit-4))||available<0||threshold<1||eligible==null){
                Break();return null;
            }
            if(previous>=0&&(stamp<previous||stamp-previous>6L*Stopwatch.Frequency))Break();
            foreach(var k in since.Keys.Where(k=>!eligible.ContainsKey(k)).ToList())since.Remove(k);
            foreach(var pair in eligible){
                if(attempted.Contains(pair.Key)||!LaunchFlight.Strong(pair.Key)||pair.Value<512){since.Remove(pair.Key);continue;}
                if(!since.ContainsKey(pair.Key))since.Add(pair.Key,stamp);
            }
            if(available>=threshold)low=0;
            if(previous==stamp)return null;
            previous=stamp;
            if(available<threshold)low=Math.Min(low+1,6);
            if(low<6)return null;
            return since.Where(v=>stamp-v.Value>=30L*Stopwatch.Frequency).OrderByDescending(v=>eligible[v.Key])
                .ThenBy(v=>v.Value).ThenBy(v=>v.Key,StringComparer.Ordinal).Select(v=>v.Key).FirstOrDefault();
        }
        internal static void SelfTest(Action<bool,string> check){
            var p=new ReliefPolicy();
            const string first="701-123",second="702-321";
            var candidates=new Dictionary<string,long>{{first,700},{second,1400},{"703-456",195},{"1",2048}};
            long t=Stopwatch.Frequency;
            Func<int,long,string> next=(i,mb)=>p.Select(i*t,true,48,85,mb,3000,candidates);
            check(Threshold(32768,5)==3276&&Threshold(65536,3)==3072&&Threshold(0,5)==0,"Pressure limit never exceeds 10% of physical RAM or the configured reserve");
            bool idle=true;for(int i=0;i<30;i+=2)idle&=next(i,2000)==null;
            check(idle&&next(30,2000)==second&&next(30,2000)==null,"Wait for a long minimized interval and choose exactly one large private working set");
            p.Mark(second);
            for(int i=32;i<56;i+=2)idle&=next(i,8000)==null;
            for(int i=56;i<66;i+=2)idle&=next(i,2500)==null&&next(i,2500)==null;
            check(idle&&next(66,2500)==first&&p.Tried(second),"No repeated request after recovery and six new pressure samples required");
            candidates.Remove(first);next(67,2300);candidates[first]=900;
            check(next(68,2300)==null&&next(70,2300)==null,"Leaving the eligible set, even briefly, cancels the 30-second hold");
            check(p.Select(72*t,true,90,85,2300,3000,candidates)==null&&next(100,2300)==null&&p.Tried(second),
                "A busy system or a clock gap cancels the pending release without resetting prior attempts");
        }
    }
    readonly ReliefPolicy relief=new ReliefPolicy();
    string memoryReview;
    long memoryReviewAt,privateBefore;
    void ReviewRelease(string key,long before){
        memoryReview=key;privateBefore=before;memoryReviewAt=meter.SampleStamp+16L*Stopwatch.Frequency;
    }
    void ServiceRelief(Process[] wins,Dictionary<string,PlayPolicy.Decision> decisions){
        if(Isolated||testingMode||closedApp)return;
        if(memoryReview!=null){
            string key=memoryReview;
            PlayPolicy.Decision decision;
            if(!MayManage(key)||!goodSnapshot||decisions==null||!decisions.TryGetValue(key,out decision)||!decision.LowerMemory||
                meter.SampleStamp>memoryReviewAt+8L*Stopwatch.Frequency)memoryReview=null;
            else if(meter.SampleStamp>=memoryReviewAt){
                ResourceRead.Bytes bytes;
                if(resources!=null&&resources.Stamp==meter.SampleStamp&&resources.TryGame(key,out bytes)&&bytes.KnownPrivate){
                    string info="Частная ОЗУ через 16 с   ·   PID "+seen[key]+"    "+SizeMB(privateBefore)+" → "+SizeMB(bytes.Private/1048576);
                    Log(info);if(tab=="Нагрузка"||tab=="В игре")notice.Text=info;
                }
                memoryReview=null;
            }
        }
        if(!data.RelieveMemory||decisions==null||wins.Length==0||!goodSnapshot||pausedByUser||playerDialogOpen||restorePending||
            comparison!=null||sampling!=null||queueRunning||busy||plan!=null||LaunchBusy||webLife.Draining!=0||sessions.Count!=0||
            meter.GraceKey!=""||meter.Pool.Alert||efficientGuard.Paused||!meter.SystemFresh||!meter.PlayerCpuReady||
            resources==null||!resources.Complete||resources.Stamp!=meter.SampleStamp||resources.Idle.Count!=0||
            DateTime.UtcNow-lastRelease<TimeSpan.FromMinutes(5)){
            relief.Break();return;
        }
        var allowed=new Dictionary<string,long>(StringComparer.Ordinal);
        int fg=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
        foreach(var p in wins){
            var key=WindowKey(p);
            PlayPolicy.Decision decision;ResourceRead.Bytes bytes;
            if(key==primaryKey||p.Id==fg||!decisions.TryGetValue(key,out decision)||!decision.Economize||!decision.LowerMemory||
                !MayManage(p,key)||relief.Tried(key)||!LoadMeter.IsIconic(p.MainWindowHandle)||meter.CpuFor(key)<0||
                meter.CpuFor(key)>Math.Max(3.0,150.0/Environment.ProcessorCount)||!resources.TryGame(key,out bytes)||!bytes.KnownPrivate)continue;
            allowed[key]=bytes.Private/1048576;
        }
        string pick=relief.Select(meter.SampleStamp,fg>0,meter.Cpu,data.CpuLimit,meter.FreeMB,ReliefPolicy.Threshold(meter.TotalMB,data.ReserveGB),allowed);
        if(pick==null)return;
        var target=wins.FirstOrDefault(p=>WindowKey(p)==pick);
        if(target==null||!MayManage(target,pick)||!SafeToPark(target.Id,LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow()))||
           PlayerDialog(target)||!LoadMeter.IsIconic(target.MainWindowHandle))return;
        relief.Mark(pick);
        if(!Ram.Release(target)){Log("Windows отклонила разгрузку ОЗУ. Для этого окна повторов не будет.");return;}
        lastRelease=DateTime.UtcNow;
        ReviewRelease(pick,allowed[pick]);
        Log("Мало свободной ОЗУ. Windows приняла разовый запрос для свёрнутого окна   ·   PID "+target.Id);
    }
}
