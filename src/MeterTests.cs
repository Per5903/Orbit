using System;
using System.Diagnostics;

partial class Orbit {
    // Deterministic counter snapshots. No Player, UI, account storage or real sleeps.
    static void MeterTests(Action<bool,string> check){
        long second=Stopwatch.Frequency,period=LoadMeter.PollTicks;
        long start=Stopwatch.GetTimestamp();
        var catalog=new Catalog{ReserveGB=5,CpuLimit=85};
        var meter=new LoadMeter();
        check(meter.Hold(catalog,0,0,false)!="","Wait for first CPU sample");
        meter.RecordSystem(start-2*second,period,9000,32000,100,1000);
        check(!meter.FreshAt(start)&&meter.Cpu<0,"First observation only seeds CPU counters");
        bool skipped=!meter.RecordSystem(start-second,period,9000,32000,140,1100);
        meter.RecordSystem(start,period,9000,32000,240,1200);
        check(skipped&&meter.Cpu==30&&meter.SampleStamp==start&&meter.FreshAt(start),
            "Frequent refreshes preserve the full CPU interval");
        check(!meter.FreshAt(start+7*second),"Expire stale CPU readings");
        meter.RecordSystem(start+second/4,period,0,32000,250,1240);
        check(meter.FreeMB==0&&meter.SampleStamp==start&&meter.Hold(catalog,0,0,false)=="Мало свободной памяти",
            "Zero available memory stops the launch even during a UI refresh");
        meter.RecordSystem(start+second/2,period,-1,0,270,1300);
        check(!meter.FreshAt(start+second/2)&&meter.Hold(catalog,0,0,true)!="",
            "Missing physical memory never reuses a previous value");
        meter.RecordSystem(start+2*second,period,9000,32000,-1,-1);
        check(meter.Cpu<0&&!meter.FreshAt(start+2*second),"CPU API error clears prior reading");
        meter.RecordSystem(start+4*second,period,9000,32000,600,1800);
        check(meter.Cpu<0,"Reprime CPU after an error");
        meter.RecordSystem(start+6*second,period,9000,32000,750,2000);
        check(meter.Cpu==25&&meter.FreshAt(start+6*second),"CPU recovers after two valid observations");
        meter.RecordSystem(start+14*second,period,9000,32000,950,2400);
        check(meter.Cpu<0,"Discard an interval crossing sleep or a stalled timer");
        meter.RecordSystem(start+16*second,period,9000,32000,940,2600);
        check(meter.Cpu<0,"Discard backwards system counters");
        meter.RecordSystem(start+18*second,period,9000,32000,1400,2700);
        check(meter.Cpu<0,"Discard an idle delta larger than total CPU time");

        var quick=new LoadMeter();
        quick.RecordSystem(start,second/10,9000,32000,240,1200);
        quick.RecordSystem(start+second*18/100,second/10,9000,32000,360,1400);
        check(quick.Cpu==40,"Quick launcher accepts its 180 ms interval");

        var rates=new LoadMeter.ProcessRates();
        long half=TimeSpan.TicksPerSecond*Environment.ProcessorCount/2;
        rates.Begin(start);
        check(rates.Read("1-A",half)<0,"A new process has no rate yet");
        rates.Begin(start+2*second);
        double ready=rates.Read("1-A",2*half);
        check(ready==25&&rates.Cached("1-A")==25&&rates.Cached("1-B")<0,
            "Process CPU is normalized across logical processors and cached per identity");
        rates.Begin(start+4*second);
        check(rates.Read("1-B",3*half)<0&&rates.Read("1-A",0)<0,
            "PID reuse and backwards process times cannot become zero samples");
        rates.Begin(start+12*second);
        check(rates.Read("1-B",4*half)<0,"Expire stale process CPU counters");

        var gate=new Pressure();
        gate.Push(15,0,85,5);gate.Push(15,0,85,5);
        check(gate.Push(15,0,85,5)&&gate.Active,"Zero memory triggers sustained resource pressure");
        gate.Push(15,9000,85,5);gate.Push(15,9000,85,5);
        gate.Push(-1,-1,85,5);
        gate.Push(15,9000,85,5);gate.Push(15,9000,85,5);
        check(gate.Active&&gate.Push(15,9000,85,5)&&!gate.Active,
            "Failed readings interrupt the recovery streak");
        var recent=new LoadMeter{Cpu=0,FreeMB=9000};
        recent.Observe("X",0);recent.Observe("X",second);
        recent.Observe("X",2*second);recent.Cpu=100;
        recent.Observe("X",5*second);
        check(recent.Recent().Contains("75%"),"Rolling system CPU average uses elapsed time");
        recent.Observe("X",6*second,false);
        check(recent.Recent().Contains("Собираем"),"Incomplete process readings reset live averages");
    }
}
