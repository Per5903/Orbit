using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Windows.Media;

partial class Orbit {
    LoadMeter meter=new LoadMeter();
    TextBlock cpuNow=T("",24,White,true),ramNow=T("",24,White,true),playerNow=T("",24,Mint,true),
        cpuInfo=T("",13,Muted),ramInfo=T("",13,Muted),playerInfo=T("",13,Muted),
        extraInfo=T("",14,White,true),queueInfo=T("",14,Mint,true);
    Dictionary<string,TextBlock> details=new Dictionary<string,TextBlock>();
    Button ecoButton,autoButton;
    StackPanel memoryPlot;
    PointSample plottedMemory;
    FrameworkElement chartPair;
    Border awaitingCharts;
    TextBlock recentText;
    bool singleFocus;
    void AutoFocusPlayer(Process[] wins){
        if(!singleFocus||testingMode||comparison!=null||wins.Length<2||playerDialogOpen||pausedByUser||flight.Active)return;
        var front=LoadMeter.GetForegroundWindow();
        if(front==IntPtr.Zero||!wins.Any(p=>p.MainWindowHandle==front&&MayManage(p,WindowKey(p))))return;
        foreach(var p in wins){
            var h=p.MainWindowHandle;
            if(front!=LoadMeter.GetForegroundWindow())return;
            string key=WindowKey(p);
            if(h!=front&&(!playMode||key!=primaryKey)&&!LoadMeter.IsIconic(h)&&
               (key!=returnKey||elapsed.Elapsed.TotalSeconds>returnGrace)&&MayManage(p,key)&&
               front==LoadMeter.GetForegroundWindow())LoadMeter.Minimize(p);
        }
    }
    static string GB(long mb){return mb<0?"—":(mb/1024.0).ToString("0.0")+" ГиБ";}
    void RefreshMeter(){
        cpuNow.Text=!meter.SystemFresh?"…":meter.Cpu.ToString("0")+"%";
        cpuNow.Foreground=B(meter.SystemFresh&&meter.Cpu>=data.CpuLimit?"#FFB182":White);
        ramNow.Text=meter.SystemFresh?GB(meter.FreeMB):"…";
        ramNow.Foreground=B(meter.SystemFresh&&meter.FreeMB<data.ReserveGB*1024?"#FFB182":White);
        ShowResourceText();
        foreach(var pair in details)pair.Value.Text=meter.Details.ContainsKey(pair.Key)?meter.Details[pair.Key]:"—";
        if(tab!="Нагрузка"||chartPair==null)return;
        playerNow.Text=seen.Count.ToString();
        cpuInfo.Text="Player   "+(meter.PlayerCpuReady?meter.PlayerCpu.ToString("0.0")+"%":"…");
        if(meter.SystemFresh&&meter.PlayerCpuReady&&seen.Count>0&&meter.Cpu>=meter.PlayerCpu){
            cpuInfo.Text+="   ·   прочее ≈ "+(meter.Cpu-meter.PlayerCpu).ToString("0")+"%";
            cpuInfo.ToolTip="Прочее — разность CPU компьютера и видимых процессов Player, включая свёрнутые окна в составе Player. Подробности в диагностике.";
        }else cpuInfo.ToolTip=null;
        ramInfo.Text="Всего   "+GB(meter.TotalMB);
        playerInfo.Text=resources!=null&&resources.Complete&&resources.Game.Private.HasValue?"Частная ОЗУ   "+ShortGB(resources.Game.Private):
            "Рабочий набор   "+(meter.RamReady?GB(meter.UsedMB):"—");
        if(recentText!=null)recentText.Text=meter.Recent();
        extraInfo.Text=String.IsNullOrEmpty(data.Extras)?"Наблюдение не настроено":data.Extras+"    /    "+meter.ExtrasText();
        extraInfo.ToolTip=extraInfo.Text;
        var hold=HoldLaunch(sessions.Count,true);
        queueInfo.Text=(hold==""?"Можно открыть страницу":hold)+"    ·    Сайты "+sessions.Count+" / "+data.WebSlots();
        queueInfo.Foreground=B(hold==""?Mint:"#FFB182");
        if(tab=="Нагрузка"){
            queueInfo.ToolTip=queueInfo.Text;
            RenderMemory();
            UpdateSwitch(ecoButton,data.Eco,"Экономия");
            UpdateSwitch(autoButton,singleFocus,"Автосворачивание");
        }
    }
    void Settings(){
        if(comparison!=null||sampling!=null){Warn("Сначала завершите измерение.");return;}
        var f=new Form(this,"Лимиты нагрузки","При высокой нагрузке Orbit отложит новый запуск. Открытая игра продолжит работать.");
        Gap(f.Body,HardwareSummary(),8,5);
        var web=f.Input("Открытых страниц WebView2  ·  1–10",data.MaxWeb.ToString(),2);
        var reserve=f.Input("Оставлять свободно, ГБ  ·  1–64",data.ReserveGB.ToString(),2);
        var cpu=f.Input("Порог загрузки CPU, %  ·  30–100",data.CpuLimit.ToString(),3);
        var owned=new CheckBox{Content="Управлять подтверждённым запуском из Orbit",Foreground=B(White),IsChecked=data.ManageOwnLaunch};
        Gap(f.Body,owned,14);
        Gap(f.Body,Wrapped("Разрешает экономию ресурсов для новых игр, открытых из карточки в этом сеансе. Для остальных окон нужен замок на вкладке «В игре».",12),6);
        int logical=Environment.ProcessorCount;
        int validCount=data.SharedCpu>=2&&data.SharedCpu<logical&&logical<=64?data.SharedCpu:0;
        var cores=f.Input("Процессоры для фона  ·  0 = без ограничения",validCount.ToString(),2);
        cores.IsEnabled=logical>=3&&logical<=64;
        var names=f.Input("Наблюдение за процессами  ·  до 5 имён через запятую",data.Extras,300);
        Gap(f.Body,Wrapped("Укажите только имена процессов без путей. Orbit покажет их общую нагрузку в отчёте.",12),6);
        if(f.Run(delegate{
            int v,r,c,coresCount;
            if(!int.TryParse(cores.Text,out coresCount)||coresCount<0||coresCount>=Environment.ProcessorCount||coresCount==1){
                f.Warn("Укажите 0 или от 2 до "+(Environment.ProcessorCount-1)+".");return false;
            }
            if(!int.TryParse(web.Text,out v)||v<1||v>10||
               !int.TryParse(reserve.Text,out r)||r<1||r>64||r*1024>=meter.TotalMB||
               !int.TryParse(cpu.Text,out c)||c<30||c>100){
                f.Warn("Проверьте диапазоны. Запас памяти должен быть меньше объёма ОЗУ.");return false;
            }
            var parsed=LoadMeter.ParseNames(names.Text);
            if(names.Text.Split(',').Count(x=>x.Trim()!="")!=parsed.Length){f.Warn("Укажите до 5 разных имён процессов без пути. Player уже учитывается.");return false;}
            var next=data.CopyProfiles();
            next.MaxWeb=v;next.ReserveGB=r;next.CpuLimit=c;next.SharedCpu=coresCount;next.Extras=String.Join(", ",parsed);
            next.ManageOwnLaunch=owned.IsChecked==true;
            Storage.Save(next);
            if(data.SharedCpu!=next.SharedCpu||data.ManageOwnLaunch!=next.ManageOwnLaunch)meter.Restore();
            data.MaxWeb=v;data.ReserveGB=r;data.CpuLimit=c;data.SharedCpu=coresCount;data.Extras=next.Extras;
            data.ManageOwnLaunch=next.ManageOwnLaunch;
            return true;
        })){UpdatePlayers();Draw();}
    }
    void MinimizeExcept(string keep){
        if(testingMode)return;
        if(keep!=""&&!MayManage(keep)){Warn("Это окно защищено. Остальные окна не изменены.");return;}
        if(sampling!=null||comparison!=null||playerDialogOpen){Warn("Завершите замер или проверьте сообщение Player.");return;}
        int count=0;
        foreach(var p in Players.Windows()){
            using(p)try{
                string key=WindowKey(p);
                if(key!=keep&&(!playMode||key!=primaryKey)&&!PlayerDialog(p)&&!LoadMeter.IsIconic(p.MainWindowHandle)&&
                   MayManage(p,key)){LoadMeter.Minimize(p);count++;}
            }catch{}
        }
        notice.Text="Отправлено на сворачивание   "+count+". Защищённые окна оставлены без изменений.";
    }
    static void UpdateSwitch(Button button,bool active,string label){
        if(button==null||object.Equals(button.Tag,active))return;
        button.Tag=active;
        var knob=Box(null,active?Mint:Muted,0,6);
        knob.Width=knob.Height=12;
        knob.HorizontalAlignment=active?HorizontalAlignment.Right:HorizontalAlignment.Left;
        var track=Box(knob,active?"#33655F":"#464956",3,9);
        track.Width=30;
        button.Padding=new Thickness(9,7,9,7);
        button.Background=B(active?"#203C39":Line);
        button.Content=Row(track,T(label,13,active?Mint:White,true));
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        System.Windows.Automation.AutomationProperties.SetItemStatus(button,active?"Включено":"Выключено");
    }
    void RenderMemory(){
        if(memoryPlot==null)return;
        bool ready=livePoints.Count>=2;
        chartPair.Visibility=ready?Visibility.Visible:Visibility.Hidden;
        awaitingCharts.Visibility=ready?Visibility.Collapsed:Visibility.Visible;
        recentText.Visibility=ready?Visibility.Visible:Visibility.Hidden;
        if(!ready){memoryPlot.Children.Clear();plottedMemory=null;return;}
        var lastSample=livePoints.Last();
        if(memoryPlot.Children.Count!=0&&lastSample==plottedMemory)return;
        plottedMemory=lastSample;
        memoryPlot.Children.Clear();

        memoryPlot.Children.Add(Plot(livePoints.ToList(),true));
    }
    static Border MonitorPlot(UIElement legend,StackPanel graph){
        var field=Box(graph,"#13151F",0,8);
        field.Padding=new Thickness(8,3,8,3);field.Height=100;
        graph.VerticalAlignment=VerticalAlignment.Center;
        var box=Framed(Col(legend,field),PanelBg,12);
        box.Margin=new Thickness(5,0,5,0);
        return box;
    }
    void MonitorReadings(){
        cpuNow=T("",23,White,true);ramNow=T("",23,White,true);playerNow=T("",23,Mint,true);
        cpuInfo=T("",13,Muted);ramInfo=T("",13,Muted);playerInfo=T("",13,Muted);
        var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        Action<string,string,TextBlock,TextBlock> metric=(name,glyph,number,detail)=>{
            var label=Row(Icon(glyph,14,Accent),T(name,13,Muted,true));
            var frame=Box(Col(label,number,detail),"Transparent",0,0);
            frame.Padding=new Thickness(18,0,8,0);
            if(stats.Children.Count!=0){frame.BorderThickness=new Thickness(1,0,0,0);frame.BorderBrush=B("#313442");}
            stats.Children.Add(frame);
        };
        metric("Процессор","\uE9D9",cpuNow,cpuInfo);
        metric("Свободно ОЗУ","\uE964",ramNow,ramInfo);
        metric("Окна Player","\uE7F4",playerNow,playerInfo);
        var strip=Framed(stats,PanelBg,0);strip.Padding=new Thickness(0,12,0,12);
        Gap(cards,strip,0,10);

        var charts=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(-5,0,-5,0)};
        livePlot=new StackPanel();memoryPlot=new StackPanel();
        charts.Children.Add(MonitorPlot(Split(T("CPU",14,White,true),Row(T("●  ПК",12,Accent),T("●  Player",12,Mint))),livePlot));
        charts.Children.Add(MonitorPlot(Split(T("Рабочий набор Player",14,White,true),T("●  ГиБ",12,"#FFB579")),memoryPlot));
        var plotArea=new Grid();
        chartPair=charts;
        var hint=Row(Icon("\uE9D9",18,Accent),T("Графики CPU и ОЗУ появятся после второго замера.",13,Muted));
        hint.HorizontalAlignment=HorizontalAlignment.Center;
        awaitingCharts=Framed(hint);
        plotArea.Children.Add(charts);plotArea.Children.Add(awaitingCharts);
        cards.Children.Add(plotArea);
        GraphNow();
        recentText=T(meter.Recent(),13,Muted);
        Gap(cards,recentText,9,13);
    }
    void ShowStats(){
        sub.Text="Каждые 2 с     ·     Порог CPU "+data.CpuLimit+"%     ·     Резерв ОЗУ "+data.ReserveGB+" ГиБ";
        extraInfo=T("",14,White,true);queueInfo=T("",13,Mint,true);
        var diagnose=LabelButton("\uE9F9","Диагностика",Diagnostics,"#6952DF");
        diagnose.ToolTip="Что нагружает ПК   ·   Снимок процессов за 5 секунд";
        var limits=IconButton("\uE713","Изменить пороги CPU, ОЗУ и число страниц",Settings,Line,White,16);
        var miniView=IconButton("\uE8A7","Мини-окно   ·   Ctrl + M",MiniMonitor,Line,White,16);
        Put(tools,Row(miniView,limits,diagnose),Dock.Right);
        tools.Children.Add(queueInfo);
        MonitorReadings();

        ecoButton=Btn("",delegate{
            if(comparison!=null||sampling!=null){Warn("Сначала завершите измерение.");return;}
            var next=data.CopyProfiles();next.Eco=!data.Eco;
            Storage.Save(next);data.Eco=next.Eco;
            if(!data.Eco&&!playMode)restorePending=!meter.Restore();
            UpdatePlayers();Draw();
            if(playMode)notice.Text="До отключения игрового режима действуют настройки раздела «В игре».";
        });
        ecoButton.ToolTip="Orbit запрашивает у Windows пониженный приоритет CPU и памяти и режим EcoQoS. Если доступ закрыт, окно останется просто свёрнутым.";
        autoButton=Btn("",delegate{
            if(comparison!=null||sampling!=null){Warn("Сначала завершите измерение.");return;}
            singleFocus=!singleFocus;UpdatePlayers();Draw();
            notice.Text=singleFocus?"Автосворачивание включено только для разрешённых окон.":"Автосворачивание отключено.";
        });
        autoButton.ToolTip="При переходе к разрешённому окну Player свернуть остальные разрешённые окна, кроме закреплённого.";
        var explanation=Wrapped("Экономия снижает приоритет свёрнутых окон до их восстановления. Автосворачивание оставляет открытым выбранное окно игры. Защищённые окна остаются без изменений.",13);
        if(data.SharedCpu>0)explanation.Text+=" Для фона выделено "+data.SharedCpu+" из "+Environment.ProcessorCount+" логических процессоров при включённой экономии.";
        var actions=Row(Btn("Выбрать главное окно",()=>Navigate("Клиенты")),Btn("Свернуть разрешённые окна",()=>MinimizeExcept("")));
        var background=Col(Split(T("Фоновые клиенты",16,White,true),Row(ecoButton,autoButton)),explanation,actions);
        actions.Margin=new Thickness(0,12,0,0);
        Gap(cards,Box(background),0,12);

        ResourcePanel();MemoryPanel();
        var queue=Split(T("Страницы Roblox",16,White,true),Btn("Свернуть сайты",delegate{foreach(var b in sessions.Values)b.WindowState=WindowState.Minimized;}));
        var note=Wrapped("После входа в игру закройте ненужные страницы сайта, чтобы освободить память. Сохранённые входы останутся на этом ПК.",13);
        Gap(cards,Box(Col(queue,T("Страницы   "+sessions.Count+" / "+data.WebSlots(),13,Mint),note)),0,12);
        var desc=Wrapped("Откройте «Лимиты» и укажите до пяти имён .exe через запятую. В замер и CSV попадут суммарные CPU и ОЗУ без названий. Orbit не управляет этими процессами.",13);
        Gap(cards,Box(Col(T("Другие программы",16,White,true),extraInfo,desc)),0,12);
        RefreshMeter();
    }
}
