using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;

partial class Orbit {
    string TestPlace {get{return data.BenchPlace;}}
    bool baselineMode;
    int Target {get{return baselineMode?0:data.BenchCount;}}
    string BenchName {get{return baselineMode?"Без Roblox":PlaceLabel(data,TestPlace);}}
    bool startEco,startGameMode,startAuto,tainted;
    bool TestBusy {get{return comparison!=null||sessions.Count!=0||webLife.Draining!=0||busy||LaunchBusy||queueRunning||plan!=null||pausedByUser||playerDialogOpen||!goodSnapshot;}}
    LoadMeter testMeter;
    long firstStamp,priorStamp;
    int startShared,miniCount;
    void ConfigureTest(){
        if(sampling!=null||plan!=null){Warn("Завершите запуск или замер перед изменением настроек.");return;}
        var f=new Form(this,"Параметры замера","Профили сохраняются при смене игры. После перехода проверьте, что загружена нужная карта.");
        var game=f.Input("Ссылка на игру или Place ID",TestPlace,512);
        var count=f.Input("Уже открытых окон для наблюдения  ·  1–10",data.BenchCount.ToString(),2);
        var length=f.Input("Длительность в секундах  ·  30–600",data.BenchSeconds.ToString(),3);
        Gap(f.Body,Btn("Crossroads",()=>game.Text="1818"),8);
        GameButtons(f,game);
        if(f.Run(delegate{
            long place;int n,seconds;
            if(!long.TryParse(Storage.Place(game.Text),out place)||!int.TryParse(count.Text,out n)||n<1||n>10||
              !int.TryParse(length.Text,out seconds)||seconds<30||seconds>600){f.Warn("Проверьте игру, число окон и время замера.");return false;}
            var next=data.CopyProfiles();next.BenchPlace=place.ToString();next.BenchCount=n;next.BenchSeconds=seconds;
            Storage.Save(next);
            data.BenchPlace=next.BenchPlace;data.BenchCount=n;data.BenchSeconds=seconds;baselineMode=false;
            return true;
        })){testResult="Дождитесь загрузки игры и начните замер.";Draw();}
    }
    TextBlock testHealth,testMessage,testLine;
    Button runTest;
    string testResult="Ожидание запуска.";
    string testSignature;
    Stopwatch sampling;
    bool pausedByUser;
    public class PointSample {
        public double seconds,systemCPU,playerCPU,interval;
        public double? gpu3D;
        public int? gpuLagMs,pooledWindows;
        public double? foregroundCPU,backgroundCPU,poolLoad,combined3D;
        public int? activeSlot,minimizedBits,pooledBits,orphanCount;
        public bool? transition;
        public long? privateResidentMB,privateCommitMB,commitRoomMB,orphanMB,orbitPrivateMB,sitePrivateMB;
        public int? extraProcesses,managedWindows,effectiveEcoreWindows,quietTimerWindows,memoryPriorityWindows,ecoWindows;
        public double? extraCPU;
        public long? extraResidentMB,extraPrivateMB;
        public long playerMB,usedSystemMB,freeMB;
        public int minimized;
    }
    List<PointSample> points=new List<PointSample>();
    static double Weighted(IList<PointSample> list,Func<PointSample,double> value){
        if(list.Count==0)return 0;
        if(list.Count==1||list.Any(x=>x.interval<=0))return list.Average(value);
        return list.Sum(x=>value(x)*x.interval)/list.Sum(x=>x.interval);
    }
    static string Report(List<PointSample> list){
        var text=String.Format("Средняя загрузка CPU   •   ПК {0:0.0}%    Player {1:0.0}%\nСумма рабочих наборов   •   средняя {2:0.00} ГиБ    пик {3:0.00} ГиБ\nМинимум свободно {4:0.00} ГиБ    •    Пик CPU компьютера {5:0.0}%",
            Weighted(list,x=>x.systemCPU),Weighted(list,x=>x.playerCPU),Weighted(list,x=>x.playerMB)/1024.0,list.Max(x=>x.playerMB)/1024.0,list.Min(x=>x.freeMB)/1024.0,list.Max(x=>x.systemCPU));
        if(list.All(x=>x.privateResidentMB.HasValue))
            text+="\nЧастная ОЗУ Player   •   в среднем "+(Weighted(list,x=>x.privateResidentMB.Value)/1024.0).ToString("0.00")+" ГиБ";
        var extra=ExtraReport(list);
        if(extra!="")text+="\n"+extra;
        return text;
    }
    static string ExtraReport(IList<PointSample> list){
        if(!list.Any(x=>x.extraProcesses.HasValue))return "";
        var valid=list.Where(x=>x.extraCPU.HasValue&&x.extraProcesses.HasValue).ToList();
        if(valid.Count==0)return "Другие программы   ·   ожидаем полные интервалы";
        int lo=valid.Min(x=>x.extraProcesses.Value),hi=valid.Max(x=>x.extraProcesses.Value);
        string memory=valid.All(x=>x.extraPrivateMB.HasValue)?"частная ОЗУ "+Weighted(valid,x=>x.extraPrivateMB.Value).ToString("0")+" МиБ":
            valid.All(x=>x.extraResidentMB.HasValue)?"рабочий набор "+Weighted(valid,x=>x.extraResidentMB.Value).ToString("0")+" МиБ":"ОЗУ —";
        return "Другие программы   ·   процессов "+lo+(hi==lo?"":"–"+hi)+"    CPU "+Weighted(valid,x=>x.extraCPU.Value).ToString("0.0")+
            "%    "+memory+(list.Count==valid.Count?"":"    ·    интервалов "+valid.Count+"/"+list.Count);
    }
    static bool IncompleteSnapshot(ResourceRead.Snapshot s){
        return s==null||!s.Complete||!s.WebKnown||!s.Game.Complete||!s.Idle.Complete||s.Idle.Count>0;
    }
    void StopTest(string reason){
        sampling=null;testResult=reason;if(tab=="Тест игры")Draw();notice.Text=reason.Split('\n')[0];RefreshGameTest();
    }
    void RefreshGameTest(){
        if(testHealth==null||tab!="Тест игры"||WindowState==WindowState.Minimized)return;
        testHealth.Text="Окна   "+seen.Count+" / "+Target+"    ·    Сайты  "+(sessions.Count+webLife.Draining)+
            (resources!=null&&resources.Idle.Count>0?"   ·   Фон без окна  "+resources.Idle.Count:"");
        testLine.Text="CPU компьютера "+cpuNow.Text+"    /    Player "+(meter.PlayerCpuReady?meter.PlayerCpu.ToString("0.0")+"%":"…")+"    /    "+(resources!=null&&resources.Complete&&resources.Game.Private.HasValue?"Частная ОЗУ "+ShortGB(resources.Game.Private):"Рабочий набор "+GB(meter.UsedMB));
        if(!String.IsNullOrEmpty(data.Extras))testLine.Text+="\n"+meter.ExtrasText();
        testMessage.Text=testResult;
        runTest.Content=sampling==null?"Начать замер":"Остановить";
        runTest.IsEnabled=sampling!=null||(seen.Count==Target&&!TestBusy);
    }
    void TickGame(Process[] wins){
        if(sampling==null){RefreshGameTest();return;}
        if(data.Eco!=startEco||playMode!=startGameMode||(playMode?playBudget:data.SharedCpu)!=startShared||singleFocus!=startAuto){
            StopTest("Режим экономии изменился. Повторите замер.");return;
        }
        if(unverifiedExit||IncompleteSnapshot(resources))tainted=true;
        if(seen.Count!=Target||testSignature!=String.Join(",",seen.Keys)||TestBusy){
            StopTest("Состав окон изменился. Проверьте игру и повторите замер.");return;
        }
        double t=sampling.Elapsed.TotalSeconds;
        if(t<15){testResult="Стабилизация нагрузки   ·   "+Math.Ceiling(15-t)+" с";RefreshGameTest();return;}
        var counters=meter.CurrentCounters;
        if(counters==null)return; // A UI update between sample boundaries.
        bool first=testMeter==null;
        if(first)testMeter=new LoadMeter();
        if(!meter.SystemFresh||!meter.RamReady||!meter.PlayerCpuReady||resources==null||!resources.Complete||
           resources.Stamp!=counters.Stamp||!resources.Game.Complete||resources.Game.Count!=Target||
           wins.Length!=Target||!testMeter.TryRecordTest(meter,counters,seen)){
            StopTest("Данные Player неполны. Проверьте состав окон и повторите замер.");return;
        }
        if(first){
            RefreshGameGpu();
            priorStamp=firstStamp=testMeter.SampleStamp;roles.Boundary();
            testResult="Начало замера. Получаем первый интервал…";RefreshGameTest();return;
        }
        long stamp=testMeter.SampleStamp;
        if(stamp==priorStamp)return;
        double dt=(stamp-priorStamp)/(double)Stopwatch.Frequency;
        double duration=(stamp-firstStamp)/(double)Stopwatch.Frequency;
        if(dt<=0||dt>6||!testMeter.RamReady||!testMeter.SystemFresh||!testMeter.PlayerCpuReady||testMeter.PlayerCpu>101){
            StopTest("Пропуск данных счётчиков. Проверьте окна и повторите замер без сна компьютера.");return;
        }
        priorStamp=stamp;
        roles.Boundary();
        double? focus=null;
        if(!roles.Transition&&roles.Foreground.HasValue&&roles.Foreground.Value>0&&roles.Foreground.Value<=wins.Length){
            int index=roles.Foreground.Value-1;
            WindowCounters.Reading row;
            if(!counters.TryGet(index,wins[index].Id,stamp,out row)){
                StopTest("Состав окон изменился. Повторите замер.");return;
            }
            double rate=testMeter.CpuFor(row.Key);
            if(rate>=0)focus=Math.Round(rate,3);
        }
        var state=resources;
        bool current=state!=null&&state.Complete&&Math.Abs(stamp-state.Stamp)<Stopwatch.Frequency;
        if(!current)tainted=true;
        var point=new PointSample{seconds=Math.Round(duration,3),interval=Math.Round(dt,5),
            systemCPU=Math.Round(testMeter.Cpu,3),playerCPU=Math.Round(testMeter.PlayerCpu,3),
            activeSlot=roles.Foreground,minimizedBits=roles.MinimizedBits,transition=roles.Transition,
            foregroundCPU=focus,backgroundCPU=roles.Transition?null:(double?)Math.Max(0,Math.Round(testMeter.PlayerCpu-(focus??0),3)),
            managedWindows=seen.Keys.Count(key=>MayManage(key)),effectiveEcoreWindows=meter.EfficientWindows,
            quietTimerWindows=meter.TimerWindows,memoryPriorityWindows=seen.Keys.Count(key=>meter.HasLowMemory(key)),
            ecoWindows=seen.Keys.Count(key=>meter.EcoApplied(key)),
            pooledWindows=meter.PoolComplete?(int?)meter.Pool.Windows:null,
            pooledBits=meter.PoolComplete?(int?)meter.PoolFlags:null,
            poolLoad=roles.Transition||!meter.Pool.Load.HasValue||!current?null:(double?)Math.Round(meter.Pool.Load.Value,2),
            privateResidentMB=current?state.Game.Private:null,privateCommitMB=current?state.Game.Commit:null,
            commitRoomMB=testMeter.CommitRoomMB,orphanCount=current?(int?)state.Idle.Count:null,
            orphanMB=current?state.Idle.WS:null,orbitPrivateMB=current?state.Orbit.Private:null,
            sitePrivateMB=current&&state.WebKnown?state.Web.Private:null,
            playerMB=testMeter.UsedMB,usedSystemMB=testMeter.TotalMB-testMeter.FreeMB,freeMB=testMeter.FreeMB,minimized=miniCount};
        if(current&&!String.IsNullOrEmpty(data.Extras)&&meter.ExtraMemoryReady){
            point.extraProcesses=meter.ExtraCount;
            point.extraResidentMB=meter.ExtraMB;
            point.extraPrivateMB=meter.ExtraPrivateMB;
            if(meter.ExtraCpuReady)point.extraCPU=Math.Round(meter.ExtraCpu,3);
        }
        points.Add(point);
        if(duration<data.BenchSeconds)RefreshGameGpu(point);
        testResult="Замер   ·   "+Math.Min(data.BenchSeconds,(int)duration)+" из "+data.BenchSeconds+" с\n"+Report(points);
        RefreshGameTest();
        if(duration<data.BenchSeconds)return;
        try{
            selectedRun=SaveRun(new RunRecord{schema=4,uncertain=tainted,game=BenchName,placeId=baselineMode?0:long.Parse(TestPlace),playerWindows=Target,
                userConfirmed=!baselineMode,eco=startEco,inGameMode=startGameMode,autoMinimize=startAuto,sharedCpu=startShared,
                duration=data.BenchSeconds,timestamp=DateTime.UtcNow.ToString("o"),samples=points});
            compareRun=null;
            StopTest("Готово   ·   "+points.Count+" интервалов   /   Откройте «История»\n"+Report(points));
        }catch(Exception e){StopTest(Report(points)+"\nНе удалось сохранить файл. "+e.Message);}
    }
    void BeginTest(){
        if(sampling!=null){StopTest("Замер остановлен.");return;}
        UpdatePlayers();
        if(seen.Count!=Target||TestBusy){
            Warn("Дождитесь завершения запуска и закройте страницы сайта и сообщения Player.");return;
        }
        tainted=unverifiedExit||IncompleteSnapshot(resources);
        if(tainted&&!testingMode&&!Confirm("Работает Player без окна или не подтверждено завершение сайта. Сохранить результат с предупреждением о неполных данных?"))return;
        if(!baselineMode&&!Confirm("Проверьте, что во всех окнах загружена игра "+BenchName+". Начать замер?"))return;
        startEco=data.Eco;startGameMode=playMode;startAuto=singleFocus;startShared=playMode?playBudget:data.SharedCpu;
        roles.Reset();testMeter=null;points.Clear();testSignature=String.Join(",",seen.Keys);
        sampling=Stopwatch.StartNew();UpdatePlayers();if(tab=="Тест игры")Draw();
    }
    List<Profile> TestProfiles(){
        if(data.QuickKeys!=null&&data.QuickKeys.Count>0)return ResolveKeys(data,data.QuickKeys).Take(Target).ToList();
        return data.Profiles.Take(Target).ToList();
    }
    void OpenSlot(Profile existing){
        if(pausedByUser||playerDialogOpen){Warn("Открытие приостановлено. Завершите проверку и снимите паузу.");return;}
        if(sampling!=null||!data.Profiles.Contains(existing))return;
        if(sessions.Count>0||webLife.Draining>0){
            if(sessions.ContainsKey(existing.Key)){var active=sessions[existing.Key];active.WindowState=WindowState.Normal;active.Activate();return;}
            Warn("Закройте предыдущую страницу после входа в игру. Окно Player оставьте открытым.");return;
        }
        Open(existing,"games/"+TestPlace);
    }
    bool UseCurrentPlayers(){
        if(sampling!=null||seen.Count==0||seen.Count>10)return false;
        string attached="";
        foreach(var key in seen.Keys){
            SiteGame link;
            if(!gameLinks.TryGetValue(key,out link)||!link.Evidence.ConfirmedForStatistics||
               Storage.Place(link.Place)==""||attached!=""&&attached!=link.Place){attached="";break;}
            attached=link.Place;
        }
        baselineMode=false;data.BenchCount=seen.Count;
        if(attached!="")data.BenchPlace=attached;
        testResult=attached!=""?"Выбрана игра из текущего сеанса.":"Проверьте название игры. При необходимости нажмите «Настроить».";
        return true;
    }
    void MeasureCurrent(){
        UseCurrentPlayers();
        Navigate("Тест игры");
    }
    void TestPage(){
        sub.Text=BenchName+"    /    Окон "+Target+"    /    "+data.BenchSeconds+" с";
        var config=Btn("Настроить",ConfigureTest);
        var baseline=Btn(baselineMode?"К игре":"Без Roblox",delegate{baselineMode=!baselineMode;testResult=baselineMode?"Закройте Player и страницы сайта, затем начните замер.":"Дождитесь загрузки игры.";Draw();});
        config.IsEnabled=baseline.IsEnabled=sampling==null;
        var hold=Btn(pausedByUser?"Снять паузу":"Проверка · пауза",PauseLogin,pausedByUser?"#60472C":Line);
        testHealth=T("",14,Mint,true);Put(tools,Row(config,baseline,hold),Dock.Right);tools.Children.Add(testHealth);
        var help=Wrapped("Выберите один профиль. После загрузки карты закройте страницу сайта. Если игра уже открыта, нажмите «Выбрать открытые».",14);
        var buttons=new WrapPanel();
        foreach(var p in TestProfiles()){
            bool active=sessions.ContainsKey(p.Key);
            var b=Btn("@"+p.Name,()=>OpenSlot(p),active?"#24534D":"#393553");
            b.Margin=new Thickness(0,2,7,3);b.IsEnabled=!pausedByUser&&sampling==null&&plan==null;
            buttons.Children.Add(b);
        }
        var pick=Btn("Выбрать аккаунты",delegate{
            quickGame=TestPlace;prepared=true;
            PrepareTogether(TestProfiles().Select(p=>p.Key));ShowTogether();
        },"#43396D");
        pick.IsEnabled=sampling==null;
        if(!baselineMode&&seen.Count==0)Gap(cards,Box(Col(Split(T("Сохранённые профили",17,White,true),pick),help,buttons)),0,12);
        if(seen.Count>0&&seen.Count<=10&&sampling==null){
            var current=PlayButton("Выбрать открытые   ·   "+seen.Count,delegate{if(UseCurrentPlayers())Draw();},"#393156","#E3DBFF");
            Gap(cards,Box(Split(Wrapped("Для замера уже открытых окон запускать игру заново не нужно.",13,White),current)),0,12);
        }
        var confirm=T(baselineMode?"Оставьте обычные программы открытыми. Сравните результат с игровым замером, чтобы оценить фоновую нагрузку.":"Orbit считает окна. Подтвердите вручную, что все аккаунты уже в игре. Для сравнимого результата не меняйте графику и число свёрнутых окон до конца замера.",14,Muted);confirm.TextWrapping=TextWrapping.Wrap;
        runTest=Btn("Начать замер",BeginTest,"#7057EE");
        testLine=T("",14,Mint,true);testMessage=T("",14,White);testMessage.TextWrapping=TextWrapping.Wrap;
        Gap(cards,Box(Col(Split(T("Прогрев 15 с   +   замер "+data.BenchSeconds+" с",17,White,true),runTest),confirm,testLine,testMessage)),0,12);
        var hint=T("При появлении CAPTCHA или ошибки нажмите «429 · Пауза» в окне сайта. Страница останется открытой. Продолжайте вручную после проверки.",13,Muted);
        hint.TextWrapping=TextWrapping.Wrap;
        if(!baselineMode)Gap(cards,Box(hint),0,8);Gap(cards,Btn("История измерений",()=>Navigate("История")),5);RefreshGameTest();
    }
}
