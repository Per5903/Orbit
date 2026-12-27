using System;
using System.Collections.Generic;

// One read-only sample in the order of Players.Batch.Windows. It never keeps
// a Process, a native handle or an authorization to change a process.
internal sealed class WindowCounters {
    internal struct Reading {
        internal int Id;
        internal long StartedUtc,CpuTicks;
        internal ResourceRead.Bytes Memory;
        internal string Key;
    }
    internal delegate bool Reader(int pid,out Reading value);
    static readonly Reader nativeReader=ResourceRead.ReadWindow;
    readonly Reading[] rows;
    readonly Reader read;
    int captured;
    bool valid;
    internal readonly long Stamp;
    internal int Count {get{return rows.Length;}}
    internal bool Complete {get{return valid&&captured==rows.Length;}}
    internal WindowCounters(long stamp,int count,bool complete,Reader reader=null){
        Stamp=stamp;rows=new Reading[count];valid=complete;
        read=reader??nativeReader;
    }
    internal bool Capture(int slot,int pid,string expected,out Reading value){
        value=new Reading();
        // Players.Capture sorts by PID. No duplicate PID or repeated slot,
        // and no attachment to a replacement that appeared during the poll.
        if(!valid||slot!=captured||slot>=Count||pid<=0||
            slot>0&&pid<=rows[slot-1].Id){valid=false;return false;}
        Reading next;
        if(!read(pid,out next)||next.StartedUtc<=0||next.StartedUtc>DateTime.MaxValue.Ticks||
            expected!=pid+"-"+next.StartedUtc||next.CpuTicks<0||next.Memory.Resident<0){
            valid=false;return false;
        }
        next.Key=expected;next.Id=pid;
        rows[slot]=value=next;captured++;return true;
    }
    internal bool TryGet(int slot,int pid,long stamp,out Reading value){
        value=new Reading();
        if(!Complete||stamp!=Stamp||slot<0||slot>=Count||rows[slot].Id!=pid)return false;
        value=rows[slot];return true;
    }
    internal bool Matches(long stamp,IDictionary<string,int> windows){
        if(!Complete||stamp!=Stamp||windows==null||windows.Count!=Count)return false;
        foreach(var row in rows){
            int pid;
            if(!windows.TryGetValue(row.Key,out pid)||pid!=row.Id)return false;
        }
        return true;
    }
    // Both consumers use the same raw numbers, but independent CPU baselines.
    // Never seed new test rates with the live monitor's pre-test history.
    internal void UpdateRates(LoadMeter.ProcessRates rates,out double cpu,out long ws,out bool ready){
        if(!Complete)throw new InvalidOperationException("Incomplete window counters");
        rates.Begin(Stamp);
        cpu=0;ws=0;ready=true;
        foreach(var row in rows){
            double rate=rates.Read(row.Key,row.CpuTicks);
            if(rate<0)ready=false;else cpu+=rate;
            ws+=row.Memory.Resident;
        }
    }
}
