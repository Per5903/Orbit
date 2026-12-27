using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

// Windows 10+ CPU Sets are a scheduler preference. Do not combine with an affinity
// restriction, alter existing CPU set assignments, or assume numbering maps to core type.
static class EfficiencySets {
    [DllImport("kernel32.dll")]static extern bool GetSystemCpuSetInformation([Out]byte[] bytes,uint size,out uint written,IntPtr process,uint flags);
    [DllImport("kernel32.dll")]static extern bool GetProcessDefaultCpuSets(IntPtr process,[Out]uint[] ids,uint count,out uint needed);
    [DllImport("kernel32.dll")]static extern bool SetProcessDefaultCpuSets(IntPtr process,uint[] ids,uint count);
    [DllImport("kernel32.dll")]static extern bool GetProcessTimes(IntPtr process,out long birth,out long end,out long kernel,out long user);
    [DllImport("kernel32.dll")]static extern uint GetProcessId(IntPtr process);
    [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    internal sealed class Core {
        public uint Id;
        public int Group,Index,Physical,Rank,Flags;
    }
    // Parked and allocated flags can change without any change in processor count.
    // Share one immutable snapshot across the clients in a polling pass.
    static readonly object cacheLock=new object();
    static uint[] cachedIds;
    static long detectedAt;
    static uint[] Available(){
        lock(cacheLock){
            long now=Stopwatch.GetTimestamp();
            if(cachedIds==null||now<detectedAt||now-detectedAt>=2L*Stopwatch.Frequency){
                cachedIds=Detect().Select(core=>core.Id).ToArray();
                detectedAt=now;
            }
            return cachedIds;
        }
    }
    public static int Count {get{return Available().Length;}}
    internal static bool StillAvailable(uint[] ids){
        return ids!=null&&ids.Length>=2&&SameSet(Available(),ids);
    }
    internal static Core[] Select(Core[] all,int logical){
        if(logical<6||logical>64||all==null||all.Length!=logical||
           all.Any(c=>c==null||c.Group!=0||c.Index<0||c.Index>=logical)||
           all.Select(c=>c.Id).Distinct().Count()!=logical||all.Select(c=>c.Index).Distinct().Count()!=logical)return new Core[0];
        int low=all.Min(c=>c.Rank);
        var selected=all.Where(c=>c.Rank==low&&(c.Flags&3)==0).OrderBy(c=>c.Index).ToArray();
        if(selected.Select(c=>c.Physical).Distinct().Count()<2||all.Count(c=>c.Rank>low)<2)return new Core[0];
        return selected;
    }
    static Core[] Detect(){
        try{
            uint length;GetSystemCpuSetInformation(null,0,out length,IntPtr.Zero,0);
            if(length<32||length>1048576)return new Core[0];
            var bytes=new byte[length];
            if(!GetSystemCpuSetInformation(bytes,length,out length,IntPtr.Zero,0)||length>bytes.Length)return new Core[0];
            var all=new List<Core>();
            for(int i=0;i<length;){
                if(i+8>length)return new Core[0];
                int n=BitConverter.ToInt32(bytes,i);
                if(n<32||n>length-i)return new Core[0];
                if(BitConverter.ToInt32(bytes,i+4)==0)all.Add(new Core{
                    Id=BitConverter.ToUInt32(bytes,i+8),Group=BitConverter.ToUInt16(bytes,i+12),
                    Index=bytes[i+14],Physical=bytes[i+15],Rank=bytes[i+18],Flags=bytes[i+19]});
                i+=n;
            }
            return Select(all.ToArray(),Environment.ProcessorCount);
        }catch{return new Core[0];}
    }
    static bool Read(IntPtr h,out uint[] sets){
        sets=null;uint count;
        var ids=new uint[64];
        if(!GetProcessDefaultCpuSets(h,ids,(uint)ids.Length,out count)||count>ids.Length)return false;
        sets=ids.Take((int)count).ToArray();return true;
    }
    internal static bool SameIdentity(IntPtr handle,int pid,string key){
        if(handle==IntPtr.Zero||pid<=0||String.IsNullOrEmpty(key))return false;
        long birth,end,kernel,user;uint code;
        // The exit time returned by GetProcessTimes is undefined for a live process.
        return GetProcessId(handle)==(uint)pid&&GetProcessTimes(handle,out birth,out end,out kernel,out user)&&
            birth>0&&birth<=DateTime.MaxValue.ToFileTimeUtc()&&key==pid+"-"+DateTime.FromFileTimeUtc(birth).Ticks&&
            GetExitCodeProcess(handle,out code)&&code==259;
    }
    static IntPtr Access(Process p,string key){
        int pid=p.Id;
        var handle=OpenProcess(0x1000|0x2000,false,pid);
        if(handle==IntPtr.Zero)return IntPtr.Zero;
        bool valid=false;
        try{valid=SameIdentity(handle,pid,key);return valid?handle:IntPtr.Zero;}
        finally{if(!valid)CloseHandle(handle);}
    }
    static bool SameSet(uint[] a,uint[] b){
        if(a==null||b==null||a.Length!=b.Length)return false;
        // The common case is a sorted copy from Apply. Avoid allocations per polling pass.
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return new HashSet<uint>(a).SetEquals(b);
        return true;
    }
    static bool EligibleWindow(Process p){
        if(Orbit.Isolated||p.HasExited||p.ProcessName!="RobloxPlayerBeta"||p.SessionId!=Players.Session)return false;
        var window=p.MainWindowHandle;
        if(window==IntPtr.Zero||LoadMeter.ForegroundPid(window)!=p.Id||!LoadMeter.IsIconic(window))return false;
        int fg=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
        return fg>0&&fg!=p.Id;
    }
    public static uint[] Apply(Process p,string key){
        if(Orbit.Isolated)return null;
        IntPtr h=IntPtr.Zero;
        uint[] pending=null;
        try{
            var available=Available();
            if(available.Length<2)return null;
            if(!EligibleWindow(p)||LoadMeter.BitCount(p.ProcessorAffinity.ToInt64())!=Environment.ProcessorCount)return null;
            h=Access(p,key);uint[] prior;
            if(h==IntPtr.Zero||!Read(h,out prior)||prior.Length!=0)return null;
            var ids=(uint[])available.Clone();
            if(!EligibleWindow(p)||!SetProcessDefaultCpuSets(h,ids,(uint)ids.Length))return null;
            pending=ids;
            if(!EligibleWindow(p)&&RemoveOwned(h,ids))pending=null;
            return pending;
        }catch{return pending;}finally{if(h!=IntPtr.Zero)CloseHandle(h);}
    }
    static bool RemoveOwned(IntPtr handle,uint[] assigned){
        uint[] current;
        if(!Read(handle,out current))return false;
        // A later explicit setting from the user or another program takes precedence.
        if(!SameSet(assigned,current))return true;
        return SetProcessDefaultCpuSets(handle,null,0)&&Read(handle,out current)&&current.Length==0;
    }
    public static bool Restore(Process p,string key,uint[] assigned){
        if(assigned==null||assigned.Length==0)return true;
        if(Orbit.Isolated)return false;
        IntPtr h=IntPtr.Zero;
        try{
            if(p.HasExited)return true;
            if(p.ProcessName!="RobloxPlayerBeta"||p.SessionId!=Players.Session)return false;
            h=Access(p,key);
            return h!=IntPtr.Zero&&RemoveOwned(h,assigned);
        }catch{return false;}finally{if(h!=IntPtr.Zero)CloseHandle(h);}
    }
    // Integration check uses the test process itself and only when its CPU set list is empty.
    internal static void SelfTest(Action<bool,string> check){
        var cores=Enumerable.Range(0,12).Select(i=>new Core{Id=(uint)(550+i),Group=0,Index=i,Physical=i,Rank=i<4?0:1}).ToArray();
        check(Select(cores.Reverse().ToArray(),12).Select(c=>c.Index).SequenceEqual(new[]{0,1,2,3}),"Detect efficient cores without assuming their positions");
        cores[1].Flags=1;cores[2].Flags=2;
        check(Select(cores,12).Select(c=>c.Index).SequenceEqual(new[]{0,3}),"Exclude parked and reserved CPU sets");
        cores[3].Group=1;check(Select(cores,12).Length==0,"Skip multiple processor groups");
        cores[3].Group=0;foreach(var c in cores)c.Rank=1;
        check(Select(cores,12).Length==0,"Homogeneous CPU stays on the Windows scheduler");
        check(SameSet(new uint[]{4,1},new uint[]{1,4})&&!SameSet(new uint[]{2,1},new uint[]{1,4}),"Only revert the caller's own set");
        check(!StillAvailable(null)&&!StillAvailable(new uint[0]),"Missing CPU set assignments are inactive");
        using(var self=Process.GetCurrentProcess()){
            string key=LoadMeter.Key(self);
            var h=Access(self,key);
            try{
                check(h!=IntPtr.Zero&&SameIdentity(h,self.Id,key)&&!SameIdentity(h,self.Id,key+"9")&&
                    !SameIdentity(h,self.Id+1,(self.Id+1)+key.Substring(key.IndexOf('-'))),
                    "CPU set access checks the PID and creation time on the opened handle");
                uint[] initial,current;
                var ids=(uint[])Available().Clone();
                if(h==IntPtr.Zero||ids.Length==0||!Read(h,out initial)||initial.Length!=0)return;
                bool accepted=false,observed=false,restored=false;
                try{
                    accepted=SetProcessDefaultCpuSets(h,ids,(uint)ids.Length);
                    if(accepted)observed=Read(h,out current)&&SameSet(current,ids);
                }finally{
                    if(accepted)restored=RemoveOwned(h,ids);
                    if(accepted&&!restored)restored=RemoveOwned(h,ids);
                }
                check(!accepted||observed&&restored&&Read(h,out current)&&current.Length==0,
                    accepted?"Windows CPU Sets round trip on test process ("+ids.Length+" logical CPUs)":"CPU sets unavailable, no change to test process");
            }finally{if(h!=IntPtr.Zero)CloseHandle(h);}
        }
    }
}
