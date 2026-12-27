using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Orbit {
    readonly PlayPolicy policy=new PlayPolicy();
    readonly DispatcherTimer focusWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
    readonly Dictionary<IntPtr,string> observed=new Dictionary<IntPtr,string>();
    readonly Dictionary<IntPtr,bool> iconic=new Dictionary<IntPtr,bool>();
    string primaryKey="";
    int playBudget;
    bool playMode,restorePending;
    string returnKey="";
    double returnGrace;
    void WithPlayer(int id,string key,Action<Process> action){
        if(Isolated)return;
        using(var p=Process.GetProcessById(id)){
            if(p.SessionId!=Players.Session||p.ProcessName!="RobloxPlayerBeta"||p.MainWindowHandle==IntPtr.Zero||!key.Contains("-")||WindowKey(p)!=key){
                Warn("Это окно уже закрылось. Обновите список.");return;
            }
            action(p);
        }
    }
    void FocusGame(Process p){
        if(comparison!=null)StopComparison("Сравнение остановлено при смене фокуса.");
        var key=WindowKey(p);
        returnKey=key;returnGrace=elapsed.Elapsed.TotalSeconds+2;
        meter.GraceKey=key;
        string restored=meter.Adjust(p,key,false);
        bool raised=Players.Focus(p);
        if(restored!="")notice.Text="Windows пока не сняла все ограничения. Проверяю повторно.";
        CheckReturn(p.Id,key,p.MainWindowHandle,raised);
    }
    async void CheckReturn(int id,string key,IntPtr hwnd,bool accepted){
        // Never repeatedly steal focus. Observe the actual result even if the request was accepted.
        for(int i=0;i<8;i++){
            await Task.Delay(150);
            if(closedApp||key!=returnKey||!seen.ContainsKey(key))return;
            if(LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow())==id&&!LoadMeter.IsIconic(hwnd)){
                UpdatePlayers();return;
            }
        }
        if(!closedApp&&key==returnKey){
            UpdatePlayers();
            notice.Text=accepted?"Окно пока не в фокусе. Выберите его на панели задач.":"Windows не передала фокус. Выберите окно Player на панели задач.";
        }
    }
    IntPtr lastForeground;
    double lastGpuAt=-99,gpuCompleted=-99;
    bool readingGpu,closedApp;
    Gpu3D gpu;
    double? combinedGpu;
    readonly Dictionary<string,double> gpuValues=new Dictionary<string,double>();
    readonly Dictionary<string,TextBlock> gpuRows=new Dictionary<string,TextBlock>();
    TextBlock gameResources;
    static bool NeedFastWatch(int windows,bool control,bool mode,bool adjusted,bool measuring,bool returning){
        return windows>0&&(adjusted||measuring||returning||(control&&mode));
    }
    bool WatchNeeded(){
        if(Isolated||testingMode||closedApp)return false;
        bool controlled=false;
        foreach(var key in seen.Keys)if(MayManage(key)){controlled=true;break;}
        return NeedFastWatch(seen.Count,controlled,data.Eco||singleFocus||playMode||PartySavings,meter.HasAdjustments,
            sampling!=null||comparison!=null,meter.GraceKey!="");
    }
    static void WatchTests(Action<bool,string> check){
        check(!NeedFastWatch(1,false,true,false,false,false)&&!NeedFastWatch(1,true,false,false,false,false)&&
            !NeedFastWatch(0,true,true,true,true,true),"No fast poll for observation alone, disabled modes or absent windows");
        check(NeedFastWatch(1,true,true,false,false,false)&&NeedFastWatch(1,false,false,true,false,false)&&
            NeedFastWatch(1,true,false,false,true,false)&&NeedFastWatch(1,false,false,false,false,true),
            "Fast focus protection during control, rollback, comparison without Eco and return to Player");
    }
    void BeginPlayWatch(){
        focusWatch.Tick+=delegate{
            if(!WatchNeeded()){focusWatch.Stop();return;}
            var foreground=LoadMeter.GetForegroundWindow();
            int pid=LoadMeter.ForegroundPid(foreground);
            bool changedFocus=foreground!=lastForeground&&(observed.ContainsKey(foreground)||observed.ContainsKey(lastForeground)||seen.ContainsValue(pid));
            if(!changedFocus)foreach(var item in iconic)if(LoadMeter.IsIconic(item.Key)!=item.Value){changedFocus=true;break;}
            if(changedFocus){
                // Restore before collecting CPU and GPU data or touching any other window.
                if(pid>0&&meter.HasAdjustments)meter.RestoreForeground(seen.FirstOrDefault(e=>e.Value==pid).Key);
                UpdatePlayers();
            }
        };
    }
    void StopPlayWatch(){
        closedApp=true;
        focusWatch.Stop();
        if(gpu!=null&&!readingGpu)gpu.Dispose();
    }
    Dictionary<string,PlayPolicy.Decision> Decisions(Process[] wins,bool reliable){
        observed.Clear();iconic.Clear();
        meter.GraceKey=elapsed.Elapsed.TotalSeconds<returnGrace?returnKey:"";
        if(!WatchNeeded()){focusWatch.Stop();policy.Reset();return null;}
        focusWatch.Start();
        lastForeground=LoadMeter.GetForegroundWindow();
        var snapshot=new List<PlayPolicy.Window>();
        foreach(var p in wins){
            var hwnd=p.MainWindowHandle;
            var key=WindowKey(p);
            observed[hwnd]=key;iconic[hwnd]=LoadMeter.IsIconic(hwnd);
            snapshot.Add(new PlayPolicy.Window(key,iconic[hwnd]));
        }
        if(!playMode&&!data.Eco&&!PartySavings){policy.Reset();return null;}
        string front;
        int frontPid=LoadMeter.ForegroundPid(lastForeground);
        if(!observed.TryGetValue(lastForeground,out front))front=seen.FirstOrDefault(x=>x.Value==frontPid).Key;
        if(String.IsNullOrEmpty(front)&&elapsed.Elapsed.TotalSeconds<returnGrace&&observed.ContainsValue(returnKey))front=returnKey;
        var result=policy.Evaluate(snapshot,front,playMode&&primaryKey!=""?primaryKey:partyState.Leader,
            reliable&&frontPid>0&&!playerDialogOpen&&!restorePending,
            playMode?playBudget:PartySavings?0:data.SharedCpu,Environment.ProcessorCount,elapsed.Elapsed.TotalSeconds,meter.GraceKey,!playMode);
        partyState.Protect(result,!playMode&&!data.Eco);
        return result;
    }
    void SetPlayMode(bool on,int budget){
        if(sampling!=null||comparison!=null){Warn("Остановите замер перед сменой режима.");return;}
        if(budget<0||budget>=Environment.ProcessorCount||budget==1||Environment.ProcessorCount>64&&budget>0){
            Warn("На этом ПК такой размер пула недоступен.");return;
        }
        focusWatch.Stop();
        restorePending=!meter.Restore();policy.Reset();
        playMode=on;playBudget=on?budget:0;
        if(!on){primaryKey="";singleFocus=false;}
        UpdatePlayers();Draw();
        notice.Text=on?"Игровой режим включён до выхода из Orbit. Активный клиент защищён.":"Игровой режим выключен. Для свёрнутых окон действует настройка из раздела «Нагрузка».";
    }
    void TogglePrimary(string key){
        if(sampling!=null||comparison!=null){Warn("Завершите замер до смены основного окна.");return;}
        if(!seen.ContainsKey(key)){UpdatePlayers();Draw();return;}
        primaryKey=primaryKey==key?"":key;
        if(!playMode)SetPlayMode(true,0);
        else{UpdatePlayers();Draw();}
        notice.Text=primaryKey==""?"Работает выбор по фокусу.":"Закреплённое окно не будет ограничено, даже если его свернуть.";
    }
    async void RefreshGameGpu(PointSample capture=null){
        double t=elapsed.Elapsed.TotalSeconds;
        if(testingMode||closedApp||readingGpu)return;
        if(((tab!="В игре"||WindowState==WindowState.Minimized)&&sampling==null&&comparison==null)||seen.Count==0){
            if(gpu!=null){gpu.Dispose();gpu=null;}
            gpuValues.Clear();combinedGpu=null;lastGpuAt=-99;gpuCompleted=-99;return;
        }
        if(t-lastGpuAt<1.45)return;
        readingGpu=true;lastGpuAt=t;
        var ids=seen.ToArray();
        var wanted=new HashSet<int>(ids.Select(k=>k.Value));
        try{
            var results=await Task.Run(delegate{
                if(gpu==null)gpu=new Gpu3D();
                return gpu.Measure(wanted);
            });
            gpuValues.Clear();combinedGpu=null;
            double lag=elapsed.Elapsed.TotalSeconds-t;
            if(t-gpuCompleted<6&&lag<1){
                if(ids.Length==seen.Count&&ids.All(k=>seen.ContainsKey(k.Key)))combinedGpu=results.Combined(wanted);
                foreach(var pair in ids){
                    double percent;
                    if(seen.ContainsKey(pair.Key)&&results.Peak.TryGetValue(pair.Value,out percent))gpuValues[pair.Key]=percent;
                }
            }
            gpuCompleted=elapsed.Elapsed.TotalSeconds;
            if(capture!=null&&lag<0.7&&ids.Length==seen.Count&&ids.All(k=>seen.ContainsKey(k.Key))){
                var matching=MaxGpu();
                if(matching.HasValue){capture.gpu3D=Math.Round(matching.Value,2);capture.combined3D=combinedGpu.HasValue?(double?)Math.Round(combinedGpu.Value,2):null;capture.gpuLagMs=(int)Math.Round(lag*1000);}
            }
            if(!closedApp)RefreshPlayText();
        }catch{gpuValues.Clear();combinedGpu=null;}
        finally{
            readingGpu=false;
            if(closedApp&&gpu!=null)gpu.Dispose();
        }
    }
    double? MaxGpu(){
        if(seen.Count==0||elapsed.Elapsed.TotalSeconds-gpuCompleted>5||!seen.Keys.All(k=>gpuValues.ContainsKey(k)))return null;
        return seen.Keys.Max(k=>gpuValues[k]);
    }
    void RefreshPlayText(){
        if(tab!="В игре"||gameResources==null)return;
        var load=MaxGpu().HasValue?combinedGpu:null;
        gameResources.Text="CPU Player   "+(meter.PlayerCpuReady?meter.PlayerCpu.ToString("0.0")+"%":"…")+
            "      /      Рабочий набор   "+(meter.RamReady?GB(meter.UsedMB):"—")+"      /      3D сумма   "+(load.HasValue?load.Value.ToString("0.0")+"%":"—");
        foreach(var row in gpuRows){
            double v;row.Value.Text=elapsed.Elapsed.TotalSeconds-gpuCompleted<=5&&gpuValues.TryGetValue(row.Key,out v)?"3D   "+v.ToString("0.0")+"%":"3D   —";
        }
    }
}
