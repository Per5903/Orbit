using System;
using System.Collections.Generic;
using System.Windows;
using System.Linq;
using System.Threading.Tasks;

partial class Orbit {
    void GpoGroupTests(List<Profile> list){
        var state=new GpoGroup();
        var live=new Dictionary<string,int>();var owners=new Dictionary<string,string>();
        string leader=list[0].Key,second=list[1].Key;
        state.SetTarget(GpoTarget.FirstSea);
        for(int i=0;i<list.Count;i++){
            string key=(401+i)+"-"+(801+i);
            live.Add(key,401+i);owners.Add(key,list[i].Key);
            Check(state.Add(list[i].Key,key)&&!state.OnServer(list[i].Key),"GPO menu "+i+" does not imply server or party membership");
        }
        Check(!state.MarkServer(second,"402-899",leader)&&!state.Add("unselected","402-802")&&
            !state.MarkTeam(second,"402-802",leader),"Wrong birth, duplicated binding and early party mark blocked");
        foreach(var pair in owners)state.MarkServer(pair.Value,pair.Key,leader);
        Check(state.Arrived==5&&state.PartyCount==0&&!state.MarkTeam(second,"402-802",leader),"All five can confirm their world before a group exists");
        state.MarkTeam(leader,"401-801",leader);
        foreach(var pair in owners.Where(x=>x.Value!=leader))state.MarkTeam(pair.Value,pair.Key,leader);
        Check(state.PartyCount==5,"Party checks are independent of launch evidence");
        owners["402-802"]="other";state.Prune(live,owners,leader);
        Check(state.Arrived==4&&state.PartyCount==4&&!state.Bound(second,"402-802"),"Reassigned process cannot inherit the server or party");
        live.Remove("401-801");state.Prune(live,owners,leader);
        Check(state.Arrived==3&&state.PartyCount==0,"Departure of leader clears the party");
        state.SetTarget(GpoTarget.UniverseHub);
        Check(state.Arrived==0&&state.Active&&TargetName(state.Target)=="Universe Hub","Changing destination clears checks only");
        state.Start();Check(!state.Active&&state.Target==GpoTarget.UniverseHub,"Fresh run has no earlier clients");
        state.Clear();Check(state.Target==GpoTarget.InGame,"Route reset forgets the world");
    }
    async Task PartyTests(){
        if(!Headless||Demo||!Isolated||!IsTestRoot(Storage.Root))throw new InvalidOperationException();
        var original=data;
        try{
            data=DemoCatalog();data.ShowSkins=true;LoadArtSamples();var list=Roster(data);var other=data.Profiles[5];
            Check(list.Count==5&&ValidRoster(list)&&ValidRoster(list.Take(2).ToList())&&
                !ValidRoster(null)&&!ValidRoster(new[]{list[1]})&&ValidRoster(data.Profiles.Take(6).ToList())&&!ValidRoster(data.Profiles.Take(6).Concat(new[]{new Profile{Key="fixture7",Name="ProfileSeven"}}).ToList()),"Roster accepts two through six distinct profiles");
            Check(!ValidRoster(new[]{list[0],list[0]})&&!ValidRoster(new[]{list[0],new Profile{Name=list[0].Name.ToUpperInvariant()}}),
                "Repeated profile keys and case-insensitive names are rejected");
            var normal=BuildParty(list,Bee,PartyRoute.Game,"","",true);
            Check(normal.GroupRun&&normal.Fast&&!normal.Solo&&normal.Expected.Length==0&&normal.GroupEco&&
                normal.Steps.All(s=>s.Page=="games/"+Bee)&&!normal.Steps.Any(s=>s.Account==other),
                "One leader with four members leaves the unselected profile outside the run");
            var join=BuildParty(list,Bee,PartyRoute.Leader,"DemoLeader","",false);
            Check(!GuidedMember(join)&&join.Steps[0].Page=="games/"+Bee&&join.Steps.Skip(1).All(s=>s.Page==ProfilePage("DemoLeader")),
                "Only followers see the verified profile Join route");
            join.Index=1;
            Check(GuidedMember(join)&&!GuidedMember(CardJourney(list[0],Bee))&&!GuidedMember(normal),
                "Guided joining never enters automatic game-button discovery");
            Check(FailsInput(()=>BuildParty(list,Bee,PartyRoute.Leader,list[1].Name,"",false))&&
                  FailsInput(()=>BuildParty(list,Bee,PartyRoute.Leader,"invalid name","",false))&&
                  FailsInput(()=>BuildParty(list,Bee,PartyRoute.Invite,"","",false))&&
                  FailsInput(()=>BuildParty(list,Bee,PartyRoute.Gpo,"","",true))&&
                  FailsInput(()=>BuildParty(list,Bee,(PartyRoute)99,"","",true)),"Invalid, conflicting and missing group destinations are refused");
            var fake="share?code="+new string('b',32)+"&type=Server";
            var invitation=BuildParty(list,Bee,PartyRoute.Invite,"",fake,false);
            Check(invitation.Steps.All(s=>s.Page==fake&&!s.Help.Contains(fake))&&GuidedMember(invitation),
                "Invite paths are passed unchanged to each profile, absent from visible instructions");
            partyLink=fake;partyLinkTime=elapsed.Elapsed.TotalSeconds;
            var payload=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data);
            Check(!payload.Contains(fake)&&!payload.Contains(new string('b',32)),"No server invite in saved account data");
            ReleaseParty(invitation);
            Check(invitation.Steps.All(s=>s.Page=="")&&partyLink!="","Disposing a journey drops private routes");
            partyLinkTime-=InviteTtl;ForgetExpiredInvite();
            Check(partyLink=="","Unused invitation expires");
            var gpo=BuildParty(list,GpoPlace,PartyRoute.Gpo,"","",true);
            Check(!GuidedMember(gpo)&&gpo.Steps.All(s=>s.Page=="games/"+GpoPlace)&&PlaceLabel(data,GpoPlace)=="Grand Piece Online",
                "GPO routes contain no server code or launch parameter");
            Check(!Players.LaunchAllowed(true,2)&&!PartySession.Matches(true,0,0,5,new string[0],new[]{"1-3","2-4"})&&
                !PartySession.Matches(true,2,0,5,new string[0],new string[0])&&
                !PartySession.Matches(false,0,0,5,new string[0],new string[0]),"Two pre-existing windows, a tray process or an incomplete snapshot stop group creation");
            Check(PartySession.ConsistentStart(true,true)&&PartySession.ConsistentStart(false,false)&&
                !PartySession.ConsistentStart(false,true)&&!PartySession.ConsistentStart(true,false),
                "A complete marker pair is consistent, a single leftover is not");
            Check(!Players.LaunchAllowed(false,0)&&!Players.LaunchAllowed(true,1)&&Players.LaunchAllowed(true,0),
                "Any running Player or incomplete inventory still vetoes a fresh session");
            var formed=new List<string>();var request=new LaunchFlight();
            for(int i=0;i<5;i++){
                string[] before=formed.ToArray();string next=(500+i)+"-"+(9000+i);
                Check(PartySession.Matches(true,0,i,5,before,before.Reverse().ToArray())&&
                    request.Begin(before,list[i].Key,i*30,500+i,next),"Clean membership before step "+(i+1));
                formed.Add(next);
                Check(!request.Observe(formed.ToArray(),i*30+2,true,false)&&
                    request.Observe(formed.ToArray(),i*30+5,true,false)&&request.Detected==next&&
                    !PartySession.Matches(true,0,i,5,before,formed.ToArray()),"Step "+(i+1)+" consumes one unique process");
            }
            Check(!PartySession.Matches(true,0,5,5,formed.ToArray(),formed.ToArray())&&
                !PartySession.Matches(true,0,1,5,new[]{"3-55"},new[]{"3-56"})&&
                !PartySession.Matches(true,0,1,5,new[]{"3"},new[]{"3"})&&
                !PartySession.Matches(true,0,2,5,new[]{"3-55","3-55"},new[]{"3-55","3-55"})&&
                !PartySession.Matches(true,0,2,5,new[]{"3-55","4-72"},new[]{"3-55","8-99"}),"No sixth start, weak identities, PID reuse or membership changes");
            bool refused=false;
            try{using(PartySession.Open(5)){}}
            catch(InvalidOperationException){refused=true;}
            Check(refused&&Players.Ids().Length==0&&sessions.Count==0,"Isolation blocks group activation before inspecting any Player");
            var rights=new ManagedPlayers(300);
            Check(!rights.GrantParty("301-270")&&rights.GrantParty("301-450")&&rights.CanChange("301-450",false),
                "Temporary economy cannot be assigned to an older process");
            rights.Set("301-450",false);
            Check(!rights.GrantParty("301-450")&&!rights.CanChange("301-450"),"Manual lock cannot be overridden by a group");
            rights.Set("303-480",true);rights.GrantParty("303-480");rights.EndParty("303-480");
            Check(rights.CanChange("303-480"),"Manually granted rights survive clearing a temporary grant");
            Check(CanParkMember("42-8","41-6",42,41,true,true,true,false)&&
                !CanParkMember("42-8","41-6",42,42,true,true,true,false)&&
                !CanParkMember("41-6","41-6",41,42,true,true,true,false)&&
                !CanParkMember("42-8","41-6",42,41,false,true,true,false)&&
                !CanParkMember("42-8","41-6",42,41,true,true,true,true)&&
                !CanParkMember("42-8","41-6",42,41,true,true,false,false),"Only a confirmed, opted-in background member can be parked");
            await GpoAccessibleTests();await GpoFlowTests();
            PartyEconomyTests(Check);
            GpoGroupTests(list);GpoInviteTests(Check);
            var expected=list.Select(x=>x.Name).ToArray();expected[0]="TestAlias";
            var frozen=new LobbyNames(list,expected);
            expected[0]="Renamed";
            Check(frozen.Actual(list[0].Key)=="TestAlias"&&list[0].Name!="TestAlias"&&frozen.Same(list)&&
                !frozen.Same(list.AsEnumerable().Reverse().ToList()),"Session nicknames preserve the catalog and freeze the original leader");
            expected[1]="RENAMED";
            Check(FailsInput(()=>new LobbyNames(list,expected))&&FailsInput(()=>new LobbyNames(list,new[]{"Bad Name"})),
                "Conflicting real player names and incorrect roster sizes rejected");
            Check(CanUseLobby(LobbyMode.Team,GpoTarget.FirstSea)&&CanUseLobby(LobbyMode.Team,GpoTarget.SecondSea)&&
                CanUseLobby(LobbyMode.Server,GpoTarget.TradeHub)&&!CanUseLobby(LobbyMode.Team,GpoTarget.TradeHub)&&
                !CanUseLobby(LobbyMode.Server,GpoTarget.InGame),"Party modes constrained to explicit compatible destinations");
            Check(LobbyPort.ValidPeer(GpoFlow.Op.Invite,0,4,5)&&LobbyPort.ValidPeer(GpoFlow.Op.Accept,4,0,5)&&
                !LobbyPort.ValidPeer(GpoFlow.Op.Accept,4,3,5)&&!LobbyPort.ValidPeer(GpoFlow.Op.Invite,2,4,5)&&
                !LobbyPort.ValidPeer(GpoFlow.Op.Invite,0,5,5),"Only the leader can invite and only followers can accept from the leader");
            var held=new LaunchFlight();
            Check(held.Begin(new string[0],"own",1)&&!held.DispatchFailed("other",true)&&held.Pending&&
                held.DispatchFailed("own",true)&&!held.Pending,"Only a matching unsent launch can release a reservation immediately");
            Check(held.Begin(new string[0],"own",2)&&!held.DispatchFailed("own",false)&&held.Unclear&&
                !held.Begin(new string[0],"own",3),"Uncertain delivery blocks another attempt");
            held.Reset();
            Check(held.Begin(new string[0],"own",4,42,"42-180")&&!held.DispatchFailed("own",true)&&held.Unclear,
                "A reported native process cannot be discarded as unsent");
            SetRoster(list);Navigate(FiveTab);StartParty();
            Check(plan==null&&sessions.Count==0&&seen.Count==0,"The preview cannot start websites, games or a group");
            partyLeaderName="DemoLeader";partyRoute=PartyRoute.Leader;partyEconomy=true;
            Draw();await Task.Delay(90);ExampleShot("party.png");
            Check(fiveTiles.Count==5&&cards.Children.Count>=4&&sub.Text.Contains("5 / 6"),"Five-player controls and live counts are present");
            Width=980;Height=615;await Task.Delay(170);ExampleShot("party-small.png");
            Check(scroll.ExtentWidth<=scroll.ViewportWidth+2&&tools.ActualWidth>0,"Narrow group page has no horizontal scroll");
            ExerciseForm(OpenRosterLibrary,f=>f.Shot("rosters.png"));
            ChoosePartyRoute(PartyRoute.Gpo);await Task.Delay(100);ExampleShot("party-gpo-small.png");
            Check(FivePlace==GpoPlace&&partyRoute==PartyRoute.Gpo&&partyLeaderName==""&&!HasPartyCode,"GPO selection clears prior leader and does not invent a private code");
            gpoGroup.SetTarget(GpoTarget.FirstSea);
            var aliases=list.Select(x=>x.Name).ToArray();
            var entries=new[]{new InviteEntry(list[2].Name,true,aliases),new InviteEntry("DemoFriend",false,aliases)};
            lobbyMode=LobbyMode.Team;preparedNames=new LobbyNames(list,null,entries);
            gpo.Index=1;
            Check(NeedsLobbyCheck(gpo)&&!await CheckPriorMenu(gpo,1),"An isolated menu probe cannot inspect a real client or skip the first check");
            gpo.LobbyChecks=1;
            Check(!NeedsLobbyCheck(gpo)&&!NeedsLobbyCheck(normal),"One successful check permits one queue transition");
            gpo.Index=0;gpo.LobbyChecks=0;
            ExerciseForm(LobbySettings,f=>f.Shot("gpo-automation.png"));
            Check(CanMinimizePeer(true,entries,1)&&CanMinimizePeer(true,entries,4)&&!CanMinimizePeer(true,entries,0)&&
                !CanMinimizePeer(true,entries,2)&&!CanMinimizePeer(false,entries,1)&&!CanMinimizePeer(true,null,1),
                "Only unrelated windows can be minimized after the initial party check");
            Check(GetLobbyTargets()==null&&!LobbyReady(list)&&!LobbyBusy,"Demonstration cannot acquire a target or skip the missing code");
            Draw();
            Width=1210;Height=812;await Task.Delay(160);ExampleShot("party-gpo.png");
            ExerciseForm(ChooseGpoTarget,f=>f.Shot("gpo-targets.png"));
            lobbyMode=LobbyMode.Off;preparedNames=null;
            for(int i=0;i<4;i++){
                string key=(606+i)+"-"+(9000+i);
                gpoGroup.Add(list[i].Key,key);
                gpoGroup.MarkServer(list[i].Key,key,list[0].Key);
                if(i==0||i==2)gpoGroup.MarkTeam(list[i].Key,key,list[0].Key);
            }
            EnableWorldEconomy();
            Check(!gpoWorldEconomy&&!partyState.Active,"Manual server and party marks do not grant any control");
            var dummy=new SiteGame("606-9000",GpoPlace,list[0].Key,new PlayerEvidence("606-9000",GpoPlace,Storage.Root)){NativeIdentity="606-9000"};
            Check(!GpoWorldMember("606-9000",list[0].Key,dummy),"World economy requires its own permission");
            gpoWorldEconomy=true;
            Check(GpoWorldMember("606-9000",list[0].Key,dummy)&&!GpoWorldMember("606-9001",list[0].Key,dummy)&&
                !GpoWorldMember("606-9000",list[1].Key,dummy),"World economy rechecks the owner and birth after a teleport");
            gpoWorldEconomy=false;
            ExerciseForm(GpoInviteList,f=>f.Shot("gpo-invites.png"));
            gpoGroup.Start();
            plan=gpo;plan.Index=2;Draw();await Task.Delay(90);ExampleShot("party-progress.png");
            Check(!ReadyForPartyStep(gpo)&&!PartyConnectionReady(gpo,null)&&!partyMembers.Any(),"A plan alone cannot give a process control or launch rights");
            string priorPhase=queuePhase;
            try{
                plan.Stopped=true;queuePhase=Browser.GameUnavailable;RefreshFiveCards();
                Check(fiveTiles.Count(t=>t.State.Text=="GPO недоступна")==1&&
                    fiveTiles.Single(t=>t.Account==plan.Current.Account).State.ToolTip as string==UnavailableNotice(GpoPlace),
                    "Unavailable game only changes the current card and does not blame a profile");
                plan.Stopped=false;RefreshFiveCards();
                Check(fiveTiles.All(t=>t.State.Text!="GPO недоступна"),"Resuming clears the unavailable badge");
            }finally{queuePhase=priorPhase;plan.Stopped=false;}
            ReleaseParty(plan);plan=null;
        }finally{
            plan=null;data=original;partyEconomy=false;ClearPartySettings();Save();
            Width=1210;Height=812;Navigate("Все аккаунты");
        }
    }
}
