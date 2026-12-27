using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Orbit {
    enum PlayWindowState { Unknown, Visible, Foreground, Background, Minimized }
    struct PlayReading {
        public PlayWindowState State;
        public long MemoryMB;
        public long? PrivateMB,CommitMB;
        public double Cpu;
        public string MainMemory {get{return (PrivateMB.HasValue?"ОЗУ  ":"WS  ")+GB(PrivateMB??MemoryMB);}}
        public string MemoryHint {get{return "Частная ОЗУ   "+SizeMB(PrivateMB)+"\nРабочий набор   "+SizeMB(MemoryMB)+
            "\nЧастные выделения   "+SizeMB(CommitMB)+"\nЭто разные показатели. Складывать их не нужно.";}}
    }
    sealed class PlayTile {
        public Border Frame;
        public TextBlock State,Cpu,Memory;
        public bool Pinned;
        public Button Pin;
    }
    UniformGrid playGrid;
    readonly Dictionary<string,PlayTile> playTiles=new Dictionary<string,PlayTile>();
    Dictionary<string,PlayReading> playReadings=new Dictionary<string,PlayReading>();
    Dictionary<string,Profile> playDemoProfiles;
    bool showPlayHelp;
    Action redrawDemo;

    // UpdatePlayers owns the Process objects. Retain only values from its current sample.
    void RefreshPlayView(Process[] wins){
        if(testingMode||closedApp)return;
        playReadings.Clear();
        int front=wins.Length==0?0:LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
        bool gameInFront=front!=0&&seen.ContainsValue(front);
        foreach(var p in wins){
            try{
                string key=WindowKey(p);
                var handle=p.MainWindowHandle;
                var state=handle==IntPtr.Zero?PlayWindowState.Unknown:
                    LoadMeter.IsIconic(handle)?PlayWindowState.Minimized:
                    p.Id==front?PlayWindowState.Foreground:
                    gameInFront?PlayWindowState.Background:PlayWindowState.Visible;
                var r=new PlayReading{State=state,Cpu=meter.CpuFor(key)};
                ResourceRead.Bytes bytes;
                if(resources!=null&&resources.Complete&&resources.Stamp==meter.SampleStamp&&resources.TryGame(key,out bytes)){
                    r.MemoryMB=bytes.Resident/1048576;
                    r.CommitMB=bytes.Commit/1048576;
                    if(bytes.KnownPrivate)r.PrivateMB=bytes.Private/1048576;
                }else r.MemoryMB=p.WorkingSet64/1048576;
                playReadings[key]=r;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        if(tab=="В игре")UpdatePlayTiles();
    }
    void UpdatePlayTiles(){
        foreach(var pair in playTiles){
            var tile=pair.Value;
            PlayReading sample;
            bool ready=playReadings.TryGetValue(pair.Key,out sample);
            bool front=sample.State==PlayWindowState.Foreground;
            tile.State.Text=front?"●  В фокусе":sample.State==PlayWindowState.Minimized?"Свёрнуто":
                sample.State==PlayWindowState.Background?"В фоне":sample.State==PlayWindowState.Visible?"Открыто":"—";
            if(!Isolated&&!MayManage(pair.Key))tile.State.Text="Наблюдение";
            tile.State.Foreground=B(front?Mint:sample.State==PlayWindowState.Minimized?Muted:"#C2B6FA");
            tile.Frame.Background=B(front?"#152524":tile.Pinned?"#201E30":PanelBg);
            tile.Frame.BorderBrush=B(front?"#357868":tile.Pinned?"#7963B1":"#2A2D3A");
            tile.Cpu.Text="CPU  "+(ready&&sample.Cpu>=0?sample.Cpu.ToString("0.0")+"%":"—");
            tile.Memory.Text=ready?sample.MainMemory:"ОЗУ  —";
            tile.Memory.ToolTip=ready?sample.MemoryHint:null;
            string detail;
            tile.State.ToolTip=meter.Details.TryGetValue(pair.Key,out detail)?detail:null;
        }
    }
    void ResizePlayView(){
        if(tab!="В игре"||playGrid==null)return;
        double width=playGrid.ActualWidth>0?playGrid.ActualWidth-8:scroll.ViewportWidth;
        if(width<=0)width=ActualWidth-276;
        playGrid.Columns=width>=900&&playTiles.Count>1?2:1;
    }
    static Button PlayButton(string label,Action action,string bg=Line,string fg=White){
        var b=Btn(label,action,bg,fg);
        b.FontSize=13;b.Padding=new Thickness(10,6,10,6);b.MinHeight=32;
        return b;
    }
    bool CanChangePlayView(){
        if(testingMode)return false;
        if(sampling==null&&comparison==null)return true;
        notice.Text="Завершите замер перед изменением игрового режима.";
        return false;
    }
    Button MinimizedOption(bool cpu){
        bool on=cpu?data.EfficientBackground:data.QuietBackgroundTimers;
        int available=cpu?EfficiencySets.Count:0;
        string label=cpu?"Эко-ядра"+(available>0?"   ·   "+available:""):"Фоновые таймеры";
        var b=PlayButton((on?"✓  ":"")+label,delegate{
            if(!CanChangePlayView())return;
            var next=data.CopyProfiles();
            if(cpu)next.EfficientBackground=!on;else next.QuietBackgroundTimers=!on;
            Storage.Save(next);
            data.EfficientBackground=next.EfficientBackground;data.QuietBackgroundTimers=next.QuietBackgroundTimers;
            if(cpu)efficientGuard.Reset();
            UpdatePlayers();Draw();
            notice.Text="Настройка сохранена для свёрнутых окон с разрешённым управлением.";
        },on?"#21423D":Line,on?Mint:White);
        b.IsEnabled=!cpu||available>=2||on;
        b.ToolTip=cpu?(available>=2?"В мягком режиме Windows предпочитает энергоэффективные ядра. При перегрузке Orbit снимает предпочтение.":
            "Сейчас Windows не сообщает о доступных энергоэффективных ядрах. Используется обычное планирование."):
            "Разрешить Windows реже будить свёрнутую игру. Если появились задержки в фоне, отключите этот пункт.";
        AutomationProperties.SetName(b,label+(on?", включено":", выключено"));
        return b;
    }
    void PlayControls(){
        var toggle=PlayButton(playMode?"Выключить режим":"Экономный фон",
            delegate{if(CanChangePlayView())SetPlayMode(!playMode,0);},playMode?"#1D433D":"#6952DF",playMode?Mint:White);
        toggle.ToolTip="Мягкий режим до выхода из Orbit. Только для окон с разрешённым управлением.";
        var tune=LabelButton(showPlayHelp?"\uE70E":"\uE70D","Настроить фон",delegate{
            showPlayHelp=!showPlayHelp;if(showPlayHelp)scroll.ScrollToTop();Draw();
        },showPlayHelp?"#423760":Line,showPlayHelp?"#E2DAFF":White);
        tune.Padding=new Thickness(10,6,10,6);tune.MinHeight=32;
        var automatic=PlayButton(singleFocus?"✓  Автосворачивание":"Автосворачивание",delegate{
            if(!CanChangePlayView())return;
            singleFocus=!singleFocus;Draw();
        },singleFocus?"#1D433D":Line,singleFocus?Mint:White);
        automatic.ToolTip="При переходе к игре свернуть остальные разрешённые окна, кроме закреплённого. Действует до выхода из Orbit.";
        var test=PlayButton("Замер",MeasureCurrent);
        test.ToolTip="Измерить нагрузку в игре";
        var settings=IconButton("\uE713","Настройки нагрузки",Settings,Line,Muted);
        Put(tools,Row(test,settings),Dock.Right);
        tools.Children.Add(Row(toggle,tune,automatic));

        if(!showPlayHelp)return;
        var modes=Row();
        foreach(int n in new[]{0,6,4,2}){
            if(n>=Environment.ProcessorCount||n>0&&Environment.ProcessorCount>64)continue;
            bool selected=playMode&&playBudget==n;
            var label=n==0?"Мягкий":n+" ЛП";
            var button=PlayButton(label,delegate{if(CanChangePlayView())SetPlayMode(true,n);},
                selected?"#483A76":Line,selected?"#E8E2FF":White);
            button.ToolTip=n==0?"Пониженный приоритет без ограничения числа процессоров":
                "Общий пул для фона из "+n+" логических процессоров. Возможны рывки.";
            AutomationProperties.SetName(button,"Режим фона, "+label+(selected?", выбран":""));
            button.Margin=new Thickness(4,0,0,0);modes.Children.Add(button);
        }
        var lead=PlayButton(singleFocus&&playMode&&playBudget==0?"✓ Одна активная игра":"Одна активная игра",delegate{
            if(!CanChangePlayView())return;
            singleFocus=true;SetPlayMode(true,0);
            notice.Text="Перейдите в нужное окно Player. Остальные разрешённые окна свернутся, кроме закреплённого.";
        },"#393156","#E3DBFF");
        lead.ToolTip="Включить мягкий режим и сворачивать остальные окна при переходе в игру";
        var body=new StackPanel();
        Gap(body,Split(Row(T("Режим фона",14,White,true),modes),lead),0,10);
        var hint=Wrapped("Активное и закреплённое окна остаются без ограничений. Экономия включается через 4 с после сворачивания или 8 с в фоне. Окна с замком работают только в режиме наблюдения.");
        hint.LineHeight=19;Gap(body,hint,0,10);
        var buttons=Row(MinimizedOption(true),MinimizedOption(false));
        Gap(body,Split(T("Для свёрнутых окон",14,White,true),buttons),0,8);
        var details=Wrapped("Мягкий режим оставляет выбор ядер Windows. При перегрузке Orbit снимает предпочтение эко-ядер. ЛП задаёт жёсткий общий лимит для фона и может вызвать рывки.",12);
        details.LineHeight=18;body.Children.Add(details);
        Gap(cards,Framed(body,"#1C1B29",14,12,"#37314C"),0,12);
    }
    Border PlayWindowTile(string key,int id){
        Profile profile=null;
        string profileKey;
        if(playDemoProfiles!=null)playDemoProfiles.TryGetValue(key,out profile);
        else if(labels.TryGetValue(key,out profileKey))profile=data.Profiles.FirstOrDefault(x=>x.Key==profileKey);
        bool pinned=key==primaryKey&&playMode;
        string label=profile==null?"Player  "+id:"@"+profile.Name;
        string identity=profile==null?label:label+"  ·  PID "+id;
        var name=T(label,15,White,true);name.ToolTip=identity;name.TextWrapping=TextWrapping.Wrap;
        var tile=new PlayTile{Pinned=pinned,State=T("—",12,Muted,true),Cpu=T("",12,Muted),Memory=T("",12,Muted)};
        var gpu=T("3D   —",12,"#BCACFF");
        gpu.ToolTip="Максимальная загрузка 3D-движка процесса";
        gpuRows[key]=gpu;
        var metrics=new WrapPanel();
        tile.Cpu.MinWidth=60;tile.Memory.MinWidth=64;
        tile.Cpu.Margin=tile.Memory.Margin=new Thickness(0,0,7,0);
        metrics.Children.Add(tile.Cpu);metrics.Children.Add(tile.Memory);metrics.Children.Add(gpu);
        var headline=new Grid();
        headline.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        headline.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        tile.State.Margin=new Thickness(6,0,0,0);Grid.SetColumn(tile.State,1);
        headline.Children.Add(name);headline.Children.Add(tile.State);
        var inner=new DockPanel();
        FrameworkElement avatar=profile==null?(FrameworkElement)Box(Icon("\uE7F4",18,"#B9B2D6"),"#2C293D",0,10):Avatar(profile,34);
        avatar.Width=avatar.Height=34;avatar.Margin=new Thickness(0,0,10,0);
        avatar.VerticalAlignment=VerticalAlignment.Center;Put(inner,avatar,Dock.Left);
        tile.Pin=IconButton(pinned?"\uE77A":"\uE718",(pinned?"Открепить ":"Закрепить ")+identity,delegate{
            if(!CanChangePlayView())return;
            bool focused=tile.Pin.IsKeyboardFocused;
            TogglePrimary(key);
            PlayTile next;
            if(focused&&playTiles.TryGetValue(key,out next))next.Pin.Focus();
        },pinned?"#4B3E70":"Transparent",pinned?"#F2E9FF":Muted);
        tile.Pin.Width=tile.Pin.Height=32;tile.Pin.Padding=new Thickness(4);
        tile.Pin.ToolTip=pinned?"Открепить "+identity:
            (playMode?"Закрепить ":"Включить мягкий режим и закрепить ")+identity;
        var focus=PlayButton("На экран",delegate{if(!testingMode)WithPlayer(id,key,FocusGame);});
        focus.Width=78;focus.Padding=new Thickness(6,5,6,5);focus.ToolTip="Перейти к окну "+identity;
        AutomationProperties.SetName(focus,"На экран, "+identity);
        var size=IconButton("\uE740","Размер области игры   ·   "+identity,()=>PlayerSizeDialog(key,id),"Transparent",Muted);
        size.Width=size.Height=30;size.Padding=new Thickness(3);
        bool control=MayManage(key)||playDemoProfiles!=null;
        size.IsEnabled=control;tile.Pin.IsEnabled=control;
        size.ToolTip=control?"Уменьшить область игры или вернуть исходный размер":"Сначала разрешите управление этим окном.";
        var permit=ControlButton(key,id,identity);
        var actions=Row(permit,tile.Pin,size,focus);tile.Pin.Margin=size.Margin=new Thickness(1,0,0,0);focus.Margin=new Thickness(4,0,0,0);
        actions.Margin=new Thickness(9,0,0,0);Put(inner,actions,Dock.Right);
        inner.Children.Add(Col(headline,metrics));
        tile.Frame=Framed(inner,PanelBg,10,12);
        tile.Frame.MinHeight=68;tile.Frame.Margin=new Thickness(4);
        AutomationProperties.SetName(tile.Frame,identity+(pinned?", закреплено":""));
        playTiles[key]=tile;
        return tile.Frame;
    }
    void PlayView(){
        playTiles.Clear();playGrid=null;
        title.Text="Окна Player";title.ToolTip=title.Text;
        sub.Text=playMode?"Режим включён до выхода из Orbit   ·   "+(playBudget==0?"Мягкий фон":"Фон на "+playBudget+" ЛП"):
            (data.Eco?"Экономия для свёрнутых окон   ·   Замок защищает окно от изменений":"Замок защищает окно от изменений");
        PlayControls();
        gameResources=Wrapped("",14,Mint);gameResources.FontWeight=FontWeights.SemiBold;
        gameResources.ToolTip="Общая загрузка Player. Показатель 3D — наибольшая сумма по одному движку.";
        liveResources=Wrapped("",12,Muted);
        ShowResourceText();
        compareButton=PlayButton(comparison!=null?"Остановить":"Сравнить фон",OfferTrial,comparison!=null?"#603F47":"#393553");
        compareButton.IsEnabled=comparison!=null||TrialCount(seen.Count)&&!testingMode&&seen.Keys.All(key=>MayManage(key));
        compareButton.ToolTip="Сравнить фон для одного или двух разрешённых окон одной игры. Подождите 15 секунд после подтверждения подключения в Orbit.";
        var actions=Row();
        if(lastComparison!="")actions.Children.Add(PlayButton("CSV",SaveTrialCopy));
        if(groupTrial!=null||comparison==null&&GroupTrialCount(seen.Count))GroupTrialActions(actions);
        else if(comparison!=null||TrialCount(seen.Count))actions.Children.Add(compareButton);
        if(comparisonSummary!="")Gap(cards,Framed(Wrapped(comparisonSummary,13,"#DAD3FE"),"#211F32",14,12,"#393357"),0,12);
        if(seen.Count>0)actions.Children.Add(IconButton("\uE80A","Расположить окна",delegate{if(!testingMode)LayoutDialog();},Line,White));
        foreach(FrameworkElement item in actions.Children)item.Margin=new Thickness(8,0,0,0);
        if(seen.Count==0){
            if(actions.Children.Count>0){actions.HorizontalAlignment=HorizontalAlignment.Right;Gap(cards,actions,0,10);}
            NoPlayerWindows(true);
        }else{
            Gap(cards,Split(Col(gameResources,liveResources),actions),0,13);
            var grid=new UniformGrid{Margin=new Thickness(-4)};
            playGrid=grid;
            foreach(var pair in seen.OrderBy(x=>x.Value))grid.Children.Add(PlayWindowTile(pair.Key,pair.Value));
            grid.SizeChanged+=delegate{ResizePlayView();};
            grid.Unloaded+=delegate{if(grid==playGrid){playTiles.Clear();playGrid=null;}};
            cards.Children.Add(grid);ResizePlayView();UpdatePlayTiles();
        }
        RefreshPlayText();
        if(testingMode&&redrawDemo!=null)redrawDemo();
        if(!testingMode)RefreshGameGpu();
    }
    // Only the offline preview uses invented identities. Never send them through UpdatePlayers.
    async Task DemoPlayView(Func<Task> capture){
        if(!testingMode||tab!="В игре"||playDemoProfiles!=null)throw new InvalidOperationException("Откройте «В игре» в тестовом режиме.");
        var previousSeen=seen;var previousReadings=playReadings;
        bool running=timer.IsEnabled,previousMode=playMode;
        string previousKey=primaryKey,previousNotice=notice.Text,previousCount=topWindows.Text,previousCPU=topCPU.Text;
        int previousBudget=playBudget;
        timer.Stop();
        try{
            seen=new Dictionary<string,int>();playReadings=new Dictionary<string,PlayReading>();
            playDemoProfiles=new Dictionary<string,Profile>();
            var names=new[]{"LunarFox","Mango_02","NovaRunner","CobaltSky","Mooncake_5","PixelRider","KiteNine","MintSprout","ArcticFinch","RiverBlue"};
            var cpu=new[]{11.8,4.2,2.1,1.3,1.4,1.1,0.8,0.9,0.7,1.2};
            var mb=new[]{1520,1254,1100,1182,952,863,907,840,972,935};
            var gpu=new[]{32.4,14.2,7.6,4.3,2.2,1.9,1.3,1.5,0.8,1.2};
            for(int i=0;i<names.Length;i++){
                string key="DemoPlayer#"+i;
                seen[key]=81001+i;
                playDemoProfiles[key]=new Profile{Name=names[i]};
                playReadings[key]=new PlayReading{Cpu=cpu[i],MemoryMB=mb[i]+486,PrivateMB=mb[i],CommitMB=mb[i]+800,
                    State=i==0?PlayWindowState.Foreground:i<4?PlayWindowState.Background:PlayWindowState.Minimized};
            }
            playMode=true;playBudget=0;primaryKey="DemoPlayer#1";
            topCPU.Text="42%";topWindows.Text=seen.Count.ToString();notice.Text="";
            Draw();
            Action display=delegate{
                liveResources.Text="Частная ОЗУ   "+GB(mb.Sum())+"    ·    Без окна   0    ·    Эко-ядра   ·   окон 6";
                gameResources.Text="CPU Player   "+cpu.Sum().ToString("0.0")+"%      /      Рабочий набор   "+GB(mb.Sum()+names.Length*486)+"      /      3D сумма   "+gpu.Max().ToString("0.0")+"%";
                for(int i=0;i<names.Length;i++)gpuRows["DemoPlayer#"+i].Text="3D   "+gpu[i].ToString("0.0")+"%";
            };
            redrawDemo=display;display();
            await capture();
        }finally{
            redrawDemo=null;seen=previousSeen;playReadings=previousReadings;playDemoProfiles=null;
            primaryKey=previousKey;playMode=previousMode;playBudget=previousBudget;
            topWindows.Text=previousCount;topCPU.Text=previousCPU;notice.Text=previousNotice;
            if(running)timer.Start();
            Draw();
        }
    }
}
