using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;

partial class Orbit {
    sealed class Pressure {
        int high,ok;
        public bool Active {get;private set;}
        public void BreakSeries(){high=ok=0;}
        public bool Push(double cpu,long free,int cpuLimit,int reserve){
            bool prior=Active;
            if(!(cpu>=0&&cpu<=100)||free<0){BreakSeries();return false;}
            bool overload=cpu>=cpuLimit||free<reserve*1024L;
            bool recovered=cpu>=0&&cpu<cpuLimit-4&&free>=reserve*1024L+256;
            high=overload?high+1:0;ok=recovered?ok+1:0;
            if(high>=3)Active=true;
            if(ok>=3)Active=false;
            return prior!=Active;
        }
    }
    readonly Pressure pressure=new Pressure();
    readonly Queue<PointSample> livePoints=new Queue<PointSample>();
    long lastPush=long.MinValue;
    Stopwatch elapsed=Stopwatch.StartNew();
    Border warningBar;
    TextBlock warning,miniLoad,miniPlayer,miniStatus;
    Ui mini;
    StackPanel livePlot;
    void AttachWarning(DockPanel main){
        warning=T("",13,"#FFD2A0",true);
        warningBar=Box(warning,"#433222",9,8);
        warningBar.Visibility=Visibility.Collapsed;
        warningBar.Margin=new Thickness(0,8,0,0);
        Put(main,warningBar,Dock.Top);
    }
    void Pulse(){
        UpdateCapacity();
        double t=elapsed.Elapsed.TotalSeconds;
        bool fresh=meter.SystemFresh;
        if(!fresh)pressure.BreakSeries();
        if(lastPush!=meter.SampleStamp){
            lastPush=meter.SampleStamp;
            if(fresh&&meter.PlayerCpuReady)
                livePoints.Enqueue(new PointSample{seconds=t,systemCPU=meter.Cpu,playerCPU=meter.PlayerCpu,playerMB=meter.UsedMB,freeMB=meter.FreeMB,
                    privateResidentMB=resources!=null&&resources.Complete?resources.Game.Private:null});
            while(livePoints.Count>0&&t-livePoints.Peek().seconds>60.5)livePoints.Dequeue();
            if(fresh&&pressure.Push(meter.Cpu,meter.FreeMB,data.CpuLimit,data.ReserveGB)){
                string msg=pressure.Active?"Высокая нагрузка. Новые запуски на паузе.":"Нагрузка снизилась. Можно продолжить.";
                Log(msg);
            }
            if(tab=="Нагрузка"&&livePlot!=null&&WindowState!=WindowState.Minimized)GraphNow();
        }
        warningBar.Visibility=pressure.Active||meter.Pool.Alert?Visibility.Visible:Visibility.Collapsed;
        warning.Text=fresh?"Пауза новых запусков   ·   CPU "+meter.Cpu.ToString("0")+"%   ·   Свободно "+GB(meter.FreeMB)+"   ·   Ждём 3 стабильных замера":"Пауза новых запусков   ·   Ждём свежих данных CPU и ОЗУ";
        if(pressure.Active&&fresh&&meter.PlayerCpuReady&&seen.Count>0&&meter.Cpu>=data.CpuLimit&&meter.Cpu-meter.PlayerCpu>meter.PlayerCpu)
            warning.Text="Новые запуски на паузе   ·   Player "+meter.PlayerCpu.ToString("0.0")+"% CPU   ·   вне Player ≈ "+(meter.Cpu-meter.PlayerCpu).ToString("0")+"%   ·   Нагрузка → Диагностика";
        if(!pressure.Active&&meter.Pool.Alert)warning.Text="Фон использует "+meter.Pool.Load.Value.ToString("0")+"% времени пула. Выберите «Мягкий» или больше ЛП.";
        if(idleDue>0&&warningBar.Visibility!=Visibility.Visible){
            warningBar.Visibility=Visibility.Visible;
            warning.Text="АФК   ·   Окон для проверки   "+idleDue+"      Мультизапуск → Напоминания";
        }
        if(mini==null)return;
        miniLoad.Text="CPU "+(fresh?meter.Cpu.ToString("0")+"%":"…")+"   ·   Своб. "+(meter.FreeMB>=0?GB(meter.FreeMB):"…");
        miniPlayer.Text="Player   "+seen.Count+"   ·   "+(fresh&&meter.PlayerCpuReady?meter.PlayerCpu.ToString("0.0")+"%":"…")+" CPU   ·   "+(resources!=null&&resources.Complete&&resources.Game.Private.HasValue?ShortGB(resources.Game.Private):"WS "+GB(meter.UsedMB));
        miniStatus.Foreground=B(pressure.Active?"#FFB579":Mint);
        miniStatus.Text=pressure.Active?"Нагрузка высокая   ·   запуск на паузе":idleDue>0?"АФК   ·   Окон для проверки   "+idleDue:pausedByUser?"Пауза входа":sampling!=null?"Идёт замер   ·   "+sampling.Elapsed.TotalSeconds.ToString("0")+" с":queueRunning||busy?"Идёт запуск":"Обновление каждые 2 секунды";
    }
    string HoldLaunch(int open,bool web,bool automatic=false){
        if(pausedByUser||playerDialogOpen)return "Запуск на паузе";
        if(comparison!=null)return "Идёт сравнение фона";
        if(LaunchBusy)return flight.Unclear?"Проверьте предыдущий запуск":"Ждём предыдущее окно Player";
        if(!goodSnapshot&&!testingMode)return "Обновляем список окон Player";
        bool group=!web&&plan!=null&&plan.GroupRun;
        bool permitted=group?ReadyForPartyStep(plan):Players.LaunchAllowed(goodSnapshot,seen.Count);
        if(!web&&!Isolated&&(!permitted||resources==null||!resources.Complete||resources.Idle.Count>0))
            return "Player уже работает или проверка не завершена. Текущая игра сохранена.";
        if(web&&webLife.Draining>0&&(data.LowRam||open+webLife.Draining>=data.WebSlots()))
            return webLife.TimedOut(WebLifetime.Now)?"WebView2 занят. Проверьте раздел «Нагрузка»":"Закрываем предыдущую страницу";
        // This is the count of clients outside the exact, already confirmed cohort.
        int other=group&&permitted?seen.Count-plan.Index:seen.Count;
        string hold=meter.Hold(data,open,other,web);
        if(hold!="")return hold;
        if(pressure.Active)return "Ждём 3 стабильных замера";
        if(automatic){
            if(meter.Pool.Alert)return "Пул фона перегружен";
            string reserve=launches.Hold(data.ReserveGB,elapsed.Elapsed.TotalSeconds);
            if(reserve!="")return reserve;
        }
        return "";
    }
    void GraphNow(){
        livePlot.Children.Clear();
        if(livePoints.Count<2){Gap(livePlot,T("Собираем первые измерения…",13,Muted),12,12);return;}
        livePlot.Children.Add(Plot(livePoints.ToList(),false));
    }
    void LiveCard(){
        livePlot=new StackPanel();
        var key=Row(T("За минуту",14,White,true),T("●  CPU компьютера",13,"#B9A6FF"),T("●  CPU Player",13,Mint));
        Gap(cards,Box(Col(Split(key,Btn("Мини-окно",MiniMonitor)),livePlot)),0,10);
        GraphNow();
    }
    void MiniMonitor(){
        if(mini!=null){if(!Headless)mini.Activate();return;}
        mini=new Ui{Title="Orbit   /   Монитор",Width=345,Height=205,Topmost=!Headless,ShowInTaskbar=!Headless,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual};
        if(!Headless){
            var a=SystemParameters.WorkArea;
            mini.Left=Math.Max(a.Left,a.Right-365);mini.Top=a.Top+22;
        }
        miniLoad=T("",18,White,true);miniPlayer=T("",14,White);miniStatus=T("",13,Mint);
        mini.Content=Box(Col(miniLoad,miniPlayer,miniStatus,Row(Btn("Развернуть",()=>mini.Close(),"#7057EE"),Btn("Клиенты",delegate{Navigate("Клиенты");mini.Close();}))),PanelBg,16,0);
        mini.Closed+=delegate{mini=null;miniLoad=miniPlayer=miniStatus=null;if(!Headless&&IsVisible){WindowState=WindowState.Normal;Activate();}};
        Pulse();mini.Show();if(!Headless)WindowState=WindowState.Minimized;
    }
}
