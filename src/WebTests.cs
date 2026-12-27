using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

partial class Orbit {
    bool labActivated;
    async Task WaitLab(Func<bool> done,string name,int seconds=15){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(!done()&&watch.Elapsed.TotalSeconds<seconds)await Task.Delay(80);
        Check(done(),name);
    }
    async Task<Browser> LabPage(Profile p,string folder,string marker,bool quiet=false){
        if(!Headless||!IsTestRoot(Storage.Root)||folder!=System.IO.Path.Combine(Storage.Root,"fixture"))
            throw new InvalidOperationException("Local WebView2 fixture required.");
        var lease=webLife.Reserve(p.Key);
        var page=new Browser(p,"",lease,folder);
        page.Activated+=delegate{labActivated=true;};
        sessions[p.Key]=page;
        page.Closed+=delegate{sessions.Remove(p.Key);};
        if(quiet)page.StartInPlayer();
        page.Show();
        Check(!page.ShowActivated&&!page.Topmost&&!page.ShowInTaskbar&&!page.IsActive&&
            page.Left<0&&page.Top<0,"Web fixture is off-screen and does not request foreground access");
        await WaitLab(()=>page.Status.Text=="orbit-fixture.invalid"||page.Status.Text=="Ошибка WebView2","Local virtual host loaded",25);
        if(page.Status.Text=="Ошибка WebView2")throw new InvalidOperationException(""+page.Status.ToolTip);
        Check(page.View.CoreWebView2.DocumentTitle==marker,"Isolated local browser marker "+marker);
        return page;
    }
    async Task WebTests(){
        if(!testingMode||!Headless||!IsTestRoot(Storage.Root)||
            !Environment.GetCommandLineArgs().Contains("--web-lab")||!Environment.GetCommandLineArgs().Contains("--offline"))
            throw new InvalidOperationException();
        var home=System.IO.Path.Combine(Storage.Root,"fixture");
        Directory.CreateDirectory(System.IO.Path.Combine(home,"games"));
        File.WriteAllText(System.IO.Path.Combine(home,"games","index.html"),
            "<html><head><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline'\"></head><body><script>document.title=localStorage.getItem('lab')||'empty';localStorage.setItem('lab','seen');</script></body></html>");
        var a=new Profile{Name="FixtureOne",SharedSite=true};
        var b=new Profile{Name="FixtureTwo",SharedSite=true};
        var old=new Profile{Name="FixtureOld"};
        var x=await LabPage(a,home,"empty");var y=await LabPage(b,home,"empty");
        Check(x.View.CoreWebView2.BrowserProcessId==y.View.CoreWebView2.BrowserProcessId&&
            x.View.CoreWebView2.Profile.ProfileName!=y.View.CoreWebView2.Profile.ProfileName,"One real browser process, two named profiles");
        bool valid;var ids=webLife.Collect(out valid);
        Check(valid&&ids.Length>=2&&ids.Length==ids.Distinct().Count(),"WebView2 runtime processes counted once");
        x.WindowState=WindowState.Minimized;
        await WaitLab(()=>x.View.CoreWebView2.IsSuspended,"Minimized idle page suspended",8);
        x.WindowState=WindowState.Normal;
        await WaitLab(()=>!x.View.CoreWebView2.IsSuspended,"Visible page resumed",5);
        x.PauseLabel(true);x.WindowState=WindowState.Minimized;
        await Task.Delay(450);
        Check(!x.View.CoreWebView2.IsSuspended&&x.View.CoreWebView2.MemoryUsageTargetLevel==Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Low,
            "Verification page continues with Low memory target");
        x.WindowState=WindowState.Normal;x.PauseLabel(false);
        await WebIdleTests(x,home);
        x.Close();
        Check(webLife.Draining==0&&sessions.Count==1&&y.View.CoreWebView2.DocumentTitle=="empty","Closing one shared control preserves the second page");
        y.Close();
        Check(webLife.Draining==1,"Last shared page reserves closing slot");
        await WaitLab(()=>webLife.Draining==0,"Real browser exit releases final slot");
        var restored=await LabPage(b,home,"seen");
        restored.SetTestGame(GpoPlace);
        var local=restored.View.CoreWebView2;
        await local.ExecuteScriptAsync("window.zoomFixture = true");
        restored.ChangePageZoom(0);
        restored.ChangePageZoom(1);
        await WaitLab(()=>Math.Abs(restored.View.ZoomFactor-1.10)<0.001,"Local WebView2 zoom increases to 110%");
        restored.ChangePageZoom(0);
        await WaitLab(()=>Math.Abs(restored.View.ZoomFactor-1.0)<0.001,"Local WebView2 zoom resets to 100%");
        Check(await local.ExecuteScriptAsync("window.zoomFixture===true")=="true"&&restored.PageReady&&restored.LaunchNumber==0,
            "Zoom preserves the isolated document without a launch");
        await local.ExecuteScriptAsync(@"document.body.innerHTML='<h1>Content not accessible</h1><div id=game-details-unavailable-container hidden>This experience is currently not available.</div>'");
        Check(await restored.PlayControl(false)=="missing"&&restored.DirectResult==null,
            "Unrelated heading and hidden game status do not constitute a refusal");
        await local.ExecuteScriptAsync(@"document.querySelector('div').hidden=false;
            document.body.insertAdjacentHTML('beforeend','<div id=game-details-play-button-container><button data-testid=play-button><i class=icon-play></i></button></div>');
            window.presses=0;document.querySelector('button').onclick=()=>window.presses++");
        Check(await restored.PlayControl(true)==Browser.GameUnavailable&&restored.DirectResult==Browser.GameUnavailable&&
            restored.Status.Text==UnavailableNotice(GpoPlace)&&!restored.WebsiteLaunch&&restored.LaunchNumber==0,
            "Visible access denial wins even if a stale Play button remains");
        restored.CancelAuto();
        await local.ExecuteScriptAsync("document.getElementById('game-details-unavailable-container').remove()");
        Check(await restored.PlayControl(true)=="wait"&&await local.ExecuteScriptAsync("window.presses")=="0"&&
            restored.Status.Text==UnavailableNotice(GpoPlace),
            "Cancelling preserves the access message and never retries after the denial disappears");
        restored.Close();
        await WaitLab(()=>webLife.Draining==0,"Named site is persistent across runtime restarts");
        var legacy=await LabPage(old,home,"empty",true);
        Check(legacy.Quiet&&legacy.IsVisible&&legacy.GamePage&&!legacy.View.CoreWebView2.IsSuspended,"Minimized direct profile can load game without suspending navigation");
        var core=legacy.View.CoreWebView2;
        await core.ExecuteScriptAsync(@"document.body.innerHTML='<div id=game-details-play-button-container><button data-testid=play-button><i class=icon-play></i></button></div>';window.presses=0;document.querySelector('button').onclick=()=>window.presses++");
        await WaitLab(()=>legacy.PageReady,"Fixture Play page ready");
        Check(await legacy.PlayControl(false)=="ready","Recognize the official game button on a minimized local fixture");
        await core.ExecuteScriptAsync("document.querySelector('button').disabled=true");
        Check(await legacy.PlayControl(false)=="locked","Disabled Play control remains untouched");
        await core.ExecuteScriptAsync("document.querySelector('button').disabled=false; document.body.insertAdjacentHTML('beforeend','<div role=dialog>Check</div>')");
        Check(await legacy.PlayControl(false)=="dialog","A check or modal stops automatic Play");
        await core.ExecuteScriptAsync("document.querySelector('[role=dialog]').remove();document.querySelector('button').insertAdjacentText('beforeend','Buy')");
        Check(await legacy.PlayControl(false)=="icon","Never submit a purchase or another text button");
        await core.ExecuteScriptAsync("document.querySelector('button').lastChild.remove()");
        legacy.PauseLabel(true);
        Check(await legacy.PlayControl(true)=="wait"&&!legacy.PlayAttempted,"A paused queue cannot send Play");
        legacy.PauseLabel(false);
        Check(await legacy.PlayControl(true)=="pressed"&&await legacy.PlayControl(true)=="wait"&&
            await core.ExecuteScriptAsync("window.presses")=="1","Send Play at most once in an isolated profile fixture");
        Check(legacy.Quiet&&legacy.View.Visibility==Visibility.Visible&&!core.IsSuspended,
            "An unfinished quiet launch still has a live WebView");
        // A missing preceding member stops the queue with no state change on
        // this minimized browser. Cancellation alone must release its web work.
        legacy.CancelAuto();
        await WaitLab(()=>legacy.Quiet&&legacy.View.Visibility==Visibility.Hidden&&core.IsSuspended,
            "A cancelled hidden launch sleeps without exposing its page",6);
        legacy.PauseLabel(true);
        await WaitLab(()=>!core.IsSuspended&&core.MemoryUsageTargetLevel==Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Low,
            "A hidden verification can resume even after cancellation",6);
        legacy.PauseLabel(false);
        await WaitLab(()=>legacy.Quiet&&core.IsSuspended,"A cancelled launch sleeps again after verification",6);
        legacy.RevealPage();
        await WaitLab(()=>!legacy.Quiet&&legacy.WindowState==WindowState.Normal&&legacy.View.Visibility==Visibility.Visible&&
            !core.IsSuspended&&core.MemoryUsageTargetLevel==Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Normal,
            "Direct launch fallback restores the profile and normal memory target for a prompt");
        Check(legacy.PageReady&&await legacy.PlayControl(true)=="wait"&&await core.ExecuteScriptAsync("window.presses")=="1",
            "Revealing the same local document does not rearm the cancelled launch");
        Check(legacy.View.CoreWebView2.Environment.UserDataFolder.TrimEnd('\\')==Browser.Folder(old),"Legacy user data path unchanged");
        legacy.Close();await WaitLab(()=>webLife.Draining==0,"Legacy site exit confirmed");
        Check(!webLife.Occupied(a.Key),"Previous generation retired before rapid close");
        var earlyLease=webLife.Reserve(a.Key);
        var early=new Browser(a,"",earlyLease,home);
        early.Activated+=delegate{labActivated=true;};
        early.Show();early.Close();
        File.AppendAllText("tests.txt","Early close requested "+earlyLease.Closing+" known="+earlyLease.Known+"\n");
        await WaitLab(()=>!webLife.Occupied(a.Key),"Close before initialization does not strand a reservation");
        await Task.Delay(550);
        Check(sessions.Count==0&&webLife.Collect(out valid).Length==0,"No remaining test site references");
        Check(!labActivated,"Fixture windows never activate, including minimize and restore");
        File.AppendAllText("tests.txt","Web lab complete\n");
    }
}
