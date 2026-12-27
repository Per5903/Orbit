using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

partial class Orbit {
    static bool FailsInput(Action action){
        try{action();return false;}catch(ArgumentException){return true;}
    }
    void UnavailableGameTests(List<Profile> list){
        const string site="https://www.roblox.com/";
        const string path="games/"+GpoPlace+"/Title-Unavailable";
        Check(Browser.UnavailableRoute(site+path,GpoPlace,404)&&
            Browser.UnavailableRoute(site+"ru/"+path+"/?test=1",GpoPlace,200)&&
            !Browser.UnavailableRoute(site+"en-us/"+path,Bee,403)&&
            Browser.UnavailableRoute(site+"en-us/"+path,GpoPlace,403),
            "Unavailable route requires the selected game and accepts localized official pages");
        Check(!Browser.UnavailableRoute(site+path,GpoPlace,429)&&!Browser.UnavailableRoute(site+path,GpoPlace,0)&&
            !Browser.UnavailableRoute(site+path,GpoPlace,503)&&!Browser.UnavailableRoute(site+path,GpoPlace,302),
            "Rate limits, transport errors and intermediate redirects are distinct from an access denial");
        Check(!Browser.UnavailableRoute("https://www.roblox.com.invalid/"+path,GpoPlace,200)&&
            !Browser.UnavailableRoute(site+"login?next=/"+path,GpoPlace,200)&&
            !Browser.UnavailableRoute(site+path+"-Demo",GpoPlace,200)&&
            !Browser.UnavailableRoute(site+path+"/details",GpoPlace,200),
            "Unrelated domains, return URLs and lookalike slugs do not stop a game launch");
        var oldPlan=plan;string phase=queuePhase,previous=notice.Text;
        try{
            plan=BuildParty(list,GpoPlace,PartyRoute.Gpo,"","",false);
            Check(!StopUnavailable(plan,"missing","")&&!StopUnavailable(plan,"unavailable","")&&!plan.Stopped,
                "A missing button or unreadable response is not a Roblox refusal");
            Check(StopUnavailable(plan,Browser.GameUnavailable,"1 / 2    ")&&plan.Stopped&&plan.Index==0&&
                !plan.Requested&&plan.Opened==null&&queuePhase==Browser.GameUnavailable&&
                notice.Text=="1 / 2    GPO сейчас недоступна. Возможно, идёт обновление. Код VIP пока не нужен.",
                "Unavailable GPO stops the queue before dispatch without blaming a profile or claiming confirmed maintenance");
            plan=CardJourney(list[0],Bee);
            Check(StopUnavailable(plan,Browser.GameUnavailable,"")&&plan.Stopped&&
                notice.Text=="Игра сейчас недоступна. Проверьте объявления разработчиков.",
                "An ordinary game card shows no GPO code advice");
        }finally{plan=oldPlan;queuePhase=phase;notice.Text=previous;}
    }
    async Task TogetherTests(){
        var original=data;
        try{
            data=data.CopyProfiles();
            var list=data.Profiles.Take(2).ToList();
            var p=list[0];var q=list[1];
            UnavailableGameTests(list);
            var pair=BuildJourney(list,p.Key,Bee,Social.Pair,"",false);
            Check(pair.Steps.Count==2&&pair.Steps[0].Page==ProfilePage(q.Name)&&pair.Steps[1].Page==RequestsPage&&pair.Steps[1].Friend==ProfilePage(p.Name),"Pair uses profile and incoming requests");
            var main=BuildJourney(data.Profiles,p.Key,Bee,Social.Lead,"",false);
            Check(main.Steps.Last().Account==p&&main.Steps.Last().Page==RequestsPage&&main.Steps.Take(5).All(x=>x.Page==ProfilePage(p.Name)),"Primary account receives last");
            var friend=BuildJourney(list,p.Key,Bee,Social.Name,"@Dove_091",false);
            Check(friend.Steps.All(s=>s.Page=="users/profile?username=Dove_091"),"External friend via official profile page");
            var plain=BuildJourney(list,p.Key,Bee,Social.Game,"",false);
            Check(plain.Steps.All(s=>s.Page=="games/"+Bee)&&!plain.Steps.Any(s=>s.Friend!=""),"Simple launch has no friend action");
            var fast=BuildJourney(list,p.Key,Bee,Social.Game,"",true);
            Check(fast.Steps.All(s=>s.Page=="games/start?placeId="+Bee),"Optional official start link");
            Check(FailsInput(()=>BuildJourney(list,p.Key,Bee,Social.Name,"@"+q.Name,true))&&
               FailsInput(()=>BuildJourney(list,p.Key,Bee,Social.Name,"example:placeholder",false))&&
               FailsInput(()=>BuildJourney(list,p.Key,Bee,Social.Name,"evil.com/",false)),"Reject self, credential format and link in friend field");
            Check(FailsInput(()=>BuildJourney(data.Profiles,"",Bee,Social.Pair,"",false))&&
               FailsInput(()=>BuildJourney(list,"",Bee,Social.Lead,"",false))&&
               FailsInput(()=>BuildJourney(new List<Profile>{p,p},p.Key,Bee,Social.Game,"",false))&&
               FailsInput(()=>BuildJourney(list,p.Key,"1?accessCode=invalid",Social.Game,"",true)),"Invalid plan rejected");
            Check(UniqueLaunch(new[]{"1-1"},new[]{"1-1","2-2"},"2-2")&&
                !UniqueLaunch(new[]{"1-1"},new[]{"1-1","2-2","3-3"},"2-2")&&
                !UniqueLaunch(new[]{"1-1"},new[]{"1-2","2-2"},"2-2"),"Stable launch identity and no second window");
            Check(ResolveKeys(data,new[]{p.Key,p.Key,"deleted",q.Key}).SequenceEqual(list),"Keys deduplicated and stale selection removed");
            Check(!LoadMeter.ChangedProcess("123-999","123")&&!LoadMeter.ChangedProcess("123-999","123-999")&&
                LoadMeter.ChangedProcess("123-999","123-1000"),"Keep pending restoration on transient identity loss");
            Check(LoadMeter.BitCount(3840)==4&&LoadMeter.BitCount(3072)==2&&LoadMeter.BitCount(-1)==64,"Actual pool bit count on sparse and 64-bit masks");
            marked.Add(p.Key);marked.Add(q.Key);ShowTogether();
            Check(picked.Count==2&&leadKey==p.Key&&quickGame==Bee,"Selection copied before navigation");
            social=Social.Pair;Draw();await Task.Delay(170);Shot("together.png");
            RememberTogether(list,true);
            Check(TestProfiles().SequenceEqual(list)&&Storage.Load().Profiles.Count==6&&Storage.Load().QuickKeys.Count==2&&data.BenchCount==2,"Benchmark reuses saved profiles without duplicates");
            data.BenchPlace="1818";Check(TestProfiles().SequenceEqual(list),"Same profiles after game change");
            data.BenchPlace=Bee;
            plan=pair;Draw();await Task.Delay(120);Shot("steps.png");
            RateLimited();
            Check(pausedByUser&&stopStarts&&pauseBar.Visibility==Visibility.Visible&&plan.Index==0,"429 stops launches and preserves step");
            PauseLogin();Check(!pausedByUser&&plan.Index==0&&sessions.Count==0,"Manual resume never retries a request");
            EndJourney(false);
            var samples=new List<PointSample>{new PointSample{seconds=2,interval=2,systemCPU=100,playerCPU=40,playerMB=2048,gpu3D=24},new PointSample{seconds=8,interval=6,systemCPU=0,playerCPU=0,playerMB=1024,gpu3D=0}};
            var r=new RunRecord{game="Demo",samples=samples,inGameMode=true,playerWindows=1};
            Check(r.Valid()&&Math.Abs(r.MeanCpu()-25)<0.0001&&Math.Abs(r.MeanPlayer()-10)<0.0001&&Math.Abs(r.MeanRam()-1.25)<0.0001,"Time-weighted CPU and RAM in history");
            Check(Csv(r).Contains("max_player_3d_percent")&&Csv(r).Contains("24,00")&&Report(samples).Contains("25"),"3D, duration and weighted live report");
            Check(Csv(r).Trim().Split('\n').All(row=>row.Split(';').Length==34),"Consistent CSV with and without GPU samples");
            r.schema=3;
            foreach(var item in samples){item.extraProcesses=5;item.extraCPU=item.seconds==2?8:4;item.extraResidentMB=156;item.extraPrivateMB=120;}
            Check(r.Valid()&&Csv(r).Trim().Split('\n').All(row=>row.Split(';').Length==38)&&Csv(r).Contains(";5;8,00;156;120")&&
                Report(samples).Contains("процессов 5")&&Report(samples).Contains("120 МиБ"),"Aggregate external load without process names in CSV, history and live summary");
            samples[0].extraCPU=null;
            Check(ExtraReport(samples).Contains("1/2")&&!Csv(r).Contains("NaN"),"Omit incomplete CPU intervals without a synthetic zero");
            samples[1].extraCPU=103;Check(!r.Valid(),"Reject implausible external CPU load");samples[1].extraCPU=4;
            samples[1].extraPrivateMB=300;Check(!r.Valid(),"Private memory cannot exceed the working set");samples[1].extraPrivateMB=120;
            samples[0].pooledWindows=2;Check(!r.Valid(),"Reject pool count greater than player count");samples[0].pooledWindows=null;
            samples[0].gpu3D=103;Check(!r.Valid(),"Reject malformed GPU metric");samples[0].gpu3D=null;
            samples[0].interval=samples[1].interval=0;
            Check(r.Valid()&&r.MeanCpu()==50,"Legacy history compatibility");
            Navigate("Тест игры");await Task.Delay(140);Shot("test-game.png");
            Navigate("В игре");SetPlayMode(true,0);
            Check(playMode&&!focusWatch.IsEnabled&&playBudget==0,"Soft play mode without changes in tests");
            primaryKey="55-400";
            Decisions(new System.Diagnostics.Process[0],false);
            Check(primaryKey=="55-400","Transient window loss does not drop primary identity");
            await Task.Delay(100);Shot("game-mode.png");
            await DemoPlayView(async delegate{
                notice.Text="Демонстрация интерфейса   ·   Пример с вымышленными показателями десяти окон";
                await Task.Delay(170);Shot("game-ten.png");
                Check(playTiles.Count==10&&playGrid.Columns==2,"Ten synthetic players fit two columns");
                Width=980;Height=615;await Task.Delay(230);Shot("game-ten-small.png");
                Check(playGrid.Columns==1,"Single column for narrow play view");
                showPlayHelp=true;Draw();await Task.Delay(140);Shot("play-controls-small.png");
                Width=1210;Height=812;await Task.Delay(190);Shot("play-controls.png");
                Check(TestTree<System.Windows.Controls.Button>(cards).Any(bt=>System.Windows.Automation.AutomationProperties.GetName(bt).Contains("Фоновые таймеры")),"Background timer control in the gaming panel");
                Check(playTiles.Values.All(t=>t.Memory.ToolTip!=null&&t.Memory.ToolTip.ToString().Contains("Частные выделения")),"Show per-window RAM components without adding them");
                int savedCount=data.BenchCount;bool savedBaseline=baselineMode;string savedResult=testResult;
                Check(UseCurrentPlayers()&&Target==10,"A game measurement can follow the existing window count");
                data.BenchCount=savedCount;baselineMode=savedBaseline;testResult=savedResult;
                showPlayHelp=false;
            });
            SetPlayMode(false,0);
            Check(!playMode&&!meter.HasAdjustments,"Release game mode");
            Width=980;Height=615;ShowTogether();await Task.Delay(220);Shot("together-small.png");
            Width=1210;Height=812;await Task.Delay(130);
            Check(data.Profiles.Count==6&&sessions.Count==0,"No live web activity in navigation tests");
        }finally{
            plan=null;data=original;prepared=false;social=Social.Game;picked.Clear();leadKey="";quickGame="";
            pausedByUser=stopStarts=false;Save();Navigate("Все аккаунты");
        }
    }
}
