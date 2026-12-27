using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

// Windows x64. Keep physical residency, private commitment and shared pages distinct.
internal static class ResourceRead {
    [StructLayout(LayoutKind.Sequential)] struct Perf {
        public uint Size;
        public ulong Total,Limit,Peak,Physical,Available,Cache,Kernel,Paged,Nonpaged,Page;
        public uint Handles,Processes,Threads;
    }
    [StructLayout(LayoutKind.Sequential)] struct Counters {
        public uint Size,Faults;
        public ulong PeakWS,WS,PeakPP,PP,PeakNP,NP,Page,PeakPage,Commit,PrivateWS,Shared;
    }
    [DllImport("psapi.dll")] static extern bool GetPerformanceInfo(ref Perf p,uint sz);
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h,ref Counters m,uint sz);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    const long MiB=1048576;
    public static long? CommitRoom(){
        var info=new Perf{Size=(uint)Marshal.SizeOf(typeof(Perf))};
        if(!GetPerformanceInfo(ref info,info.Size)||info.Page==0||info.Limit==0||info.Total>info.Limit||
            info.Limit>long.MaxValue/info.Page)return null;
        return (long)((info.Limit-info.Total)*info.Page)/MiB;
    }
    public struct Bytes {
        public long Resident,Private,Commit;
        public bool KnownPrivate;
    }
    public static bool Read(int pid,out Bytes value){
        long ignored,ticks;
        return Read(pid,false,out value,out ignored,out ticks);
    }
    internal static bool ReadWindow(int pid,out WindowCounters.Reading value){
        value=new WindowCounters.Reading();
        return Read(pid,true,out value.Memory,out value.StartedUtc,out value.CpuTicks);
    }
    static bool Read(int pid,bool identify,out Bytes value,out long startedUtc,out long cpuTicks){
        value=new Bytes();startedUtc=0;cpuTicks=-1;
        if(Orbit.Isolated&&pid!=own)return false;
        var h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return false;
        try{
            // Older Windows builds may fill only the EX fields of a larger buffer.
            var fields=new Counters{Size=96,PrivateWS=ulong.MaxValue};
            if(!GetProcessMemoryInfo(h,ref fields,96)){
                fields=new Counters{Size=80};
                if(!GetProcessMemoryInfo(h,ref fields,80))return false;
            }
            if(fields.Size<80||fields.WS>long.MaxValue||fields.Commit>long.MaxValue)return false;
            value.Resident=(long)fields.WS;value.Commit=(long)fields.Commit;
            value.KnownPrivate=fields.Size>=96&&fields.PrivateWS<=fields.WS;
            if(value.KnownPrivate)value.Private=(long)fields.PrivateWS;
            // Get the identity from the same handle. Reopening by PID risks sampling a replacement.
            long created,exited,kernel,user;
            if(identify){
                if(!GetProcessTimes(h,out created,out exited,out kernel,out user)||created<=0||
                    created>DateTime.MaxValue.ToFileTimeUtc()||kernel<0||user<0||kernel>long.MaxValue-user)return false;
                startedUtc=DateTime.FromFileTimeUtc(created).Ticks;
                cpuTicks=kernel+user;
            }
            return true;
        }finally{CloseHandle(h);}
    }
    public sealed class Totals {
        public int Count,ReadCount;
        long ws,commit,privateBytes;
        bool allPrivate=true;
        public bool Complete {get{return Count==ReadCount;}}
        public long? WS {get{return Complete?(long?)(ws/MiB):null;}}
        public long? Private {get{return Complete&&allPrivate?(long?)(privateBytes/MiB):null;}}
        public long? Commit {get{return Complete?(long?)(commit/MiB):null;}}
        public void Add(int id){
            Bytes m;
            bool read=Read(id,out m);
            Include(read,m);
        }
        internal void Include(bool read,Bytes m){
            Count++;
            if(!read)return;
            ws+=m.Resident;commit+=m.Commit;privateBytes+=m.Private;ReadCount++;
            allPrivate&=m.KnownPrivate;
        }
    }
    static readonly int own=Process.GetCurrentProcess().Id;
    public sealed class Snapshot {
        Dictionary<string,Bytes> games;
        public Totals Game=new Totals(),Idle=new Totals(),Dialog=new Totals(),Web=new Totals(),Orbit=new Totals();
        public bool Complete,WebKnown;
        public long Stamp;
        public string Signature;
        internal bool TryGame(string windowKey,out Bytes bytes){
            bytes=new Bytes();
            return games!=null&&windowKey!=null&&games.TryGetValue(windowKey,out bytes);
        }
        internal void IncludeGame(int pid,long startedUtc,bool read,Bytes bytes){
            Game.Include(read,bytes);
            if(!read||pid<=0||startedUtc<=0||startedUtc>DateTime.MaxValue.Ticks)return;
            if(games==null)games=new Dictionary<string,Bytes>(StringComparer.Ordinal);
            games[pid+"-"+startedUtc]=bytes;
        }
        public static Snapshot Take(Players.Batch batch,HashSet<int> dialogIds,int[] webIds,bool known,long stamp,string signature,WindowCounters counters=null){
            var r=new Snapshot{Stamp=stamp,Signature=signature,Complete=batch.Complete,WebKnown=known};
            if(counters!=null&&(!counters.Complete||counters.Stamp!=stamp||counters.Count!=batch.Windows.Length))r.Complete=false;
            for(int i=0;i<batch.Windows.Length;i++){
                int id=batch.Windows[i].Id;
                WindowCounters.Reading row;
                bool read=counters==null?ReadWindow(id,out row):counters.TryGet(i,id,stamp,out row);
                if(!read)r.Complete=false;
                if(dialogIds.Contains(id)){r.Dialog.Include(read,row.Memory);continue;}
                r.IncludeGame(id,row.StartedUtc,read,row.Memory);
            }
            foreach(var p in batch.WithoutWindow)r.Idle.Add(p.Id);
            r.Orbit.Add(own);
            foreach(int pid in webIds.Distinct())r.Web.Add(pid);
            return r;
        }
    }
}

// CPU occupancy represents time in the union of the masks actually observed, not reserved capacity.
internal sealed class PoolWatch {
    public struct Member {
        public string Key;
        public long Mask;
        public double Cpu;
    }
    string signature;
    long stamp=-1;
    int high,ok;
    public double? Load;
    public int Windows,Width;
    public bool Alert;
    public static double? Fraction(double used,int width,int total){
        if(width<1||width>total||total<1||!(used>=0&&used<=101))return null;
        var rate=used*total/width;
        return rate>104?null:(double?)Math.Min(100,rate);
    }
    public void Read(List<Member> list,int logical,bool valid,long when){
        string id=String.Join(",",list.OrderBy(x=>x.Key).Select(x=>x.Key+"/"+x.Mask));
        bool change=signature!=id;
        signature=id;
        Windows=list.Count;
        long mask=0;double used=0;
        foreach(var p in list){mask|=p.Mask;used+=p.Cpu;valid&=p.Mask!=0&&p.Cpu>=0;}
        Width=LoadMeter.BitCount(mask);
        if(change||Windows==0||!valid||Width==0){
            Load=null;Alert=false;high=ok=0;stamp=when;return;
        }
        if(stamp==when)return;
        stamp=when;
        Load=Fraction(used,Width,logical);
        if(!Load.HasValue){high=ok=0;Alert=false;return;}
        high=Load>=85?high+1:0;ok=Load<76?ok+1:0;
        if(high>=3)Alert=true;
        if(ok>=3)Alert=false;
    }
}

internal sealed class RoleTracker {
    string last;
    bool changed;
    public int? Foreground;
    public int MinimizedBits;
    public bool Transition;
    public void Observe(int? front,int mask,string pool){
        var next=(front.HasValue?front.Value.ToString():"_")+"/"+mask+"/"+pool;
        if(last!=null&&next!=last)changed=true;
        last=next;Foreground=front;MinimizedBits=mask;
    }
    public void Boundary(){Transition=changed;changed=false;}
    public void Reset(){last=null;changed=Transition=false;Foreground=null;MinimizedBits=0;}
}
