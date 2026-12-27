using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

// One lease per browser control. Only the matching environment and browser generation can retire it.
// All WebView2 events and calls run on the WPF dispatcher.
sealed class WebLifetime {
    readonly List<Lease> leases=new List<Lease>();
    public event Action Changed;
    void Signal(){if(Changed!=null)Changed();}
    public sealed class Lease {
        readonly WebLifetime owner;
        CoreWebView2Environment environment;
        public readonly string Key;
        public int BrowserId;
        public bool Closing,Finished,Known;
        public int[] Ids=new int[0];
        public double ClosedAt;
        bool listening;
        public Lease(WebLifetime owner,string key){this.owner=owner;Key=key;}
        public void Connect(CoreWebView2Environment env){
            if(Finished)return;
            environment=env;
            try{
                env.BrowserProcessExited+=Exited;
                listening=true;
                env.ProcessInfosChanged+=ProcessUpdate;
                Snapshot();
            }catch{Known=false;}
        }
        public void Ready(int pid){if(Finished)return;BrowserId=pid;Snapshot();owner.Signal();}
        void ProcessUpdate(object sender,object args){if(!Finished)Snapshot();}
        public void Snapshot(){
            if(environment==null||Finished)return;
            try{
                var active=environment.GetProcessInfos();
                Ids=active.Select(x=>x.ProcessId).Where(x=>x>0).Distinct().ToArray();
                var root=active.FirstOrDefault(x=>x.Kind==CoreWebView2ProcessKind.Browser);
                if(root!=null&&BrowserId==0)BrowserId=root.ProcessId;
                Known=BrowserId>0&&Ids.Contains(BrowserId);
            }catch{Known=false;Ids=new int[0];}
        }
        void Exited(object sender,CoreWebView2BrowserProcessExitedEventArgs e){Ended((int)e.BrowserProcessId);}
        internal void Ended(int pid){if(!Finished&&pid>0&&(BrowserId==0||pid==BrowserId))Finish();}
        public void ControlDisposed(){
            if(!Closing||Finished)return;
            if(BrowserId==0)Snapshot();
            if(BrowserId==0||owner.leases.Any(x=>x!=this&&x.BrowserId==BrowserId&&!x.Closing&&!x.Finished))Finish();
        }
        public void Close(double now,bool initializing=false){
            if(Closing||Finished)return;
            Closing=true;ClosedAt=now;
            if(BrowserId>0&&owner.leases.Any(x=>x!=this&&x.BrowserId==BrowserId&&!x.Closing&&!x.Finished)){Finish();return;}
            if(!initializing&&environment==null&&BrowserId==0){Finish();return;}
            owner.Signal();
        }
        public void Finish(){
            if(Finished)return;
            Finished=true;
            if(listening)try{environment.BrowserProcessExited-=Exited;environment.ProcessInfosChanged-=ProcessUpdate;}catch{}
            environment=null;Ids=new int[0];
            owner.leases.Remove(this);owner.Signal();
        }
    }
    public Lease Reserve(string key){var item=new Lease(this,key);leases.Add(item);return item;}
    public int Draining {get{return leases.Count(x=>x.Closing&&!x.Finished);}}
    public bool Occupied(string key){return leases.Any(x=>x.Key==key&&!x.Finished);}
    public bool TimedOut(double now){return leases.Any(x=>x.Closing&&now-x.ClosedAt>=10);}
    public void ReleaseExpired(double now){
        foreach(var x in leases.Where(x=>x.Closing&&now-x.ClosedAt>=10).ToArray())x.Finish();
    }
    public int[] Collect(out bool known){
        foreach(var entry in leases.ToArray())if(!entry.Known&&!entry.Closing)entry.Snapshot();
        known=leases.All(x=>x.Known);
        return leases.SelectMany(x=>x.Ids).Distinct().ToArray();
    }
    public void Dispose(){foreach(var x in leases.ToArray())x.Finish();}
    public static double Now {get{return Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;}}
}

partial class Orbit {
    readonly WebLifetime webLife=new WebLifetime();
    bool unverifiedExit;
    TaskCompletionSource<bool> slotWake;
    void WakeQueue(){
        var waiting=slotWake;
        if(waiting==null)return;
        slotWake=null;
        waiting.TrySetResult(true);
    }
    async Task WaitQueue(int ms){
        if(slotWake==null)slotWake=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Task.WhenAny(slotWake.Task,Task.Delay(ms));
    }
    void ReleaseBusySites(){
        if(!webLife.TimedOut(WebLifetime.Now))return;
        if(!Confirm("Windows пока не подтвердила закрытие сайта. Разрешить продолжение вручную? Следующий замер будет помечен как неполный."))return;
        unverifiedExit=true;webLife.ReleaseExpired(WebLifetime.Now);UpdatePlayers();Draw();
    }
    bool deletingShared;
    async void DeleteSharedProfile(Form form,Profile p){
        if(deletingShared)return;
        deletingShared=true;
        form.IsEnabled=false;
        CoreWebView2Controller control=null;
        WebLifetime.Lease lease=null;
        try{
            if(!p.SharedSite||webLife.Occupied(p.Key)||sessions.ContainsKey(p.Key)||IsInPlan(p.Key))
                throw new InvalidOperationException("Сначала завершите операции с этим профилем.");
            if(!System.IO.Directory.Exists(Browser.Folder(p))){
                CatalogTransactions.DeleteProfile(data,p);ForgetCard(p,form);return;
            }
            lease=webLife.Reserve(p.Key);
            var env=await CoreWebView2Environment.CreateAsync(null,Browser.Folder(p));
            lease.Connect(env);
            if(!form.IsVisible||closedApp)return;
            var options=env.CreateCoreWebView2ControllerOptions();
            options.ProfileName=Browser.NameFor(p);
            control=await env.CreateCoreWebView2ControllerAsync(new WindowInteropHelper(form).Handle,options);
            control.IsVisible=false;
            var core=control.CoreWebView2;
            lease.Ready((int)core.BrowserProcessId);
            if(!form.IsVisible||closedApp||!data.Profiles.Contains(p)||!String.Equals(core.Profile.ProfileName,Browser.NameFor(p),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Профиль не подтверждён. Удаление отменено.");
            CatalogTransactions.DeleteProfile(data,p,delegate{core.Profile.Delete();});
            ForgetCard(p,form);
        }catch(Exception e){if(form.IsVisible)form.Warn("Удаление не завершено. "+e.Message);}
        finally{
            if(lease!=null)lease.Close(WebLifetime.Now);
            if(control!=null)try{control.Close();}catch{}
            deletingShared=false;
            if(form.IsVisible)form.IsEnabled=true;
        }
    }
    void ForgetCard(Profile p,Form f){
        if(skins!=null)skins.Forget(p);
        picked.Remove(p.Key);if(leadKey==p.Key)leadKey="";
        f.Close();Draw();
    }
}
