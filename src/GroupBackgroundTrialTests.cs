using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

partial class Orbit {
    void GroupBackgroundTrialTests(){
        Check(!GroupTrialCount(2)&&GroupTrialCount(3)&&GroupTrialCount(5)&&GroupTrialCount(6)&&!GroupTrialCount(7),
            "Only groups of three to six use the passive two-stage comparison");
        var scene=new GroupTrialScene{Keys=new[]{"11-101","12-102","13-103","14-104","15-105"},
            Marked=true,Fingerprint="synthetic-owner-only"};
        var seenNow=new Dictionary<string,int>{{"11-101",11},{"12-102",12},{"13-103",13},{"14-104",14},{"15-105",15}};
        Check(scene.MatchesBatch(seenNow)&&!scene.MatchesBatch(null),"Five known windows fit the complete selection");
        seenNow.Add("16-106",16);
        Check(!scene.MatchesBatch(seenNow),"A single extra process invalidates the five-player comparison");
        var six=new GroupTrialScene{Keys=scene.Keys.Concat(new[]{"16-106"}).ToArray(),Fingerprint=scene.Fingerprint,Marked=true};
        Check(six.MatchesBatch(seenNow)&&!scene.Matches(six),"Six selected windows are valid as a separate group only");
        seenNow.Remove("16-106");seenNow.Remove("15-105");seenNow.Add("15-203",15);
        Check(!scene.MatchesBatch(seenNow),"A reused PID is not an enrolled window");
        Check(!scene.Matches(new GroupTrialScene{Keys=scene.Keys,Fingerprint="new-server",Marked=true})&&
            !scene.Matches(new GroupTrialScene{Keys=scene.Keys.Reverse().ToArray(),Fingerprint=scene.Fingerprint,Marked=true})&&
            !scene.Matches(new GroupTrialScene{Keys=scene.Keys,Fingerprint=scene.Fingerprint}),
            "Changes of scene, leader or GPO acknowledgement invalidate the baseline");
        Func<bool,GroupTrialPoint> frame=soft=>new GroupTrialPoint{Cpu=soft?44:62,Followers=soft?28:46,
            SystemCpu=75,Resident=7100,Private=soft?5200:5300,Commit=8050,Free=14200,OrbitPrivate=95,
            Minimized=4,WithQos=soft?4:0,WithLowMemory=soft?4:0};
        var invalid=frame(false);invalid.Private=invalid.Resident+1;
        Check(!invalid.Valid(5)&&!frame(true).Valid(3),"Impossible private memory and minimized counts are rejected");
        long second=Stopwatch.Frequency;
        var run=new GroupTrial(scene,0,second);
        bool valid=true;
        for(int t=2;t<=42;t+=2)valid&=run.Step(t,(t+1)*second,"plain",t>=12,frame(false))=="";
        Check(valid&&run.Waiting&&!run.Finished&&run.A.Count==15&&run.B.Count==0&&run.A.Sum(v=>v.Weight)==30&&
            run.Report()==""&&run.Csv()=="","Warmup and the first boundary are excluded and A alone cannot claim a result");
        Check(!run.BeginSecond(six,44,45*second)&&!run.BeginSecond(scene,344,345*second)&&
            run.Step(44,45*second,null,false,null)==""&&run.BeginSecond(scene,46,47*second)&&!run.BeginSecond(scene,46,47*second),
            "B requires an explicit restart in time for the identical cohort");
        for(int t=48;t<=88;t+=2)valid&=run.Step(t,(t+1)*second,"soft",t>=58,frame(true))=="";
        Check(valid&&run.Finished&&run.B.Count==15&&run.B.Sum(v=>v.Weight)==30&&
            run.Report().Contains((44.0).ToString("0.00")+"%")&&run.Report().Contains("Частная ОЗУ")&&
            run.Report().Contains("GPO")&&run.Report().Contains("commit"),"Matched stages separate group CPU and private RAM from commit");
        run.B[0].Private=null;
        Check(run.Report().Contains("Сумма WS")&&!run.Report().Contains("Частная ОЗУ Player"),
            "The pair falls back to aggregate working set when a private reading is missing");
        var csv=run.Csv();
        var rows=csv.Trim().Split('\n');
        Check(rows.Length==31&&rows.All(r=>r.Split(';').Length==15)&&rows[1].StartsWith("A;")&&rows[16].StartsWith("B;")&&
            !csv.Contains(scene.Fingerprint)&&!scene.Keys.Any(k=>csv.Contains(k))&&!csv.Contains("soft"),
            "Numeric group CSV contains no profile labels, PID identities, scene identifiers or policy strings");
        Func<GroupTrial> baseline=()=>{
            var r=new GroupTrial(scene,0,second);
            for(int t=2;t<=12;t+=2)r.Step(t,(t+1)*second,"stable",true,frame(false));
            return r;
        };
        var duplicate=baseline();
        Check(duplicate.Step(12,13*second,null,false,null)==""&&duplicate.A.Count==0,
            "Duplicate redraws do not weigh down CPU averages");
        Check(baseline().Step(14,15*second,"new-policy",true,frame(false))!=""&&
            baseline().Step(14,15*second,"stable",false,frame(false))!=""&&
            baseline().Step(14,15*second,"stable",true,null)!=""&&
            baseline().Step(18,19*second,"stable",true,frame(false))!="",
            "An unexpected policy or focus change, missing counter or long interval stops a stage");
    }
}
