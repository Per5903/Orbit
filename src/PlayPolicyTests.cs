using System;
using System.Linq;

partial class Orbit {
    // Synthetic identities and time only. No desktop, process or file access.
    static void PlayPolicyTests(Action<bool,string> check){
        const string a="100-1001",b="200-1002",c="300-1003";
        var policy=new PlayPolicy();
        var visible=new[]{new PlayPolicy.Window(a,false),new PlayPolicy.Window(b,false),new PlayPolicy.Window(c,false)};
        var mixed=new[]{visible[0],visible[1],new PlayPolicy.Window(c,true)};
        var d=policy.Evaluate(mixed,a,null,true,0,12,0);
        check(d[a].Protected&&d.Values.All(x=>!x.Economize&&!x.LowerMemory&&x.SharedCpu==0),
            "Play mode starts without restrictions");
        d=policy.Evaluate(mixed,a,null,true,0,12,3.99);
        check(!d[b].Economize&&!d[c].Economize,"No early changes on repeated polls");
        d=policy.Evaluate(mixed,a,null,true,0,12,4);
        check(!d[b].Economize&&d[c].Economize&&d[c].LowerMemory&&d[c].SharedCpu==0,
            "Minimized game uses soft background mode without default affinity");
        d=policy.Evaluate(mixed,a,null,true,0,12,8);
        check(d[b].Economize&&!d[b].LowerMemory&&d[b].SharedCpu==0,
            "A visible game on another display retains its memory priority");
        d=policy.Evaluate(mixed,b,a,true,4,12,8.05);
        check(d[a].Protected&&d[b].Protected&&!d[b].Economize&&d[b].SharedCpu==0&&d[c].SharedCpu==4,
            "Foreground and separately pinned games immediately escape the shared pool");
        d=policy.Evaluate(mixed,null,a,true,4,12,9);
        check(d[a].Protected&&d[b].Protected&&d[c].Economize,
            "Switching to another app keeps the previous foreground and pinned games safe");
        d=policy.Evaluate(visible,b,a,true,4,12,9.1);
        check(!d[c].Economize&&!d[c].LowerMemory&&d[c].SharedCpu==0,
            "Unminimizing a background window immediately restores its settings");
        d=policy.Evaluate(visible,b,a,true,4,12,17);
        check(!d[c].Economize,"Restored window gets a new grace period");
        d=policy.Evaluate(visible,b,a,true,4,12,17.2);
        check(d[c].Economize&&!d[c].LowerMemory&&d[c].SharedCpu==4,
            "Stable visible background may use an explicitly configured CPU pool");
        d=policy.Evaluate(mixed,b,a,true,4,12,17.3);
        check(d[c].Economize&&d[c].LowerMemory,"Already economical background can become minimized");
        d=policy.Evaluate(mixed,b,c,true,4,12,17.4);
        check(d[c].Protected&&!d[c].LowerMemory&&!d[c].Economize&&d[c].SharedCpu==0,
            "Pinning a minimized game removes every game-mode restriction");
        d=policy.Evaluate(mixed,c,null,true,4,12,17.5);
        check(d[c].Protected&&!d[c].Economize,"Foreground takes precedence over a stale minimized flag");

        policy.Reset();
        bool stable=true;
        for(int i=0;i<80;i++){
            d=policy.Evaluate(mixed,i%2==0?a:b,null,true,3,12,i*.25);
            stable&=!d[a].Economize&&!d[b].Economize&&(i<16||d[c].SharedCpu==3);
        }
        check(stable,"Rapid focus switches never throttle the two active games or disturb the third");
        d=policy.Evaluate(mixed,a,null,false,3,12,20);
        check(d.Values.All(x=>!x.Economize&&!x.LowerMemory&&x.SharedCpu==0),
            "Disabling play mode requests a full rollback");
        d=policy.Evaluate(mixed,null,null,true,3,12,21);
        check(!d[c].Economize&&d[a].Protected&&d[b].Protected,
            "No visible game is guessed as the lead when focus is outside Roblox");
        d=policy.Evaluate(mixed,null,null,true,3,12,30);
        check(d[c].Economize&&!d[a].Economize&&!d[b].Economize,
            "Only minimized games are economical without a known visible lead");
        d=policy.Evaluate(mixed,a,null,true,3,12,31);
        d=policy.Evaluate(mixed,"900-8888",null,true,3,12,41);
        check(d[a].Protected&&d[b].Protected,"Unknown foreground identity preserves visible games");

        const string reused="300-2222";
        var replacement=new[]{visible[0],new PlayPolicy.Window(reused,true)};
        d=policy.Evaluate(replacement,a,c,true,3,12,42);
        check(!d.ContainsKey(c)&&!d[reused].Protected&&!d[reused].Economize,
            "A recycled PID inherits neither a pin nor background restrictions");
        d=policy.Evaluate(replacement,a,c,true,3,12,46);
        check(d[reused].SharedCpu==3,"A new identity must complete its own grace period");
        var ambiguous=new[]{visible[0],new PlayPolicy.Window("400",true),mixed[2],replacement[1]};
        policy.Evaluate(ambiguous,a,null,true,4,12,47);
        d=policy.Evaluate(ambiguous,a,null,true,4,12,57);
        check(d.Values.All(x=>!x.Economize),"Bare PIDs and conflicting identities fail open");
        policy.Evaluate(mixed,a,null,true,3,12,58);
        d=policy.Evaluate(mixed,a,null,true,3,12,57);
        check(!d[c].Economize,"Clock rollback starts a new observation period");
        d=policy.Evaluate(mixed,a,null,true,3,12,100);
        check(!d[c].Economize,"Long observation gaps cannot authorize delayed changes");
        d=policy.Evaluate(mixed,a,null,true,3,12,Double.NaN);
        check(d.Values.All(x=>!x.Economize),"Invalid time requests unrestricted state");
        check(policy.Evaluate(null,null,null,true,4,12,0).Count==0,"Absent snapshot clears policy state");

        policy.Reset();
        policy.Evaluate(mixed,a,null,true,0,12,100,null,true);
        d=policy.Evaluate(mixed,a,null,true,0,12,103.9,null,true);
        check(!d[c].Economize&&d[b].Protected,"Default economy protects all visible games and gives minimized games time to settle");
        d=policy.Evaluate(mixed,a,null,true,0,12,110,null,true);
        check(d[c].LowerMemory&&d[c].Economize&&!d[a].Economize&&!d[b].Economize,"Default economy is limited to minimized windows");
        d=policy.Evaluate(mixed,a,null,false,0,12,111,null,true);
        check(d.Values.All(x=>!x.Economize),"Unreliable observations immediately request restoration");
        d=policy.Evaluate(mixed,a,null,true,0,12,115,null,true);
        check(!d[c].Economize,"Restart the delay after uncertainty");
        check(!SafeToPark(10,10)&&!SafeToPark(10,0)&&SafeToPark(10,12),"Never auto-minimize the actual foreground or when focus is unknown");
        check(PollPeriod(true,false,false,false,false)==4&&PollPeriod(true,true,false,false,false)==2&&
            PollPeriod(false,false,false,false,false)==2&&PollPeriod(true,false,true,false,false)==2&&
            PollPeriod(true,false,false,false,true)==2&&PollPeriod(true,false,false,true,false)==2,
            "Reduced polling only during stable background operation");
        check(PlayPolicy.RestrictMask(4095,4,12)==3840&&PlayPolicy.RestrictMask(3073,4,12)==3072&&
            PlayPolicy.RestrictMask(3,4,12)==3,"Shared pool intersects existing masks without widening them");
        check(PlayPolicy.RestrictMask(-1L,1,64)==long.MinValue&&PlayPolicy.RestrictMask(-1L,4,65)==-1L&&
            PlayPolicy.RestrictMask(4095,0,12)==4095&&PlayPolicy.RestrictMask(4095,12,12)==4095&&
            PlayPolicy.RestrictMask(4095,-1,12)==4095,"Zero, invalid and 64-bit pool boundaries");
        var ten=Enumerable.Range(1,10).Select(i=>new PlayPolicy.Window(i+"-900",i>=3)).ToArray();
        policy.Reset();
        policy.Evaluate(ten,ten[0].Key,ten[1].Key,true,4,12,0);
        d=policy.Evaluate(ten.Reverse(),ten[0].Key,ten[1].Key,true,4,12,9);
        check(d.Count==10&&d.Values.Count(x=>x.Protected)==2&&d.Values.Count(x=>x.SharedCpu==4)==8,
            "Ten games share one requested background pool independent of window order");
        d=policy.Evaluate(ten,ten[0].Key,ten[1].Key,true,0,12,9.1);
        check(d.Values.All(x=>x.SharedCpu==0)&&d.Values.Count(x=>x.Economize)==8,
            "Removing the explicit CPU budget retains soft background mode");
    }
}
