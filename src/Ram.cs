using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

class Ram {
    const uint QueryLimited=0x1000,SetQuota=0x100,SetInformation=0x200,LowPriority=2;
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GetProcessInformation(IntPtr h,int cls,out uint value,uint size);
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h,int cls,ref uint value,uint size);
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
    internal static bool ReleaseManager(){
        try{using(var self=Process.GetCurrentProcess())return EmptyWorkingSet(self.Handle);}
        catch{return false;}
    }
    static bool Valid(Process p){
        return !Orbit.Isolated&&p!=null&&!p.HasExited&&p.ProcessName=="RobloxPlayerBeta"&&p.SessionId==Players.Session;
    }
    static IntPtr Access(Process p,uint operation){
        if(!Valid(p))return IntPtr.Zero;
        string key=LoadMeter.Key(p);
        int pid=p.Id;
        var h=OpenProcess(QueryLimited|operation,false,pid);
        if(h==IntPtr.Zero)return IntPtr.Zero;
        bool valid=false;
        try{valid=EfficiencySets.SameIdentity(h,pid,key);return valid?h:IntPtr.Zero;}
        finally{if(!valid)CloseHandle(h);}
    }
    static bool Background(Process p){
        if(Orbit.Isolated||p.HasExited)return false;
        var window=p.MainWindowHandle;
        if(window==IntPtr.Zero||LoadMeter.ForegroundPid(window)!=p.Id||!LoadMeter.IsIconic(window))return false;
        int fg=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
        return fg>0&&fg!=p.Id;
    }
    public static bool Release(Process p){
        if(Orbit.Isolated)return false;
        try{
            if(!Background(p))return false;
            IntPtr h=Access(p,SetQuota);
            if(h==IntPtr.Zero)return false;
            try{return Background(p)&&EmptyWorkingSet(h);}
            finally{CloseHandle(h);}
        }catch{return false;}
    }
    public static uint Lower(Process p){
        if(Orbit.Isolated)return 0;
        uint pending=0;
        try{
            if(!Background(p))return 0;
            IntPtr h=Access(p,SetInformation);
            if(h==IntPtr.Zero)return 0;
            try{
                uint before,low=LowPriority;
                if(!GetProcessInformation(h,0,out before,4)||before<=low||!Background(p))return 0;
                if(!SetProcessInformation(h,0,ref low,4))return 0;
                // If focus changed during the write, roll back on this handle. Keep the
                // original priority for LoadMeter to retry if the immediate restore fails.
                pending=before;
                if(!Background(p)&&RestoreOwned(h,before))pending=0;
            }finally{CloseHandle(h);}
        }catch{return pending;}
        return pending;
    }
    static bool RestoreOwned(IntPtr h,uint before){
        uint current;
        return GetProcessInformation(h,0,out current,4)&&
            (current!=LowPriority||SetProcessInformation(h,0,ref before,4));
    }
    public static bool Restore(Process p,uint before){
        if(before==0)return true;
        if(Orbit.Isolated)return false;
        try{
            if(p.HasExited)return true;
            IntPtr h=Access(p,SetInformation);
            if(h==IntPtr.Zero)return false;
            try{return RestoreOwned(h,before);}
            finally{CloseHandle(h);}
        }catch{return false;}
    }
}
