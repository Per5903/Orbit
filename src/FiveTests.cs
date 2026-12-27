using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Orbit {
    async Task FiveTests(){
        Check(NativeLink(Bee)=="roblox://placeId=1537690962"&&FailsInput(()=>NativeLink("0"))&&
            FailsInput(()=>NativeLink(Bee+"&other=1"))&&FailsInput(()=>NativeLink("https://www.roblox.com/games/"+Bee)),"Only validated numeric ID used in direct app links");
        Check(ExactWindows(new[]{"5-2","9-4"},new[]{"9-4","5-2"})&&!ExactWindows(new[]{"5-2"},new[]{"5-3"})&&
            !ExactWindows(new[]{"5-2","5-2"},new[]{"5-2","6-4"}),"Stop the fast queue on identity changes");
        Check(DirectStatus(true,false,false,false,8,-1)==DirectStage.Wait&&
            DirectStatus(true,true,false,false,12,-1)==DirectStage.Stop,"Wait for a real Player and stop when it exits");
        Check(DirectStatus(false,false,true,false,24,-1)==DirectStage.Wait&&
            DirectStatus(false,false,true,false,66,-1)==DirectStage.Stop,"No automatic confirmation from a window without a server");
        Check(DirectStatus(false,true,true,true,30,18)==DirectStage.Stop&&
            DirectStatus(false,false,false,true,20,13)==DirectStage.Stop,"Stop on ambiguity or changed Player identity");
        Check(DirectStatus(false,false,true,true,22,9.9)==DirectStage.Wait&&
            DirectStatus(false,false,true,true,15,12)==DirectStage.Wait&&DirectStatus(false,false,true,true,24,12)==DirectStage.Advance,"Stable server and process required before closing WebView2");
        Check(PlayerTarget.OfficialOrigin("https://www.roblox.com/")&&!PlayerTarget.OfficialOrigin("https://www.roblox.com.bad.example")&&
            !PlayerTarget.OfficialOrigin("http://www.roblox.com")&&PlayerTarget.GameSource("https://www.roblox.com/pl/games/"+Bee+"/Game",Bee)&&
            !PlayerTarget.GameSource("https://www.roblox.com/games/100/Another",Bee)&&!PlayerTarget.GameSource("https://www.roblox.com@bad.example/games/"+Bee,Bee),"Restrict automatic dispatch to the selected game on the Roblox origin");
        Check(!PlayerTarget.GameSource("https://www.roblox.com/games/start?placeId="+Bee,Bee)&&
            !PlayerTarget.GameSource("https://www.roblox.com/ru/games/START?placeId="+Bee,Bee),"Do not substitute the shared desktop session for a profile");
        const string source="https://www.roblox.com/home",origin="https://www.roblox.com";
        Check(Browser.LaunchOrigin(origin,source,false,true)&&Browser.LaunchOrigin(origin,source,true,false)&&
            !Browser.LaunchOrigin(origin,source,false,false),"Manual website Play requires user input");
        Check(!Browser.LaunchOrigin("https://example.invalid",source,true,true)&&
            !Browser.LaunchOrigin(origin,"https://www.roblox.com.example.invalid/home",true,true)&&
            !Browser.LaunchOrigin(origin,"https://user@www.roblox.com/home",false,true)&&
            !Browser.LaunchOrigin(origin,null,true,true),"Only the official website can request Player");
        const string probe="roblox-player:1+launchmode:play+test-fixture";
        Check(PlayerTarget.SingleProtocolArgument(probe)&&!PlayerTarget.SingleProtocolArgument(NativeLink(Bee))&&
            !PlayerTarget.SingleProtocolArgument(probe+"\" /option")&&!PlayerTarget.SingleProtocolArgument(probe+"\\test")&&
            !PlayerTarget.SingleProtocolArgument(probe+"\r\nanother")&&!PlayerTarget.SingleProtocolArgument(probe+new string('a',8192))&&
            !PlayerTarget.SingleProtocolArgument("roblox-player:1+launchmode:studio+test-fixture"),"One website Play argument only. No desktop hand-off, switches, Studio or malformed input");
        var room=System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
        var install=System.IO.Path.Combine(room,"Roblox","Versions","version-test","RobloxPlayerBeta.exe");
        Check(PlayerTarget.InstalledPath(install)&&!PlayerTarget.InstalledPath(install+".cmd")&&
            !PlayerTarget.InstalledPath(install.Replace("version-test","random"))&&!PlayerTarget.InstalledPath("RobloxPlayerBeta.exe"),"Only a versioned desktop Player installation");
        Check(PlayerTarget.PlayerName("RobloxApp.exe")&&PlayerTarget.PlayerName("RobloxPlayerBeta.exe")&&
            !PlayerTarget.PlayerName("Roblox.exe")&&!PlayerTarget.PlayerName(null),"Reject renamed installer and unnamed binaries");
        var installedRelease=new Version(0,777,0,100);
        Check(PlayerTarget.SameRelease(installedRelease,new Version(0,777,234,121))&&
            !PlayerTarget.SameRelease(installedRelease,new Version(0,776,234,121))&&
            !PlayerTarget.SameRelease(installedRelease,new Version(1,777,234,121))&&
            !PlayerTarget.SameRelease(installedRelease,new Version(0,777))&&
            !PlayerTarget.SameRelease(null,installedRelease)&&!PlayerTarget.SameRelease(installedRelease,null),
            "One-run Player build selection requires a complete version in the registered release");
        var packedBuild=new Version(0,777,4,2);
        Check(PlayerTarget.FullBuild("0, 777, 4, 65538",packedBuild).Revision==65538&&
            PlayerTarget.FullBuild("0, 777, 4, 65539",packedBuild)==packedBuild&&
            PlayerTarget.FullBuild("0.776.4.65538",packedBuild)==packedBuild&&
            PlayerTarget.FullBuild(null,packedBuild)==packedBuild,"Show full revision only if it matches all numeric file version fields");
        var sampleBuilds=new Dictionary<string,Version>{{"selected",installedRelease},{"outside",new Version(1,2,3,4)}};
        var chosenBuilds=SelectedBuilds(new List<Profile>{new Profile{Key="first"},new Profile{Key="selected"}},sampleBuilds);
        sampleBuilds.Clear();
        Check(chosenBuilds.Count==1&&chosenBuilds["selected"]==installedRelease,"Build choices follow the profile key and snapshot only the selected roster");
        Check(RemainingSpacing(true,0,0,3)==0&&RemainingSpacing(false,1,2,5)==0&&
            RemainingSpacing(true,1,4,4)==90&&RemainingSpacing(true,2,4,93.99)==1&&
            RemainingSpacing(true,2,4,94)==0&&RemainingSpacing(true,3,200,20)==90,
            "The optional group interval only delays later launches and never shortens a pending wait");
        int tries=0;
        using(var unique=PlayerTarget.ChooseVerified(new[]{"first","FIRST","second"},"first",s=>{
            tries++;return s=="second"?new System.IO.MemoryStream():null;
        }))Check(tries==2&&unique!=null&&unique.CanRead,"A rejected handler can only fall back to a unique verified installation");
        var one=new System.IO.MemoryStream();var two=new System.IO.MemoryStream();
        Check(PlayerTarget.ChooseVerified(new[]{"one","two"},null,s=>s=="one"?one:two)==null&&!one.CanRead&&!two.CanRead,
            "Ambiguous alternatives refused and both file leases released");
        tries=0;
        using(var preferred=PlayerTarget.ChooseVerified(new[]{"one","two"},"two",s=>{
            tries++;return new System.IO.MemoryStream();
        }))Check(tries==1&&preferred!=null,"Prefer verified registered client without opening older versions");
        Check(PlayerTarget.ChooseVerified<System.IO.MemoryStream>(new[]{"one"},"one",s=>null)==null,
            "No verified installation means no dispatch");
        var snap=new ResourceRead.Snapshot{Complete=true,WebKnown=true};
        snap.Game.Count=snap.Game.ReadCount=5;
        Check(!IncompleteSnapshot(snap),"Five players with complete memory counters");
        snap.Idle.Count=snap.Idle.ReadCount=1;
        Check(IncompleteSnapshot(snap),"Background process makes benchmark incomplete");
        snap.Idle.Count=snap.Idle.ReadCount=0;snap.Game.ReadCount=4;
        Check(IncompleteSnapshot(snap)&&IncompleteSnapshot(null),"Incomplete memory readings are reported");
        Check(DefaultFocusBudget(12,5)==2&&DefaultFocusBudget(24,5)==4&&DefaultFocusBudget(12,2)==0&&
            DefaultFocusBudget(4,5)==0&&DefaultFocusBudget(65,5)==0,"Foreground priority scales with group size and available processors");
        EvidenceTests();
        var trialRows=Enumerable.Range(0,5).SelectMany(i=>Enumerable.Range(0,3).Select(j=>new TrialPoint{Weight=2,Phase=i})).ToList();
        Check(CompleteTrial(trialRows),"Five stable background phases");
        Check(!TrialCount(0)&&TrialCount(1)&&TrialCount(2)&&!TrialCount(3),"Only single-window active comparisons accept one or two clients");
        GroupBackgroundTrialTests();
            foreach(var r in trialRows){r.Private=1024;r.Cpu=r.Phase==2?7.25:10;r.Efficient=r.Timers=r.Qos=true;}
            var trialResult=TrialReport(trialRows);
            Check(trialResult.Contains("Частная ОЗУ")&&trialResult.Contains((7.25).ToString("0.00")+"%")&&trialResult.Contains("таймеры"),"Single Player comparison reports separate private RAM and CPU effects");
            trialRows[0].Private=null;
            Check(TrialReport(trialRows).Contains("Рабочий набор"),"Do not mix private and total resident memory in a comparison");
        trialRows.Last().Focus=true;
        Check(!CompleteTrial(trialRows)&&TrialCsv(trialRows,false).Trim().Split('\n').All(row=>row.Split(';').Length==19)&&TrialCsv(trialRows,false).Trim().EndsWith(";1;0"),"Partial background data retained and intervals with focus excluded");
        var original=data;
        try{
            data=data.CopyProfiles();
            data.QuickKeys.Clear();data.FiveKeys=null;
            Check(Roster(data).Count==0,"No arbitrary launch group from a large catalog");
            var list=data.Profiles.Take(5).ToList();
            var sixth=data.Profiles[5];
            var migrating=data.CopyProfiles();
            migrating.QuickKeys=migrating.Profiles.Select(p=>p.Key).ToList();
            Check(Roster(migrating).SequenceEqual(list),"A legacy quick list cannot opt a sixth profile into the party");
            migrating.FiveKeys=new List<string>();
            Check(!Roster(migrating).Any(),"An intentionally empty roster overrides all quick selections");
            migrating.FiveKeys=list.AsEnumerable().Reverse().Select(p=>p.Key).ToList();
            Check(Roster(migrating).SequenceEqual(list.AsEnumerable().Reverse()),"Keep the saved five profiles in their original leader order");
            var options=new Catalog{QuickPlace="1818"};
            Check(DefaultCardPlace(options,new Profile{Place=Bee})==Bee&&DefaultCardPlace(options,new Profile())=="1818"&&
                DefaultCardPlace(new Catalog{QuickPlace="bad"},new Profile())==Bee,"Use the card's game before the inherited default, with a safe fallback");
            var solo=CardJourney(list[0],Bee);
            Check(solo.Solo&&solo.Fast&&solo.Steps.Count==1&&solo.Current.Account==list[0]&&solo.Current.Page=="games/"+Bee&&solo.Expected.Length==0,"A card launches just its own profile, with no pre-existing clients");
            Check(FailsInput(()=>CardJourney(list[0],Bee+"/broken")),"Reject malformed game in the one-card flow");
            plan=solo;Navigate("Вместе");
            Check(tab=="Вместе"&&plan==solo&&sessions.Count==0,"Single profile status panel needs no other profiles");
            plan=null;
            Check(FirstFive(data).SequenceEqual(list.Select(p=>p.Key))&&data.Profiles.Count==6,"Explicit first five leaves extra profiles untouched");
            data.Profiles=list.Take(2).ToList();
            Check(Roster(data).Count==2&&FivePlace==Bee,"Two existing profiles preselected without creating new ones");
            Navigate(FiveTab);notice.Text="Демонстрация интерфейса  ·  Пример с двумя карточками";
            await Task.Delay(150);Shot("five-two.png");
            Profile selected=null;
            Check(FailsInput(()=>WithFive(data,"Demo:placeholder",out selected))&&FailsInput(()=>WithFive(data,list[0].Name.ToUpperInvariant(),out selected))&&
               FailsInput(()=>WithFive(data,"Demo\nOther",out selected))&&data.Profiles.Count==2,"Only a unique nickname accepted in a free slot");
            var partial=WithFive(data,"@UnusedMock",out selected);
            Check(partial.Profiles.Count==3&&partial.FiveKeys.Count==3&&data.Profiles.Count==2&&data.FiveKeys==null,"Changes staged separately before storage commit");
            data.FiveKeys=Roster(data).Select(p=>p.Key).ToList();
            data.Profiles=list.ToList();
            foreach(var item in list.Skip(2))WriteFive(WithFive(data,item.Name,out selected));
            Check(ReferenceEquals(selected,list.Last())&&Roster(data).SequenceEqual(list)&&Storage.Load().FiveKeys.Count==5,"Reuse existing accounts without changing website profile keys");
            var saved=data.CopyProfiles();saved.FiveKeys.Add("missing");saved.FiveKeys.Insert(0,list[0].Key);
            Check(Roster(saved).SequenceEqual(list)&&data.FiveKeys.Count==5,"Stale and duplicate entries ignored");
            RemoveFive(list[2]);
            Check(Roster(data).Count==4&&data.Profiles.Count==5&&!Storage.Load().FiveKeys.Contains(list[2].Key),"Deselecting retains catalog account");
            WriteFive(WithFive(data,list[2].Name,out selected));
            var run=BuildJourney(Roster(data),"",Bee,Social.Game,"",false);
            run.Five=true;run.Before=new string[0];var trial=new LaunchFlight();
            trial.Begin(run.Before,run.Current.Account.Key,0);
            trial.Observe(new[]{"12-300"},1,true,false);
            Check(!CanBind(run,trial,"12-300"),"Window must be stable and attributed to the site");
            trial.Observe(new[]{"12-300"},5,true,false);
            Check(!CanBind(run,trial,"12-300"),"Matching window alone is not a request from this step");
            run.Requested=true;
            Check(CanBind(run,trial,"12-300")&&!CanBind(run,trial,"12-301"),"Confirmed window key includes process birth");
            run.Index++;Check(!CanBind(run,trial,"12-300"),"Another card cannot inherit a completed launch");run.Index=0;
            trial.Ambiguous();Check(!CanBind(run,trial,"12-300"),"Ambiguous launch cannot acquire a label");
            Draw();notice.Text="Демонстрация интерфейса  ·  Пример с пятью карточками";
            await Task.Delay(150);ExampleShot("five.png");
            Check(sub.Text.Contains("5 / 6")&&TestTree<Button>(cards.Children[0])
                .Count(b=>b.Visibility==Visibility.Visible&&AutomationProperties.GetName(b)=="Добавить")==1,
                "A saved five keeps an explicit sixth-slot control");
            plan=run;Draw();await Task.Delay(130);Shot("five-run.png");
            Width=980;Height=615;await Task.Delay(180);Shot("five-small.png");
            Check(fiveTiles.Count==5&&cards.Children[0] is UniformGrid&&sessions.Count==0&&labels.Count==0,"Five cards render without live websites or implied account bindings");
            plan=null;
            var fiveOrder=Roster(data);
            var larger=data.CopyProfiles();larger.Profiles.Add(sixth);
            Check(Roster(larger).SequenceEqual(fiveOrder),"Adding a catalog card never expands a saved roster");
            var six=WithFive(larger,sixth.Name,out selected);
            Check(ReferenceEquals(selected,sixth)&&Roster(six).SequenceEqual(fiveOrder.Concat(new[]{sixth}))&&
                larger.FiveKeys.Count==5&&six.Profiles.Count==6,"Manual sixth selection reuses the saved profile and keeps the original leader");
            WriteFive(six);
            var loaded=Storage.Load();
            Check(Roster(loaded).Select(p=>p.Key).SequenceEqual(data.FiveKeys)&&loaded.FiveKeys.Count==GroupLimit,
                "All six explicit selections survive a catalog reload");
            Check(FailsInput(()=>WithFive(data,"SeventhMock",out selected))&&data.Profiles.Count==6,
                "An attempted seventh profile never mutates the catalog");
            var overflow=data.CopyProfiles();
            var extra=new Profile{Name="SeventhMock"};
            overflow.Profiles.Add(extra);overflow.FiveKeys.Add(extra.Key);
            Check(Roster(overflow).SequenceEqual(Roster(data)),"Oversized saved lists stop at six valid profiles");
            Draw();await Task.Delay(150);ExampleShot("six-small.png");
            var narrow=cards.Children[0] as UniformGrid;
            Check(fiveTiles.Count==GroupLimit&&sub.Text.Contains("6 / 6")&&narrow!=null&&narrow.Columns==3&&narrow.Rows==2&&
                narrow.Children.Count==GroupLimit&&scroll.ExtentWidth<=scroll.ViewportWidth+2&&
                !TestTree<Button>(narrow).Any(b=>AutomationProperties.GetName(b)=="Добавить"),
                "Six cards form two rows of three on a narrow window without a seventh control");
            Width=1210;Height=812;await Task.Delay(160);ExampleShot("six.png");
            var wide=cards.Children[0] as UniformGrid;
            Check(wide!=null&&wide.Columns==GroupLimit&&wide.Rows==1&&fiveTiles.All(t=>t.Frame.ActualWidth>0)&&
                sessions.Count==0&&labels.Count==0,"Six cards fit the wide layout without opening websites or binding windows");
            RemoveFive(sixth);
            Check(Roster(data).SequenceEqual(fiveOrder)&&Storage.Load().Profiles.Count==6&&Storage.Load().FiveKeys.Count==5,
                "Removing the sixth slot restores the previous group while retaining its catalog card");
            var windows=Enumerable.Range(1,5).Select(x=>new PlayPolicy.Window(x+"-100",x!=1)).ToList();
            var game=new PlayPolicy();
            game.Evaluate(windows,"1-100","",true,0,12,0);
            var evaluated=game.Evaluate(windows,"1-100","",true,0,12,5);
            Check(evaluated["1-100"].Protected&&evaluated.Count(x=>x.Value.LowerMemory&&x.Value.Economize&&x.Value.SharedCpu==0)==4,"Five clients with four minimized backgrounds and a protected foreground");
            windows[0]=new PlayPolicy.Window("1-100",true);windows[2]=new PlayPolicy.Window("3-100",false);
            evaluated=game.Evaluate(windows,"3-100","",true,0,12,5.25);
            Check(evaluated["3-100"].Protected&&!evaluated["3-100"].LowerMemory&&!evaluated["1-100"].Economize,"Focus switch removes constraints and gives old foreground grace");
        }finally{data=original;plan=null;Save();Navigate("Все аккаунты");}
    }
}
