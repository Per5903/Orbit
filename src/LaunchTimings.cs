using System;

partial class Orbit {
    // All times are monotonic observations. Menu discovery is optional and can
    // occur well after a connection, especially after manual navigation.
    sealed class LaunchTimes {
        public readonly double Opened,Requested,Window;
        public double Connected=-1,Menu=-1;
        public LaunchTimes(double opened,double request,double window){
            if(request<0||window<request)throw new ArgumentException();
            Opened=opened>=0&&opened<=request?opened:-1;
            Requested=request;Window=window;
        }
        public void Observe(double now,bool menu){
            if(now<Window)return;
            if(menu){if(Menu<0)Menu=now;}
            else if(Connected<0)Connected=now;
        }
        public string Describe(){
            return (Opened<0?"":"Подготовка "+Seconds(Requested-Opened)+"    ·    ")+
                "После Play     окно "+Seconds(Window-Requested)+
                (Connected<0?"":"    ·    связь "+Seconds(Connected-Requested))+
                (Menu<0?"":"    ·    проверка меню "+Seconds(Menu-Requested));
        }
        static string Seconds(double seconds){return seconds.ToString("0.0")+" с";}
    }
    void MarkMenuObserved(string key){
        SiteGame site;
        if(goodSnapshot&&gameLinks.TryGetValue(key,out site)&&site.NativeIdentity==key&&seen.ContainsKey(key)&&
            site.Place==GpoPlace&&site.Timing!=null&&site.Timing.Menu<0){
            site.Timing.Observe(elapsed.Elapsed.TotalSeconds,true);
            Log(site.Timing.Describe());
        }
    }
    string LatestLaunchTimes(){
        if(!goodSnapshot||gameLinks.Count==0)return "";
        LaunchTimes latest=null;
        foreach(var pair in gameLinks){
            var site=pair.Value;
            if(site.Timing!=null&&site.Place==FivePlace&&site.NativeIdentity==pair.Key&&seen.ContainsKey(pair.Key)&&
                (latest==null||site.Timing.Requested>latest.Requested))latest=site.Timing;
        }
        return latest==null?"":"\n"+latest.Describe();
    }
    void TimingModelTests(){
        var timing=new LaunchTimes(1,4,10);
        timing.Observe(9,false);
        Check(timing.Connected<0&&!timing.Describe().Contains("меню"),"A window is neither a connection nor a menu");
        timing.Observe(13,false);timing.Observe(14,false);
        Check(timing.Connected-timing.Requested==9&&timing.Window-timing.Requested==6&&timing.Requested-timing.Opened==3,
            "Launch timings separate site preparation and first observations from the Play request");
        timing.Observe(26,true);timing.Observe(34,true);
        Check(timing.Menu==26&&timing.Describe().Contains("проверка меню"),"Menu time is the first confirmed check only");
        Check(FailsInput(()=>new LaunchTimes(0,5,4))&&new LaunchTimes(5,2,4).Opened<0,
            "Reject reversed window times and omit an unmeasured preparation phase");
    }
}
