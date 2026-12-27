using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

sealed class LoadMeter {
    [StructLayout(LayoutKind.Sequential)] struct Memory {
        public uint Size, Load;
        public ulong Total,Available,CommitLimit,CommitAvailable,Virtual,VirtualFree,Extended;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
    [StructLayout(LayoutKind.Sequential)] struct Power {public uint Version,Control,State;}
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool GetProcessInformation(IntPtr h,int cls,ref Power power,uint size);
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h,int cls,ref Power power,uint size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static bool PowerMode(int id,string key,ref Power value,bool set){
        if(Orbit.Isolated&&id!=Self)return false;
        var h=OpenProcess(set?0x1200u:0x1000u,false,id);
        if(h==IntPtr.Zero)return false;
        try{
            if(!EfficiencySets.SameIdentity(h,id,key))return false;
            return set?SetProcessInformation(h,4,ref value,12):GetProcessInformation(h,4,ref value,12);}
        catch(EntryPointNotFoundException){return false;}
        finally{CloseHandle(h);}
    }
    static readonly int Self=GetSelf();
    static int GetSelf(){using(var p=Process.GetCurrentProcess())return p.Id;}
    public Func<Process,string,bool> MayEconomize;
    public int SharedCpu;
    public bool PreferEfficient,UseQuietTimers;
    public int TimerWindows {get{return changed.Values.Count(v=>v.TimerBefore.HasValue);}}
    public bool TimerApplied(string key){Saved s;return changed.TryGetValue(key,out s)&&s.TimerBefore.HasValue;}
    public bool EcoApplied(string key){Saved s;return changed.TryGetValue(key,out s)&&s.Qos.HasValue;}
    public bool HasLowMemory(string key){Saved s;return changed.TryGetValue(key,out s)&&s.RamPriority>0;}
    public bool UsesEfficientSet(string key){
        Saved state;return changed.TryGetValue(key,out state)&&state.AssignedSets!=null;
    }
    public bool EfficientSetAvailable(string key){
        Saved state;return changed.TryGetValue(key,out state)&&EfficiencySets.StillAvailable(state.AssignedSets);
    }
    public string AppliedPolicy {
        get{return String.Join(",",changed.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+
            (x.Value.AssignedSets!=null?"e":"")+(x.Value.TimerBefore.HasValue?"t":"")+(x.Value.RamPriority>0?"m":"")+
            (x.Value.Qos.HasValue?"q":"")+(x.Value.Priority.HasValue?"p":"")));}
    }
    public static long RestrictMask(long mask,int count){return PlayPolicy.RestrictMask(mask,count,Environment.ProcessorCount);}
    class Saved {
        public ProcessPriorityClass? Priority;
        public Power? Qos,AppliedQos,TimerBefore;
        public int Budget;
        public bool LowerMemory,Restoring,PreferSets,Quiet;
        public uint[] AssignedSets;
        public uint RamPriority;
        public long OriginalMask,LimitedMask;
        public bool Changed {get{return Priority.HasValue||Qos.HasValue||RamPriority>0||OriginalMask!=0||AssignedSets!=null||TimerBefore.HasValue;}}
    }
    const uint TimerMask=4;
    static uint WithFlag(uint value,uint flag,uint wanted){return (value&~flag)|(wanted&flag);}
    static Power? QuietTimers(int id,string key){
        var old=new Power{Version=1};
        if(!PowerMode(id,key,ref old,false)||(old.Control&TimerMask)!=0)return null;
        Power next=old;next.Version=1;next.Control|=TimerMask;next.State|=TimerMask;
        return PowerMode(id,key,ref next,true)?(Power?)old:null;
    }
    static bool RestoreTimers(int id,string key,Power before){
        var current=new Power{Version=1};
        if(!PowerMode(id,key,ref current,false))return false;
        if((current.Control&current.State&TimerMask)==0)return true;
        current.Control=WithFlag(current.Control,TimerMask,before.Control);
        current.State=WithFlag(current.State,TimerMask,before.State);
        return PowerMode(id,key,ref current,true);
    }
    static bool NotFocused(Process p){
        int foreground=ForegroundPid(GetForegroundWindow());return foreground>0&&foreground!=p.Id;
    }
    internal static void SelfTestPower(Action<bool,string> check){
        check(WithFlag(7,4,0)==3&&WithFlag(1,4,4)==5&&WithFlag(1,4,0)==1,"Restore the timer flag without replacing other process power policies");
        using(var process=Process.GetCurrentProcess()){
            var key=Key(process);var old=QuietTimers(process.Id,key);
            if(!old.HasValue){check(true,"Timer policy unavailable or already configured on the test process");return;}
            var actual=new Power{Version=1};bool observed=false,restored=false;
            try{observed=PowerMode(process.Id,key,ref actual,false)&&(actual.Control&actual.State&TimerMask)!=0;}
            finally{restored=RestoreTimers(process.Id,key,old.Value);}
            bool exact=PowerMode(process.Id,key,ref actual,false)&&(actual.Control&TimerMask)==(old.Value.Control&TimerMask)&&
                (actual.State&TimerMask)==(old.Value.State&TimerMask);
            check(observed&&restored&&exact,"Windows timer power policy round trip on the test process");
        }
    }
    Dictionary<string,Saved> changed=new Dictionary<string,Saved>();
    public string Adjust(Process p,string key,bool economize,bool lowerMemory=true,int? budget=null){
        if(Orbit.Isolated)return "";
        if(economize&&(MayEconomize==null||!MayEconomize(p,key)))economize=false;
        int pool=budget??SharedCpu;
        bool preferSets=PreferEfficient&&pool==0&&lowerMemory;
        bool quiet=UseQuietTimers&&lowerMemory;
        if(economize&&(!NotFocused(p)||lowerMemory&&!IsIconic(p.MainWindowHandle)))economize=false;
        Saved prev;
        if(economize&&changed.TryGetValue(key,out prev)&&(prev.Restoring||prev.Budget!=pool)){
            Adjust(p,key,false);
            if(changed.ContainsKey(key))return "Восстановление…";
        }
        // Keep CPU, EcoQoS and affinity stable when only the window's memory policy changes.
        if(economize&&changed.TryGetValue(key,out prev)&&prev.LowerMemory!=lowerMemory){
            if(prev.RamPriority!=0){
                if(!Ram.Restore(p,prev.RamPriority))return "Восстанавливаем приоритет ОЗУ…";
                prev.RamPriority=0;
            }
            if(lowerMemory&&NotFocused(p))prev.RamPriority=Ram.Lower(p);
            prev.LowerMemory=lowerMemory;
        }
        if(economize&&changed.TryGetValue(key,out prev)&&prev.Quiet!=quiet){
            if(prev.TimerBefore.HasValue){
                if(!RestoreTimers(p.Id,key,prev.TimerBefore.Value))return "Восстанавливаем таймеры…";
                prev.TimerBefore=null;
            }
            if(quiet&&NotFocused(p)&&IsIconic(p.MainWindowHandle))prev.TimerBefore=QuietTimers(p.Id,key);
            prev.Quiet=quiet;
        }
        if(economize&&changed.TryGetValue(key,out prev)&&prev.PreferSets!=preferSets){
            if(prev.AssignedSets!=null){
                if(!EfficiencySets.Restore(p,key,prev.AssignedSets))return "Восстанавливаем планирование…";
                prev.AssignedSets=null;
            }
            if(preferSets)prev.AssignedSets=EfficiencySets.Apply(p,key);
            prev.PreferSets=preferSets;
        }
        if(!changed.TryGetValue(key,out prev)){
            if(!economize)return "";
            if(!key.Contains("-")||p.HasExited||p.SessionId!=Players.Session||p.ProcessName!="RobloxPlayerBeta"||
                p.Id==ForegroundPid(GetForegroundWindow())||p.MainWindowHandle==IntPtr.Zero||Key(p)!=key)return "";
            prev=new Saved{Budget=pool,LowerMemory=lowerMemory,PreferSets=preferSets,Quiet=quiet};changed[key]=prev;
            if(preferSets)prev.AssignedSets=EfficiencySets.Apply(p,key);
            if(!NotFocused(p)||lowerMemory&&!IsIconic(p.MainWindowHandle))return Adjust(p,key,false);
            try{
                var pr=p.PriorityClass;
                if(pr==ProcessPriorityClass.Normal&&NotFocused(p)){
                    p.PriorityClass=ProcessPriorityClass.BelowNormal;
                    prev.Priority=pr;
                }
            }catch{}
            if(lowerMemory)prev.RamPriority=Ram.Lower(p);
            if(pool>0){
                try{
                    long mask=p.ProcessorAffinity.ToInt64(),limited=RestrictMask(mask,pool);
                    if(mask!=limited&&NotFocused(p)){
                        p.ProcessorAffinity=new IntPtr(limited);
                        prev.OriginalMask=mask;prev.LimitedMask=limited;
                    }
                }catch{}
            }
            var previous=new Power{Version=1};
            if(PowerMode(p.Id,key,ref previous,false)&&(previous.Control&1)==0){
                Power q=previous;q.Version=1;q.Control|=1;q.State|=1;
                if(!p.HasExited&&NotFocused(p)&&PowerMode(p.Id,key,ref q,true)){prev.Qos=previous;prev.AppliedQos=q;}
            }
            if(quiet&&NotFocused(p)&&IsIconic(p.MainWindowHandle))prev.TimerBefore=QuietTimers(p.Id,key);
            if(!NotFocused(p)||lowerMemory&&!IsIconic(p.MainWindowHandle))economize=false;
        }
        if(!economize){
            prev.Restoring=true;
            if(prev.TimerBefore.HasValue&&RestoreTimers(p.Id,key,prev.TimerBefore.Value))prev.TimerBefore=null;
            if(prev.AssignedSets!=null&&EfficiencySets.Restore(p,key,prev.AssignedSets))prev.AssignedSets=null;
            if(prev.OriginalMask!=0){
                try{
                    if(p.ProcessorAffinity.ToInt64()==prev.LimitedMask)p.ProcessorAffinity=new IntPtr(prev.OriginalMask);
                    prev.OriginalMask=0;
                }catch{}
            }
            if(prev.RamPriority!=0&&Ram.Restore(p,prev.RamPriority))prev.RamPriority=0;
            if(prev.Priority.HasValue){
                try{if(p.PriorityClass==ProcessPriorityClass.BelowNormal)p.PriorityClass=prev.Priority.Value;prev.Priority=null;}catch{}
            }
            if(prev.Qos.HasValue){
                Power now=new Power{Version=1},prior=prev.Qos.Value,applied=prev.AppliedQos.Value;
                if(!p.HasExited&&PowerMode(p.Id,key,ref now,false)){
                    if((now.Control&1)!=(applied.Control&1)||(now.State&1)!=(applied.State&1))prev.Qos=null;
                    else{
                        now.Control=(now.Control&~1u)|(prior.Control&1u);now.State=(now.State&~1u)|(prior.State&1u);
                        if(PowerMode(p.Id,key,ref now,true))prev.Qos=null;
                    }
                }
            }
            if(!prev.Changed)changed.Remove(key);
            return prev.Changed?"Восстановление…":"";
        }
        if(!prev.Changed){changed.Remove(key);return "Без изменений";}
        return (prev.Priority.HasValue?"BelowNormal ":"")+(prev.Qos.HasValue?"EcoQoS ":"")+(prev.RamPriority>0?"Приоритет ОЗУ 2 ":"")+(prev.OriginalMask!=0?"ЛП "+BitCount(prev.LimitedMask):"")+(prev.AssignedSets!=null?"Эко-ядер "+prev.AssignedSets.Length:"")+(prev.TimerBefore.HasValue?" Таймеры Эко":"");
    }
    [DllImport("user32.dll",EntryPoint="GetForegroundWindow")] static extern IntPtr NativeForeground();
    public static IntPtr GetForegroundWindow(){return Orbit.Isolated?IntPtr.Zero:NativeForeground();}
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint id);
    public static int ForegroundPid(IntPtr hwnd){
        uint id;
        return hwnd!=IntPtr.Zero&&GetWindowThreadProcessId(hwnd,out id)!=0?(int)id:0;
    }
    public static void Minimize(Process p){ShowWindowAsync(p.MainWindowHandle,6);}
    public static string Key(Process p){
        try{return p.Id+"-"+p.StartTime.ToUniversalTime().Ticks;}catch{return p.Id.ToString();}
    }
    public bool HasAdjustments {get{return changed.Count>0;}}
    public int EfficientWindows {get{return changed.Values.Count(v=>v.AssignedSets!=null);}}
    public void RestoreForeground(string key){
        if(!String.IsNullOrEmpty(key)&&changed.ContainsKey(key))RestoreOne(key);
    }
    internal static bool ChangedProcess(string known,string observed){
        return !String.IsNullOrEmpty(observed)&&observed.Contains("-")&&known!=observed;
    }
    // Unknown process identity or transient access failure must retain the saved state.
    void RestoreOne(string key){
        Process p;
        try{p=Process.GetProcessById(int.Parse(key.Split('-')[0]));}
        catch(ArgumentException){changed.Remove(key);return;}
        catch{return;}
        using(p)try{
            if(p.HasExited){changed.Remove(key);return;}
            var actual=Key(p);
            if(ChangedProcess(key,actual)){changed.Remove(key);return;}
            if(actual==key&&p.SessionId==Players.Session&&p.ProcessName=="RobloxPlayerBeta")Adjust(p,key,false);
        }catch{}
    }
    public bool Restore(){
        foreach(var key in changed.Keys.ToArray())RestoreOne(key);
        return !HasAdjustments;
    }
    public double CpuFor(string key){return rates.Cached(key);}
    public static int BitCount(long mask){
        ulong bits=unchecked((ulong)mask);int n=0;while(bits!=0){bits&=bits-1;n++;}return n;
    }
    public bool PoolApplied(Process p,string key){
        Saved s;
        try{return changed.TryGetValue(key,out s)&&s.OriginalMask!=0&&p.ProcessorAffinity.ToInt64()==s.LimitedMask;}
        catch{return false;}
    }
    public long FreeMB=-1,TotalMB,UsedMB,ExtraMB;
    public long? CommitRoomMB;
    public bool RamReady=true;
    public string GraceKey="";
    public readonly PoolWatch Pool=new PoolWatch();
    public string PoolSignature="";
    public int PoolFlags;
    public bool PoolComplete;
    class Observation {
        public long Stamp,FreeMB;
        public double Player,System;
    }
    readonly Queue<Observation> recent=new Queue<Observation>();
    string sampleSet="";
    public string Recent(){
        if(recent.Count<2)return "Собираем данные при текущем количестве окон…";
        long start=recent.Peek().Stamp,prior=start;
        double system=0,player=0;
        foreach(var point in recent){
            long dt=point.Stamp-prior;
            system+=point.System*dt;player+=point.Player*dt;prior=point.Stamp;
        }
        double span=prior-start;
        return "За "+((prior-start)/Stopwatch.Frequency)+" с    ·    CPU в среднем "+(system/span).ToString("0")+"%    ·    Player "+(player/span).ToString("0.0")+"%    ·    Мин. свободно "+(recent.Min(r=>r.FreeMB)/1024.0).ToString("0.0")+" ГиБ";
    }
    public void Observe(string signature,long stamp,bool complete=true){
        if(signature!=sampleSet){recent.Clear();sampleSet=signature;return;}
        if(!complete){recent.Clear();return;}
        while(recent.Count>0&&stamp-recent.Peek().Stamp>60*Stopwatch.Frequency)recent.Dequeue();
        if(Cpu>=0&&(recent.Count==0||stamp-recent.Last().Stamp>=Stopwatch.Frequency))
            recent.Enqueue(new Observation{Stamp=stamp,FreeMB=FreeMB,Player=PlayerCpu,System=Cpu});
    }
    public double Cpu=-1,PlayerCpu,ExtraCpu;
    public int ExtraCount;
    public bool ExtraCpuReady,ExtraMemoryReady;
    public long? ExtraPrivateMB;
    string extraIdentity="";
    public string ExtrasText(){
        if(extraNames.Count==0)return "";
        return "Программы   "+ExtraCount+"   ·   CPU "+(ExtraCpuReady?ExtraCpu.ToString("0.0")+"%":"…")+
            "   ·   "+(ExtraPrivateMB.HasValue?"частная ОЗУ "+ExtraPrivateMB.Value+" МиБ":ExtraMemoryReady?"рабочий набор "+ExtraMB+" МиБ":"ОЗУ —");
    }
    // Both CPU counters share one monotonic boundary. Extra UI refreshes only
    // update live memory, window state and presentation between samples.
    static readonly long StaleTicks=6L*Stopwatch.Frequency;
    internal static readonly long PollTicks=Stopwatch.Frequency*3L/2;
    long idleLast,totalLast;
    bool measured,hasBaseline;
    public long SampleStamp {get;private set;}
    // Non-null only during an update which advanced the system counters.
    // Ad-hoc UI refreshes cannot accidentally reuse a previous sample.
    internal WindowCounters CurrentCounters {get;private set;}
    public bool PlayerCpuReady {get;private set;}
    public bool SystemFresh {get{return FreshAt(Stopwatch.GetTimestamp());}}
    internal bool FreshAt(long now){
        return Cpu>=0&&Cpu<=100&&FreeMB>=0&&(!measured||
            (TotalMB>0&&now>=SampleStamp&&now-SampleStamp<=StaleTicks));
    }
    internal sealed class ProcessRates {
        readonly Dictionary<string,double> cached=new Dictionary<string,double>();
        Dictionary<string,long> current=new Dictionary<string,long>(),previous=new Dictionary<string,long>();
        long lastStamp,interval;
        public void Begin(long stamp){
            var old=previous;previous=current;current=old;current.Clear();cached.Clear();
            interval=stamp-lastStamp;lastStamp=stamp;
        }
        public double Cached(string key){
            double rate;
            return cached.TryGetValue(key,out rate)?rate:-1;
        }
        public double Read(string key,long ticks){
            current[key]=ticks;
            long before;
            if(interval<=0||interval>StaleTicks||!previous.TryGetValue(key,out before)||before>ticks)return -1;
            double seconds=interval/(double)Stopwatch.Frequency;
            return cached[key]=Math.Min(100,(ticks-before)/100000.0/seconds/Environment.ProcessorCount);
        }
    }
    readonly ProcessRates rates=new ProcessRates();
    // Cache the user-supplied filter only. Processes, their identities and
    // measurements are still resolved independently on each sampling pass.
    internal sealed class ExtraNames {
        string source;
        HashSet<string> names;
        internal string Single {get;private set;}
        internal int Count {get{return names==null?0:names.Count;}}
        internal bool Contains(string name){return names!=null&&names.Contains(name);}
        internal bool Update(string input){
            if(String.Equals(source,input,StringComparison.Ordinal))return false;
            var parsed=String.IsNullOrWhiteSpace(input)?null:ParseNames(input);
            names=parsed!=null&&parsed.Length>0?new HashSet<string>(parsed,StringComparer.OrdinalIgnoreCase):null;
            Single=Count==1?parsed[0]:null;
            source=input;return true;
        }
    }
    readonly ExtraNames extraNames=new ExtraNames();
    public Dictionary<string,string> Details=new Dictionary<string,string>();
    public void SystemLoad(){
        // The quick launcher takes a separate 180 ms measurement before opening.
        ReadSystem(Stopwatch.GetTimestamp(),Stopwatch.Frequency/10);
    }
    bool ReadSystem(long stamp,long period){
        CommitRoomMB=ResourceRead.CommitRoom();
        var m=new Memory{Size=(uint)Marshal.SizeOf(typeof(Memory))};
        bool memoryOk=GlobalMemoryStatusEx(ref m)&&m.Total>0&&m.Available<=m.Total;
        long idle,k,u;
        bool cpuOk=GetSystemTimes(out idle,out k,out u);
        return RecordSystem(stamp,period,memoryOk?(long)(m.Available/1048576):-1,
            memoryOk?(long)(m.Total/1048576):0,cpuOk?idle:-1,cpuOk?k+u:-1);
    }
    internal bool RecordSystem(long stamp,long period,long free,long physical,long idle,long total){
        measured=true;
        bool memoryOk=free>=0&&physical>0&&free<=physical;
        FreeMB=memoryOk?free:-1;TotalMB=memoryOk?physical:0;
        bool countersOk=idle>=0&&total>0&&total>=idle;
        long elapsed=stamp-SampleStamp;
        if(hasBaseline&&countersOk&&elapsed>=0&&elapsed<period)return false;
        long totalDelta=total-totalLast,idleDelta=idle-idleLast;
        bool valid=hasBaseline&&countersOk&&elapsed>0&&elapsed<=StaleTicks&&
            totalDelta>0&&idleDelta>=0&&idleDelta<=totalDelta;
        Cpu=valid?100.0*(totalDelta-idleDelta)/totalDelta:-1;
        SampleStamp=stamp;idleLast=idle;totalLast=total;hasBaseline=countersOk;
        return true;
    }
    // Reuse the monitor's raw sample. Its system and process rates must not be
    // copied because the test has an independent baseline after the warm-up.
    internal bool TryRecordTest(LoadMeter live,WindowCounters counters,IDictionary<string,int> windows){
        if(live==null||live==this||counters==null||!live.FreshAt(counters.Stamp)||
           !counters.Matches(live.SampleStamp,windows)||!live.hasBaseline||
           hasBaseline&&(counters.Stamp<=SampleStamp||counters.Stamp-SampleStamp<PollTicks))return false;
        if(!RecordSystem(counters.Stamp,PollTicks,live.FreeMB,live.TotalMB,live.idleLast,live.totalLast))return false;
        CommitRoomMB=live.CommitRoomMB;
        double cpu;long ws;bool ready;
        counters.UpdateRates(rates,out cpu,out ws,out ready);
        RamReady=true;UsedMB=ws/1048576;
        PlayerCpuReady=ready&&Cpu>=0;
        PlayerCpu=PlayerCpuReady?cpu:0;
        return true;
    }
    public void Update(Process[] wins,bool eco,string extras,Dictionary<string,PlayPolicy.Decision> policy=null,bool readOnly=false,bool captureComplete=true){
        bool sample=ReadSystem(Stopwatch.GetTimestamp(),PollTicks);
        CurrentCounters=sample?new WindowCounters(SampleStamp,wins.Length,captureComplete):null;
        if(sample)rates.Begin(SampleStamp);
        long playerBytes=0,extraBytes=0;
        PlayerCpu=0;Details.Clear();
        var observedKeys=new string[wins.Length];
        var poolMembers=new List<PoolWatch.Member>();
        bool validPool=true;int poolFlags=0,ordinal=0;
        bool restoring=!readOnly&&changed.Count>0;
        int fg=restoring?ForegroundPid(GetForegroundWindow()):0;
        for(int i=0;i<wins.Length;i++){
            var p=wins[i];
            string key=observedKeys[i]=Key(p);
            if(!restoring)continue;
            try{
                PlayPolicy.Decision d;
                if(changed.ContainsKey(key)&&(key==GraceKey||p.Id==fg||policy!=null&&policy.TryGetValue(key,out d)&&d.Protected))
                    Adjust(p,key,false);
            }catch{}
        }
        // Validate the entire sample before applying any new restrictions. A
        // permission or foreground check still uses fresh state inside Adjust.
        if(sample)for(int i=0;i<wins.Length;i++){
            WindowCounters.Reading ignored;
            try{if(!CurrentCounters.Capture(i,wins[i].Id,observedKeys[i],out ignored))break;}
            catch{break;}
        }
        bool trusted=captureComplete&&(!sample||CurrentCounters.Complete);
        bool complete=trusted;
        foreach(var p in wins){
            int slot=ordinal++;
            try{
                string key=observedKeys[slot];
                bool mini=IsIconic(p.MainWindowHandle);
                string state="";
                PlayPolicy.Decision d;
                int expectedPool=0;
                if(!readOnly){
                    if(!trusted){Adjust(p,key,false);}
                    else if(key==GraceKey){var removed=Adjust(p,key,false);state=removed==""?"Возврат без ограничений":removed;}
                    else if(policy!=null&&policy.TryGetValue(key,out d)){
                        expectedPool=d.Economize?d.SharedCpu:0;
                        var result=Adjust(p,key,d.Economize,d.LowerMemory,d.SharedCpu);
                        state=d.Reason+(result.Length==0?"":"   ·   "+result);
                    }else {expectedPool=eco&&mini?SharedCpu:0;state=Adjust(p,key,eco&&mini);}
                }
                long bytes;
                double cpu;
                if(sample){
                    WindowCounters.Reading row;
                    if(!CurrentCounters.TryGet(slot,p.Id,SampleStamp,out row)){
                        complete=false;validPool=false;continue;
                    }
                    bytes=row.Memory.Resident;
                    cpu=rates.Read(key,row.CpuTicks);
                }else{
                    bytes=p.WorkingSet64;
                    cpu=rates.Cached(key);
                }
                long mb=bytes/1048576;playerBytes+=bytes;
                if(cpu<0)complete=false;else PlayerCpu+=cpu;
                if(expectedPool>0){
                    try{
                        long actual=p.ProcessorAffinity.ToInt64();
                        long target=RestrictMask(-1L,expectedPool);
                        if(target==-1L||actual==0||(actual&~target)!=0||!key.Contains("-"))validPool=false;
                        else{
                            poolMembers.Add(new PoolWatch.Member{Key=key,Mask=actual,Cpu=cpu});
                            if(slot<30)poolFlags|=1<<slot;else validPool=false;
                        }
                    }catch{validPool=false;}
                }
                Details[key]=mb+" МиБ    ·    CPU "+(cpu<0?"…":cpu.ToString("0.0")+"%")+(state!=""?"    ·    "+state:mini?"    ·    Свёрнуто":"");
            }catch{complete=false;validPool=false;}
        }
        RamReady=trusted&&Details.Count==wins.Length;
        PoolComplete=validPool&&RamReady;
        PoolFlags=poolFlags;
        PoolSignature=PoolComplete?String.Join(",",poolMembers.Select(x=>x.Key+"="+x.Mask)):"?";
        Pool.Read(poolMembers,Environment.ProcessorCount,PoolComplete&&complete&&SystemFresh,SampleStamp);
        if(!readOnly&&changed.Count>0){
            var active=new HashSet<string>(observedKeys);
            foreach(string k in changed.Keys.Where(x=>!active.Contains(x)).ToArray())RestoreOne(k);
        }
        bool extrasChanged=extraNames.Update(extras);
        if(sample||extrasChanged){
            ExtraCpu=0;ExtraCount=0;ExtraPrivateMB=null;ExtraMemoryReady=ExtraCpuReady=false;
            if(extraNames.Count>0){
                bool ok=true,privateKnown=true,cpuKnown=true;
                var keys=new List<string>();
                long personal=0;
                try{
                    foreach(var p in Orbit.Isolated?new[]{Process.GetCurrentProcess()}:extraNames.Single!=null?Process.GetProcessesByName(extraNames.Single):Process.GetProcesses()){
                        using(p)try{
                            if(!extraNames.Contains(p.ProcessName)||p.SessionId!=Players.Session)continue;
                            string key=Key(p);
                            ExtraCount++;keys.Add(key);
                            ResourceRead.Bytes size;
                            if(ResourceRead.Read(p.Id,out size)){
                                extraBytes+=size.Resident;personal+=size.Private;privateKnown&=size.KnownPrivate;
                            }else {privateKnown=false;extraBytes+=p.WorkingSet64;}
                            double rate=sample?rates.Read(key,p.TotalProcessorTime.Ticks):rates.Cached(key);
                            if(rate>=0)ExtraCpu+=rate;else cpuKnown=false;
                        }catch{ok=false;}
                    }
                }catch{ok=false;}
                string identity=String.Join(",",keys.OrderBy(x=>x));
                ExtraMemoryReady=ok;
                if(ok&&privateKnown)ExtraPrivateMB=personal/1048576;
                ExtraCpuReady=ok&&!extrasChanged&&identity==extraIdentity&&cpuKnown&&ExtraCpu<=101&&SystemFresh;
                extraIdentity=ok?identity:"?";
            }else extraIdentity="";
            ExtraMB=extraBytes/1048576;
        }
        UsedMB=playerBytes/1048576;
        PlayerCpuReady=complete&&RamReady&&(wins.Length==0||Cpu>=0);
        if(!PlayerCpuReady)PlayerCpu=0;
        Observe(String.Join(",",observedKeys),SampleStamp,PlayerCpuReady&&SystemFresh);
    }
    public static string[] ParseNames(string names){
        return (names??"").Split(',').Select(x=>System.Text.RegularExpressions.Regex.Replace(x.Trim(),@"(?i)\.exe$",""))
            .Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"^[\p{L}0-9_ .-]{1,60}$")&&!s.Equals("RobloxPlayerBeta",StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
    }
    public string Hold(Catalog c,int open,int count,bool web){
        if(!web&&!Players.LaunchAllowed(true,count))return "Player уже работает. Текущая игра сохранена.";
        if(web&&open>=c.WebSlots())return "Закройте одну страницу Orbit";
        if(FreeMB>=0&&FreeMB<c.ReserveGB*1024L)return "Мало свободной памяти";
        if(!SystemFresh)return "Ждём свежих данных CPU и ОЗУ";
        if(CommitRoomMB.HasValue&&CommitRoomMB.Value<1024)return "Менее 1 ГиБ до предела выделения памяти Windows";
        if(Cpu>=c.CpuLimit)return "Высокая загрузка процессора";
        return "";
    }
}
