using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Linq;
partial class Orbit {
    void Check(bool success,string message){
        File.AppendAllText("tests.txt",(success?"OK   ":"FAIL ")+message+Environment.NewLine);
        if(!success)throw new Exception(message);
    }
    // Demo documentation uses fixed counters instead of readings from the contributor's machine.
    void ExampleShot(string file){
        if(!Headless||Demo||!Isolated||!IsTestRoot(Storage.Root))throw new InvalidOperationException();
        var beforeCpu=topCPU.Text;var beforeRam=topRAM.Text;var previous=notice.Text;
        var line=fiveLoad==null?null:fiveLoad.Text;
        var previousWarning=warningBar.Visibility;
        try{
            warningBar.Visibility=Visibility.Collapsed;
            topCPU.Text="18%";topRAM.Text="9,4 ГиБ";
            notice.Text="Пример интерфейса   ·   Вымышленные профили и показатели нагрузки";
            if(tab==FiveTab&&fiveLoad!=null)
                fiveLoad.Text="Весь ПК   18% CPU      /      Player   0% CPU      /      Частная ОЗУ   0,0 ГиБ      /      Свободно   9,4 ГиБ";
            if(tab=="Обзор"&&overviewChart!=null){
                overviewCPU.Text=topCPU.Text;overviewFree.Text=topRAM.Text;
                var demo=new System.Collections.Generic.Queue<PointSample>();
                foreach(int value in new[]{18,20,19,23,24,21,30,28,21,24,26,20,19,17,14,21,18,22,25,36,32,28,25,28,18,15,12,16,19,14,18})
                    demo.Enqueue(new PointSample{seconds=demo.Count*2,systemCPU=value,playerCPU=0});
                overviewChart.Update(demo);
            }
            Shot(file);
        }finally{
            warningBar.Visibility=previousWarning;
            topCPU.Text=beforeCpu;topRAM.Text=beforeRam;notice.Text=previous;
            if(fiveLoad!=null&&line!=null)fiveLoad.Text=line;
            if(tab=="Обзор")RefreshOverview();
        }
    }
    async Task DashboardTests(){
        var areas=new[]{new System.Drawing.Rectangle(-1920,0,1920,1040),new System.Drawing.Rectangle(0,0,2560,1400)};
        bool valid=true;
        for(int n=1;n<=30;n++)for(int style=0;style<2;style++){
            var rects=PlanGrid(areas,n,style);
            valid&=rects.Length==n&&rects.All(rect=>areas.Any(a=>a.Contains(rect)));
            for(int i=0;i<rects.Length;i++)valid&=!rects.Skip(i+1).Any(x=>x.IntersectsWith(rects[i]));
        }
        Check(valid,"60 layout configurations on two displays");
        var snap=Snapshot();await Task.Delay(100);
        using(var own=System.Diagnostics.Process.GetCurrentProcess())
            Check(snap.Count==1&&snap.ContainsKey(own.Id),"Isolated diagnostics only inspect the test process");
        Check(Rank(snap,Snapshot(),0.1).Count>0,"CPU and memory diagnostics");
        var g=new Pressure();
        Check(!g.Push(91,9000,85,5)&&!g.Push(91,9000,85,5)&&g.Push(91,9000,85,5)&&g.Active,"Three high samples delay starts");
        g.Push(82,9000,85,5);g.Push(20,9000,85,5);g.Push(20,9000,85,5);
        Check(g.Active&&g.Push(20,9000,85,5)&&!g.Active,"Three stable samples resume");
        for(int i=0;i<3;i++)g.Push(15,1000,85,5);
        Check(g.Active,"Memory alert");
        data.BenchCount=10;data.BenchPlace="12345";Navigate("Тест игры");Check(Target==10&&BenchName=="Place 12345","Custom test parameters");
        data.BenchCount=5;data.BenchPlace="1818";baselineMode=true;Draw();Check(Target==0,"Baseline test");baselineMode=false;
        Navigate("История");Check(cards.Children.Count==1,"Empty history");
        var one=new RunRecord{game="Демо · Тест A",placeId=12345,playerWindows=5,duration=90,eco=true,samples=Enumerable.Range(0,46).Select(i=>new PointSample{seconds=15+i*2,systemCPU=59+Math.Sin(i*0.42)*12+i%5,playerCPU=29+Math.Cos(i*0.31)*8,playerMB=3910+14*i+i%4*58,freeMB=10890-i*15,usedSystemMB=21000+i*15,minimized=4}).ToList()};
        var two=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<RunRecord>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(one));
        two.game="Демо · Тест B";two.eco=false;
        foreach(var point in two.samples){point.systemCPU+=8;point.playerCPU+=7;point.playerMB+=512;}
        Check(Comparable(one,two)&&Math.Abs(one.MeanRam()-two.MeanRam()+0.5)<.001,"Comparable sessions and memory delta");
        two.samples[0].minimized=2;Check(!Comparable(one,two),"Mixed window states warned");two.samples[0].minimized=4;
        Check(Csv(one).Split(new[]{(char)10},StringSplitOptions.RemoveEmptyEntries).Length==47&&!Csv(one).Contains("Тест"),"Numeric CSV without profile data");
        compareRun=SaveRun(two);await Task.Delay(20);selectedRun=SaveRun(one);
        File.WriteAllText(System.IO.Path.Combine(Storage.Root,"Run-Bad.json"),"invalid");
        int broken;Check(LoadRuns(out broken).Count==2&&broken==1,"Damaged file isolation");
        Navigate("История");await Task.Delay(250);Shot("history.png");
        MiniMonitor();await Task.Delay(300);
        Check(mini!=null&&!mini.IsActive&&!mini.Topmost&&!mini.ShowActivated&&!mini.ShowInTaskbar&&mini.Left<0&&mini.Top<0,"Off-screen mini monitor without activation");
        mini.Shot("mini.png");mini.Close();await Task.Delay(120);
        Check(mini==null&&WindowState==WindowState.Normal,"Restore from mini monitor");
    }
    async Task Tests(){
        var sandboxRoot=Storage.Root;
        if(!testingMode||!Headless||!IsTestRoot(sandboxRoot)){
            Environment.ExitCode=1;Close();return;
        }
        File.WriteAllText("tests.txt","");
        try{
            Check(!ShowActivated&&!IsActive&&!ShowInTaskbar&&!Topmost&&Left<0&&Top<0,"Off-screen manager without activation");
            foreach(var weight in new[]{FontWeights.Normal,FontWeights.SemiBold,FontWeights.Bold}){
                var face=new System.Windows.Media.Typeface(weight==FontWeights.Bold?HeadingType:InterfaceType,FontStyles.Normal,weight,FontStretches.Normal);
                System.Windows.Media.GlyphTypeface glyph;
                Check(face.TryGetGlyphTypeface(out glyph)&&glyph.FontUri.Scheme=="pack"&&glyph.Weight==weight&&
                    "Aa01@ЯяЁёЙй".All(ch=>glyph.CharacterToGlyphMap.ContainsKey(ch)),
                    "Embedded Cyrillic typeface "+weight+" "+(glyph==null?"missing":glyph.FontUri.ToString()));
            }
            Check(Players.Ids().Length==0,"Isolated Player discovery is disabled");
            Check(!Players.LaunchAllowed(false,0)&&!Players.LaunchAllowed(true,1)&&!Players.LaunchAllowed(true,2)&&Players.LaunchAllowed(true,0),"Launch only when Player is absent and the snapshot is complete");
            Check(new LoadMeter().Hold(new Catalog{MaxPlayers=10},0,1,false).Contains("Player"),"Old player limits cannot override a running instance");
            Check(new System.IO.DirectoryInfo(Environment.CurrentDirectory).Name.StartsWith("Orbit.TestResults-"),"Reports have an isolated working folder");
            await TestBody();
        }
        catch(Exception e){Environment.ExitCode=1;File.AppendAllText("tests.txt",e.ToString());}
        foreach(var b in sessions.Values.ToArray())b.Close();
        await Task.Delay(1400);
        try{Directory.Delete(sandboxRoot,true);}catch{}
        Close();
    }
    async Task TestBody(){
            if(Environment.GetCommandLineArgs().Contains("--gpo-lab")){Hide();await GpoLab();return;}
            if(Environment.GetCommandLineArgs().Contains("--web-lab")){Hide();await WebTests();return;}
            if(Environment.GetCommandLineArgs().Contains("--timing")){
                Hide();
                data.BenchSeconds=30;baselineMode=true;
                Navigate("Тест игры");BeginTest();
                Check(sampling!=null&&points.Count==0,"Start independent counters without warm-up samples");
                var timeout=System.Diagnostics.Stopwatch.StartNew();
                while(sampling!=null&&timeout.Elapsed.TotalSeconds<65){
                    await Task.Delay(330);
                    UpdatePlayers();
                }
                int broken;
                var saved=LoadRuns(out broken);
                Check(sampling==null&&saved.Count==1&&broken==0,"One complete run during additional UI refreshes");
                var r=saved.Single().Record;
                Check(r.Valid()&&r.playerWindows==0&&r.samples.Count>=10&&r.samples.All(s=>s.interval>=1.49&&s.interval<=6&&s.playerCPU==0),"Monotonic weighted intervals in a 30 s integration run");
                Check(r.samples.Sum(s=>s.interval)>=29.99&&Math.Abs(r.samples.Sum(s=>s.interval)-r.samples.Last().seconds)<0.02,"Recorded duration matches elapsed counter time");
                Check(r.samples.All(s=>s.gpu3D==null&&s.foregroundCPU==null)&&!Csv(r).Contains("NaN"),"Unavailable readings remain blank");
                Check(r.schema==4&&r.samples.All(x=>x.managedWindows==0&&x.quietTimerWindows==0&&x.effectiveEcoreWindows==0)&&
                    Csv(r).Trim().Split('\n').All(row=>row.Split(';').Length==43),"Policy counters and private RAM in versioned numeric CSV");
                File.AppendAllText("tests.txt","Timing complete   "+r.samples.Count+"   "+r.samples.Last().seconds+"\n");
                return;
            }
            Check(Storage.Place("https://www.roblox.com/games/123/Test")=="123"&&Storage.Place("https://evil.example/123")==""&&Storage.Place("0")==""&&Storage.Place("123")=="123","Place validation");
            Check(Storage.Place("https://www.roblox.com/ru/games/1537690962/Bee-Swarm-Simulator")==Bee&&
                Storage.Place("https://www.roblox.com/games/start?placeId=1537690962")==Bee&&
                Storage.Place("https://roblox.com/en-us/games/1537690962?ref=x")==Bee,"Plain, localized and start links");
            Check(Storage.Place("https://www.roblox.com.evil.example/games/123")==""&&Storage.Place("9999999999999999999")==""&&
                Storage.Place("123/456")==""&&Storage.Place(null)=="","Invalid IDs, domains and bare paths blocked");
            Check(Storage.NickOnly("1. Example_1")=="Example_1" && Storage.NickOnly("2) @Example2")=="Example2","Numbered nicknames");
            Check(Storage.NickOnly("1. Demo:PLACEHOLDER")==""&&Storage.Sensitive("Example\n2. Demo:PLACEHOLDER")&&!Storage.Sensitive("3. Demo"),"Reject whole credential paste");
            Check(Storage.Place("https://www.roblox.com/games/1818?privateServerLinkCode=12345")==""&&
                Storage.Sensitive("https://www.roblox.com/share?code=secret&type=Server"),"Private invites cannot silently become ordinary game launches");
            Check(Storage.Valid("Alex_001")&&!Storage.Valid("a:b"),"Names");
            data.ShowSkins=false;Draw();await Task.Delay(350);ExampleShot("empty.png");
            Check(data.Profiles.Count==0&&cards.Children.Count==3&&!tools.Children.Contains(searchFrame),"First-run onboarding stays local without a redundant search bar");
            Navigate("Тест игры");PauseLogin();Check(pausedByUser,"Login pause");PauseLogin();
            Check(TestProfiles().Count==0&&data.Profiles.Count==0,"No automatic test profiles");
            CatalogRecoveryTests.Run(Check);MeterTests(Check);PlayPolicyTests(Check);EfficiencySets.SelfTest(Check);ClientMemoryTests(Check);LoadMeter.SelfTestPower(Check);ManagedPlayers.SelfTest(Check);ECorePressure.SelfTest(Check);ReliefPolicy.SelfTest(Check);FreshCatalogTests(Check);PortableWindowTests(Check);WindowSizeTests(Check);CatalogTransactionTests.Run(Check);
            data.Profiles.Clear();Draw();await Task.Delay(250);Shot("cross.png");
            Check(Report(new System.Collections.Generic.List<PointSample>{new PointSample{playerMB=2048,systemCPU=50,playerCPU=25,freeMB=4096}}).Contains("50"),"Game report");
            await UpgradeTests();
            await DashboardTests();
            Navigate("Все аккаунты");
            var sim=new LoadMeter{FreeMB=12000,Cpu=40};
            Check(sim.Hold(data,1,5,true)==""&&sim.Hold(data,2,5,true)!=""&&sim.Hold(data,0,10,false)!="","Queue limits");
            data.LowRam=true;Check(meter.Hold(data,1,1,true)!="","Single site limit");data.LowRam=false;
            if(Environment.ProcessorCount==12)Check(LoadMeter.RestrictMask(4095,4)==3840&&LoadMeter.RestrictMask(3,4)==3,"Shared CPU mask, preserves existing restrictions");
            using(var own=System.Diagnostics.Process.GetCurrentProcess()){
                var mask=own.ProcessorAffinity;try{
                    var selected=new IntPtr(LoadMeter.RestrictMask(mask.ToInt64(),4));
                    own.ProcessorAffinity=selected;own.Refresh();
                    Check(own.ProcessorAffinity==selected,"Windows affinity on test process");
                }finally{own.ProcessorAffinity=mask;}
                own.Refresh();Check(own.ProcessorAffinity==mask,"Affinity restored");
            }
            sim.Cpu=91;Check(sim.Hold(data,0,0,false)!="","CPU guard");
            sim.Cpu=30;sim.FreeMB=3200;Check(sim.Hold(data,0,0,true)!="","Memory guard");
            sim.Observe("a",0);
            for(int i=1;i<=75;i++)sim.Observe("a",System.Diagnostics.Stopwatch.Frequency*(long)i);
            Check(sim.Recent().Contains("60 с"),"Rolling load window");
            sim.Observe("b",System.Diagnostics.Stopwatch.Frequency*76L);
            Check(sim.Recent().Contains("Собираем"),"Window change resets sample");
            using(var proc=System.Diagnostics.Process.GetCurrentProcess())sim.Update(new System.Diagnostics.Process[0],false,proc.ProcessName);
            Check(sim.ExtraCount>=1&&sim.ExtraMB>0,"Live process resource monitor");
            Check(LoadMeter.ParseNames("editor.exe, Editor, test, abc/def").Length==2,"Read-only monitor names");
            Check(new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Catalog>("{}").MaxWeb==2,"Old catalog defaults");
            Navigate("Нагрузка");Draw();UpdatePlayers();singleFocus=true;Draw();singleFocus=false;Draw();await Task.Delay(200);Shot("load.png");Navigate("Все аккаунты");
            foreach(string nick in new[]{"LunarFox","Mango_02","NovaRunner","CobaltSky","Mooncake_5","PixelRider"}){
                data.Profiles.Add(new Profile{Name=nick,Group=data.Profiles.Count%2==0?"Основные":"Друзья",Star=data.Profiles.Count<2,Note=data.Profiles.Count==0?"Строительство и тесты":""});
            }
            data.Games.Add(new Game{Title="Demo",Id="123"});Save();Save();
            data.ShowSkins=true;LoadArtSamples();
            await TestPublicSkins();
            var both=data.Profiles.Take(2).ToList();
            var repeated=new System.Collections.Generic.List<Profile>{both[0],both[0]};
            Check(FailsInput(()=>SetCardPlaces(repeated,"1818"))&&FailsInput(()=>SetCardPlaces(both,"1818&extra=1")),"Card updates reject repeated profiles and malformed place IDs");
            var places=both.Select(x=>x.Place).ToArray();
            SetCardPlaces(both,"1818");
            Check(both.All(x=>x.Place=="1818")&&Storage.Load().Profiles.Take(2).All(x=>x.Place=="1818"),"A shared game choice commits without starting Player");
            for(int i=0;i<both.Count;i++)both[i].Place=places[i];
            Save();
            await TogetherTests();
            await FiveTests();
            await PartyTests();await GroupLayoutTests();PartyInviteTests(Check);BrowserBarTests();GpoWatchTests();await GpoReinviteTests();
            SnapshotTests();CapacityTests();SavedRosterTests();GpoNickPortTests();await GpoRecipientsTests();IdleTests();TimingModelTests();WebReadinessTests();RecoveryPanelTests();
            await FarmTests();
            Check(Storage.Load().Profiles.Count==6&&Storage.Load().Games[0].Id=="123","Saved and restored encrypted catalog");
            notice.Text=skinPreview?"Демонстрация интерфейса   ·   Пример с публичными миниатюрами Roblox и условными никами":"";
            Navigate("Все аккаунты");await Task.Delay(150);ExampleShot("preview.png");
            var accountSearchWidth=searchFrame.ActualWidth;
            foreach(var p in data.Profiles.Take(3))marked.Add(p.Key);
            Draw();await Task.Delay(120);ExampleShot("selected-accounts.png");
            Check(accountSelection.IsVisible&&Math.Abs(accountSearchWidth-searchFrame.ActualWidth)<1&&
                TestTree<System.Windows.Controls.Button>(accountSelection).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Мультизапуск"),
                "Selecting a group exposes launch setup without resizing search");
            marked.Clear();Draw();Check(accountSelection.Child==null,"Clearing selection detaches the batch toolbar");
            var wideName=new Profile{Name=new String('W',20),Group=new String('G',40),Note=new String('Z',99)};
            var sample=AccountCard(wideName);
            sample.Measure(new Size(296,Double.PositiveInfinity));
            sample.Arrange(new Rect(0,0,296,sample.DesiredSize.Height));
            sample.UpdateLayout();
            Check(sample.ActualWidth<=296&&sample.ActualHeight<=266&&
                TestTree<System.Windows.Controls.Button>(sample).All(b=>b.ActualWidth>20),
                "Maximum nickname, group and long note leave the card controls visible");
            filter=1;Draw();Check(VisibleProfiles().Count()==0,"No active sites");
            filter=3;Draw();Check(VisibleProfiles().Count()==6,"Unopened profile filter");
            filter=0;data.SortNames=true;Draw();Check(VisibleProfiles().First().Name=="CobaltSky","Sort by name");data.SortNames=false;Draw();
            Width=980;Height=615;await Task.Delay(260);Shot("small.png");Check(tileGrid.Columns==2,"Narrow two-column layout");
            Width=1210;Height=812;await Task.Delay(160);
            Check(tileGrid.Columns>=2&&tileGrid.Children.Count==6,"Grid mode");
            data.ViewMode=1;Draw();await Task.Delay(150);Shot("list.png");Check(cards.Children.Count==6,"List");
            data.ViewMode=2;Draw();Check(cards.Children.Count==6,"Compact");await Task.Delay(120);Shot("compact.png");
            data.ViewMode=0;Navigate("Обзор");await Task.Delay(200);ExampleShot("overview.png");
            ExerciseForm(OverviewSetup,f=>Check(f.Title.Contains(PlaceLabel(data,overviewPlace))&&plan==null,"Overview uses the single-profile chooser"));
            Navigate("Все аккаунты");
            if(!Headless)search.Focus();
            search.Text="Mango";
            Check(tileGrid.Children.Count==1,"Search");
            Check(tools.Children.Count==2&&tools.Children[1]==searchFrame&&search.Text=="Mango","Search retained when cards redraw");
            Check(System.Windows.Automation.AutomationProperties.GetName(search)=="Ник, группа или заметка","Accessible name on search");
            File.AppendAllText("tests.txt","Focus "+search.IsKeyboardFocused+"\n");
            Navigate("Основные","Основные");Check(tileGrid.Children.Count==3,"Group");
            Navigate("Избранное");Check(tileGrid.Children.Count==2,"Favorites");
            data.Games[0].Group="Основные";Save();Navigate("Игры");Check(cards.Children.Count==2 && Storage.Load().Games[0].Group=="Основные","Game list and group preset");Navigate("Клиенты");Log("Test");Check(history.Count>0,"Client journal");
            Navigate("Все аккаунты");

            var backup=data;
            data=new Catalog();
            for(int i=0;i<1000;i++)data.Profiles.Add(new Profile{Name="Player_"+i,Group="Group"+i%8});
            Save();Draw();
            Check(tileGrid.Children.Count==50 && Storage.Load().Profiles.Count==1000,"1000 profiles, first page");
            page=19;Draw();Check(tileGrid.Children.Count==50,"Last page");
            data=backup;Save();Navigate("Все аккаунты");
            Check(Browser.Folder(data.Profiles[0])!=Browser.Folder(data.Profiles[1]),"Different browser paths");
            File.AppendAllText("tests.txt","OK   Local suite complete\n");
    }
}
