using System.Collections.Generic;
using System.Diagnostics;

partial class Orbit {
    void RecoveryPanelTests(){
        // Pure state transitions. Never enumerate windows or dispatch a launch.
        var first=new Profile{Key="first",Name="OrbitFixtureOne"};
        var second=new Profile{Key="second",Name="OrbitFixtureTwo"};
        var roster=new[]{first,second};
        var group=new RecoveryGroup(Bee,PartyRoute.Game);
        var a=new RecoverySlot(first,"71-100");
        var b=new RecoverySlot(second,"72-200");
        group.Slots.Add(a);group.Slots.Add(b);
        var windows=new Dictionary<string,int>{{a.Key,71},{b.Key,72}};
        long tick=2L*Stopwatch.Frequency;
        group.Observe(true,windows,0,tick);
        Check(group.Matches(roster,Bee,PartyRoute.Game)&&group.SameSelection(new[]{first.Key,second.Key})&&
            !a.Lost&&!b.Lost&&!group.CanRepeat(a),"A completed group does not arm a launch while its windows are present");
        windows.Remove(a.Key);
        group.Observe(true,windows,0,2*tick);
        group.Observe(true,windows,0,2*tick);
        Check(!a.Lost,"A duplicate refresh cannot confirm a missing window");
        group.Observe(false,windows,0,3*tick);
        group.Observe(true,windows,0,4*tick);
        Check(!a.Lost&&!group.CanRepeat(a),"An incomplete sample interrupts disappearance confirmation");
        group.Observe(true,windows,0,5*tick);
        Check(a.Lost&&!b.Lost&&!group.CanRepeat(a),"A surviving client blocks retry of an absent group member");
        windows.Clear();
        group.Observe(true,windows,1,6*tick);
        group.Observe(true,windows,1,7*tick);
        Check(b.Lost&&!group.CanRepeat(a)&&!group.CanRepeat(b),"A tray process prevents every retry");
        group.Observe(true,windows,0,8*tick);
        group.Observe(true,windows,0,9*tick);
        Check(group.CanRepeat(a)&&group.CanRepeat(b)&&!group.CanRepeat(new RecoverySlot(first,a.Key)),
            "Only original slots are eligible after two complete empty samples");
        group.Observe(false,windows,-1,10*tick);
        Check(a.Lost&&!group.CanRepeat(a),"Losing trustworthy evidence preserves the notice but withdraws readiness");
        group.Observe(true,windows,0,11*tick);
        group.Observe(true,windows,0,15*tick);
        Check(!group.CanRepeat(a),"An extended sampling gap requires another complete empty sample");
        windows["71-300"]=71;
        group.Observe(true,windows,0,16*tick);
        Check(a.Lost&&!group.CanRepeat(a),"A foreign process reusing a PID blocks launch and cannot inherit the old binding");
        windows.Clear();windows[a.Key]=71;
        group.Observe(true,windows,0,17*tick);
        Check(!a.Lost&&b.Lost&&!group.CanRepeat(b),"Return of the exact old window clears its notice");
        Check(!group.Matches(roster,"1818",PartyRoute.Game)&&!group.Matches(roster,Bee,PartyRoute.Invite)&&
            !group.Matches(new[]{second,first},Bee,PartyRoute.Game)&&!group.SameSelection(new[]{second.Key,first.Key}),
            "Changes to the destination, order or route reject stale offers");
        var edited=first.Copy();edited.Name="OrbitFixtureEdit";
        Check(!group.Matches(new[]{edited,second},Bee,PartyRoute.Game),"Renamed cards cannot inherit a recovery offer");
        edited=first.Copy();edited.SharedSite=!first.SharedSite;
        Check(!group.Matches(new[]{edited,second},Bee,PartyRoute.Game),"A different site partition requires manual sign-in");
        Check(!new RecoveryGroup(GpoPlace,PartyRoute.Game).Ordinary&&
            !new RecoveryGroup(GpoPlace,PartyRoute.Gpo).Ordinary&&
            !new RecoveryGroup(Bee,PartyRoute.Leader).Ordinary&&
            !new RecoveryGroup(Bee,PartyRoute.Invite).Ordinary&&
            !new RecoveryGroup("https://www.roblox.com/games/1818",PartyRoute.Game).Ordinary,
            "No GPO, leader, invite or URL retries from the lost-window panel");
    }
}
