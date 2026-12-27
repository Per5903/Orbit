using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// Only the measured CPU time of enrolled, minimized processes is used here.
// This is an upper estimate of demand, not a reading of utilization on each E-core.
internal sealed class ECorePressure {
    string signature="";
    int high,low;
    long last=-1,releaseAt;
    internal bool Paused {get;private set;}
    internal double? Demand {get;private set;}
    internal void Reset(){last=-1;signature="";high=low=0;Paused=false;Demand=null;releaseAt=0;}
    internal bool Read(long stamp,string members,int width,int total,double used,bool usable){
        if(String.IsNullOrEmpty(members)){Reset();return false;}
        if(!usable&&(!Paused||stamp<last)){
            Paused=true;high=low=0;Demand=null;last=stamp;releaseAt=stamp+60L*Stopwatch.Frequency;
            signature=members;return true;
        }
        if(!usable){low=0;Demand=null;return true;}
        if(members!=signature||stamp<last||stamp-last>6L*Stopwatch.Frequency){
            if(stamp<last&&Paused)releaseAt=stamp+60L*Stopwatch.Frequency;
            high=low=0;Demand=null;signature=members;last=stamp;return Paused;
        }
        if(stamp==last)return Paused;
        last=stamp;
        if(width<2||width>=total||!(used>=0&&used<=101)){high=low=0;Demand=null;return Paused;}
        Demand=used*total/width;
        if(!Paused){
            high=Demand>=85?high+1:0;
            if(high>=3){Paused=true;releaseAt=stamp+60L*Stopwatch.Frequency;high=low=0;}
        }else{
            low=Demand<60?Math.Min(10,low+1):0;
            if(low>=10&&stamp>=releaseAt){Reset();}
        }
        return Paused;
    }
    internal static void SelfTest(Action<bool,string> check){
        var s=new ECorePressure();
        long t=Stopwatch.Frequency;
        Func<int,double,bool> observe=(sec,load)=>s.Read(sec*t,"A,B",4,12,load,true);
        check(!observe(0,30)&&!observe(2,30)&&!observe(2,30)&&!observe(4,31),"Do not double count UI refreshes towards E-core saturation");
        check(!observe(6,-1)&&!observe(8,30)&&!observe(10,29)&&observe(12,30)&&s.Demand==90,"E-core relief needs three consecutive valid high samples");
        for(int i=14;i<72;i+=2)observe(i,12);
        check(s.Paused&&!observe(72,10),"Restore scheduler preference only after cooling down for a minute");
        observe(74,38);observe(76,38);observe(78,38);
        check(!s.Read(80*t,"C",4,12,38,true)&&!s.Read(82*t,"C",4,12,38,true),"Changing the measured group resets the streak");
        check(s.Read(84*t,"C",4,12,3,false)&&!s.Read(86*t,"",4,12,3,true),"Unavailable CPU sets are released and an empty group resets state");
        for(int i=0;i<4;i++)observe(i*2,36);
        check(s.Paused&&s.Demand>100,"Background demand can exceed soft capacity without silently dropping the sample");
        for(int i=8;i<75;i+=2)observe(i,23);
        check(s.Paused,"Do not reassign the same saturated group on a timer alone");
        s.Reset();
        check(!observe(0,40)&&!observe(2,40)&&!observe(4,40)&&!observe(20,40)&&!observe(22,40),"Long gaps break overload streaks");
    }
}
partial class Orbit {
    readonly ECorePressure efficientGuard=new ECorePressure();
    bool AllowEfficient(Dictionary<string,PlayPolicy.Decision> decisions,bool enabled){
        if(!enabled||decisions==null){efficientGuard.Reset();return false;}
        var group=decisions.Where(x=>x.Value.Economize&&x.Value.LowerMemory&&x.Value.SharedCpu==0&&MayManage(x.Key))
            .Select(x=>x.Key).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(group.Length==0){efficientGuard.Reset();return false;}
        bool paused=efficientGuard.Paused;
        var active=paused?group:group.Where(meter.UsesEfficientSet).ToArray();
        if(active.Length==0)return EfficiencySets.Count>=2;
        double used=0;
        bool available=EfficiencySets.Count>=2;
        foreach(var key in active){
            if(meter.UsesEfficientSet(key)&&!meter.EfficientSetAvailable(key))available=false;
            double v=meter.CpuFor(key);
            if(v<0)used=-1;else if(used>=0)used+=v;
        }
        if(!meter.PlayerCpuReady||!meter.SystemFresh)used=-1;
        string signature=String.Join(",",active)+"/"+EfficiencySets.Count;
        bool pausedNow=efficientGuard.Read(meter.SampleStamp,signature,EfficiencySets.Count,Environment.ProcessorCount,used,available);
        if(paused!=pausedNow)Log(pausedNow?(available?"Фону тесно на эко-ядрах. Windows снова выбирает ядра.":"Состав ядер изменился. Возвращено планирование Windows."):"Нагрузка снизилась. Возвращаем предпочтение эко-ядер.");
        return !pausedNow;
    }
}
