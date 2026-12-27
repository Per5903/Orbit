using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Orbit {
    // All game telemetry continues while minimized. The reduced cadence applies only
    // to the slow poll. Focus changes use their own 250 ms path, as before.
    double hiddenAt=-1,previousSelfTrim=-600,savedScroll;
    bool releasedView;
    string releasedTab="";
    internal static int PollPeriod(bool hidden,bool measuring,bool transitioning,bool miniOpen,bool pressureHigh){
        return hidden&&!measuring&&!transitioning&&!miniOpen&&!pressureHigh?4:2;
    }
    void ChangeCadence(bool background){
        var period=TimeSpan.FromSeconds(PollPeriod(background,sampling!=null||comparison!=null,
            plan!=null||busy||LobbyBusy||queueRunning||flight.Pending||sessions.Count!=0||
            restorePending||webLife.Draining!=0||meter.GraceKey!=""||pausedByUser||playerDialogOpen,
            mini!=null,pressure.Active||meter.Pool.Alert));
        if(timer.Interval!=period)timer.Interval=period;
    }
    void ViewStateChanged(){
        if(closedApp||!IsLoaded)return;
        if(WindowState==WindowState.Minimized){
            hiddenAt=elapsed.Elapsed.TotalSeconds;trimmedHidden=false;
            return;
        }
        hiddenAt=-1;
        ChangeCadence(false);
        RequestFlowUpdate();
        if(deferredView||releasedView){
            var name=tab;
            bool remember=releasedView&&name==releasedTab;
            double prior=remember?savedScroll:scroll.VerticalOffset;
            deferredView=false;releasedView=false;Draw();
            if(remember)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(!closedApp&&tab==name&&WindowState!=WindowState.Minimized)scroll.ScrollToVerticalOffset(prior);
            }));
        }
    }
    void CheckHiddenView(){
        if(closedApp)return;
        bool hidden=WindowState==WindowState.Minimized;
        double now=elapsed.Elapsed.TotalSeconds;
        if(hidden&&hiddenAt<0)hiddenAt=now;
        bool quiet=hidden&&now-hiddenAt>=12;
        ChangeCadence(quiet);
        if(!quiet||sampling!=null||comparison!=null||queueRunning||busy||plan!=null||
            flight.Pending||sessions.Count>0||webLife.Draining!=0||playerDialogOpen||!IsEnabled)return;
        if(!releasedView){
            releasedView=true;deferredView=true;
            savedScroll=scroll.VerticalOffset;releasedTab=tab;
            if(skins!=null)skins.ReleaseHidden();
            ClearPage();
        }
        // A single optional trim of Orbit itself is reserved for actual pressure.
        // Never repeat on a timer, and never reach into a game from here.
        if(!trimmedHidden&&now-hiddenAt>=30&&now-previousSelfTrim>=600&&meter.SystemFresh&&
            meter.FreeMB<data.ReserveGB*1024L&&meter.Cpu<Math.Min(80,data.CpuLimit)){
            trimmedHidden=true;previousSelfTrim=now;
            if(!testingMode)Ram.ReleaseManager();
        }
    }
    bool trimmedHidden;
    void ClearPage(bool keepSearch=false){
        cards.Children.Clear();
        if(!keepSearch)tools.Children.Clear();
        else for(int i=tools.Children.Count-1;i>=0;i--)if(tools.Children[i]!=searchFrame)tools.Children.RemoveAt(i);
        details.Clear();gpuRows.Clear();cardFocus.Clear();
        tileGrid=null;farmReadings.Clear();farmTime=null;
        overviewCPU=overviewFree=overviewPlayers=overviewGame=overviewStatus=overviewInfo=null;
        overviewAction=null;overviewChart=null;
        playTiles.Clear();playGrid=null;liveResources=gameResources=null;compareButton=null;
        fiveTiles.Clear();fiveLoad=null;
        testHealth=testMessage=testLine=null;runTest=null;
        if(chartPair!=null){
            // Preserve the two readings used by the shell without retaining a detached page.
            cpuNow=T(cpuNow.Text,24,White,true);ramNow=T(ramNow.Text,24,White,true);
            playerNow=cpuInfo=ramInfo=playerInfo=extraInfo=queueInfo=recentText=null;
            memoryPlot=livePlot=null;chartPair=awaitingCharts=null;plottedMemory=null;
            ecoButton=autoButton=manualWebRelease=null;
            ramSummary=ramUsage=launchReserve=null;
        }
    }
}
