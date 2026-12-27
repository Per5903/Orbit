using System;

partial class Orbit {
    void CapacityTests(){
        const long mib=1048576;
        var small=new ResourceRead.Bytes{Resident=900*mib,KnownPrivate=true,Private=512*mib,Commit=1024*mib};
        var large=new ResourceRead.Bytes{Resident=2400*mib,KnownPrivate=true,Private=1536*mib,Commit=2048*mib};
        Func<int,int,CapacityPoint> sample=delegate(int t,int count){
            // Ten CPU points are outside Player. Keep every observed window
            // in the system total before projecting any additional windows.
            var frame=new CapacityPoint{At=t,SystemCpu=20+5*(count-1),Free=11*1024,CommitRoom=14*1024};
            for(int i=0;i<count;i++)frame.Include(i==0?10:5,i==0?large:small);
            return frame;
        };
        var h=new CapacityHistory();
        Check(h.Text(0,85,4)=="","No synthetic capacity results without observations");
        for(int t=0;t<=20;t+=4)h.Push("one",sample(t,1));
        Check(!h.Ready(20),"One confirmed window is not a group measurement");
        for(int t=0;t<20;t+=4)h.Push("two",sample(t,2));
        h.Push("two",sample(16,2));
        Check(!h.Ready(20),"Repeated timestamps do not fill the measurement period");
        h.Push("two",sample(20,2));
        Check(h.Ready(20),"Six distinct measurements over 20 seconds qualify");
        var six=h.Estimate(6);
        Check(six.CpuLow==45&&six.CpuHigh==65&&six.RamLow==4*1024&&six.RamHigh==8*1024&&
            six.FreeAfter==5*1024&&six.CommitAfter==6*1024,
            "The existing PC cost stays fixed, additional private RAM excludes shared pages and commit");
        var ten=h.Estimate(10);
        var text=h.Text(20,85,4);
        Check(ten.CpuLow==65&&ten.CpuHigh==105&&ten.RamLow==6*1024&&ten.RamHigh==14*1024&&
            ten.FreeAfter<0&&ten.CommitAfter<0&&text.Contains("6 окон")&&text.Contains("10 окон")&&
            text.Contains("100%")&&!text.Contains("105%")&&text.Contains("мало ОЗУ")&&text.Contains("лимит выделений"),
            "The upper scenario warns about saturation and both memory limits");
        Check(!h.Ready(27)&&!h.Ready(19),"A stale timestamp or backwards clock hides the estimate");
        h.Push("changed",sample(22,2));
        Check(!h.Ready(22),"Client, game or policy changes invalidate the history");
        for(int t=26;t<=46;t+=4)h.Push("changed",sample(t,2));
        h.Push("changed",sample(53,2));
        Check(!h.Ready(53),"A missed interval starts a fresh measurement");
        var noPrivate=small;noPrivate.KnownPrivate=false;
        var invalid=new CapacityPoint();
        Check(!invalid.Include(1,noPrivate)&&!invalid.Include(Double.NaN,small)&&!invalid.Include(-1,large)&&
            invalid.Count==0,"Unknown private memory and invalid per-window CPU cannot drive estimates");
        h.Clear();
        for(int t=0;t<=20;t+=4)h.Push("five",sample(t,5));
        Check(h.Ready(20)&&h.Estimate(6).RamHigh==5*1024&&h.Estimate(10).CpuHigh==90,
            "Five confirmed windows project one or five additional clients");
        h.Push("five",null);
        Check(h.Text(20,85,4)=="","An incomplete sample clears the entire forecast");
        for(int t=0;t<=20;t+=4)h.Push("six",sample(t,6));
        string projected=h.Text(20,85,4);
        Check(h.Ready(20)&&projected.Contains("10 окон")&&!projected.Contains("6 окон")&&
            h.Estimate(10).CpuLow==65&&h.Estimate(10).CpuHigh==85,
            "At six measured clients only the ten-window scenario is a projection");
        var inconsistent=sample(24,6);inconsistent.SystemCpu=25;
        h.Push("six",inconsistent);
        Check(h.Text(24,85,4)=="","Reject inconsistent system and Player CPU readings");
        for(int t=0;t<=20;t+=4)h.Push("baseline",sample(t,2));
        h.Push("baseline",sample(24,3));
        Check(!h.Ready(24),"A changed client count cannot inherit another group's data");

        var filter=new LoadMeter.ExtraNames();
        const string names="FixtureA.exe, fixtureb.EXE, FixtureB, RobloxPlayerBeta";
        Check(filter.Update(names)&&filter.Count==2&&filter.Single==null&&filter.Contains("fixturea")&&
            filter.Contains("FixtureB")&&!filter.Contains("RobloxPlayerBeta"),
            "The cached extra filter applies the same normalization, exclusions and duplicate rules");
        Check(!filter.Update(new String(names.ToCharArray()))&&filter.Count==2,
            "An unchanged extra filter reuses its parsed membership across samples");
        Check(filter.Update("FixtureC.exe")&&filter.Count==1&&filter.Single=="FixtureC"&&
            !filter.Contains("FixtureA")&&!filter.Contains("FixtureB")&&filter.Contains("fixturec"),
            "Replacing the filter invalidates membership and enables the single-name lookup");
        Check(filter.Update("")&&!filter.Update("")&&filter.Count==0&&filter.Single==null&&
            !filter.Contains("FixtureC")&&filter.Update(names)&&filter.Single==null&&filter.Count==2,
            "Clearing and re-enabling extras cannot reuse a stale process name");

        Check(CsvDestination("fixture.CSV")&&CsvDestination(@"C:\reports\fixture.csv")&&
            !CsvDestination("fixture.csv.txt")&&!CsvDestination("fixture.txt:copy.csv")&&
            !CsvDestination(".csv")&&!CsvDestination("")&&!CsvDestination(null),
            "Only CSV destinations with a base name are accepted by comparison and history exports");
        const string key="11-123",owner="fixture";
        Check(TrialGameReady(key,key,owner,owner,"1818",null,true,false,20,1)&&
            TrialGameReady(key,key,owner,owner,GpoPlace,GpoPlace,true,true,15,5)&&
            !TrialGameReady(key,key,owner,owner,GpoPlace,GpoPlace,true,false,20,1),
            "A confirmed game can be compared, while the GPO menu alone is not a world");
        Check(!TrialGameReady(key,key,owner,owner,"1818",null,false,true,20,1)&&
            !TrialGameReady(key,"11-321",owner,owner,"1818",null,true,true,20,1)&&
            !TrialGameReady(key,key,"another",owner,"1818",null,true,true,20,1)&&
            !TrialGameReady(key,key,owner,owner,"1818","9999",true,true,20,1)&&
            !TrialGameReady(key,key,owner,owner,"1818",null,true,true,14,1)&&
            !TrialGameReady(key,key,owner,owner,"1818",null,true,true,20,6),
            "A missing, reused, relabelled, mixed, warming or stale connection cannot start a background trial");
    }
}
