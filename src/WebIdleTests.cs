using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;

partial class Orbit {
    async Task WebIdleTests(Browser page,string fixture){
        var args=Environment.GetCommandLineArgs();
        if(!testingMode||!args.Contains("--offline")||!args.Contains("--web-lab"))throw new InvalidOperationException();
        var core=page.View.CoreWebView2;
        const string host="https://orbit-fixture.invalid/";
        if(!core.Source.StartsWith(host,StringComparison.Ordinal))throw new InvalidOperationException();
        page.PauseLabel(true);page.WindowState=WindowState.Minimized;
        await WaitLab(()=>!core.IsSuspended&&core.MemoryUsageTargetLevel==CoreWebView2MemoryUsageTargetLevel.Low,
            "Hidden verification stays active",5);
        page.PauseLabel(false);
        await WaitLab(()=>core.IsSuspended,"Game page sleeps after clearing a pause without a window transition",6);
        page.PauseLabel(true);
        await WaitLab(()=>!core.IsSuspended&&core.MemoryUsageTargetLevel==CoreWebView2MemoryUsageTargetLevel.Low,
            "Pause wakes a previously sleeping page for verification",5);
        page.WindowState=WindowState.Normal;page.PauseLabel(false);
        await WaitLab(()=>!core.IsSuspended&&core.MemoryUsageTargetLevel==CoreWebView2MemoryUsageTargetLevel.Normal,
            "Restore switches back to normal memory target",5);
        Directory.CreateDirectory(System.IO.Path.Combine(fixture,"home"));
        File.WriteAllText(System.IO.Path.Combine(fixture,"home","index.html"),
            "<html><head><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline'\"></head>"+
            "<body><script>history.replaceState(null,'','/home');document.title='idle';setInterval(function(){document.title='idle'+Date.now()},100)</script></body></html>");
        core.Navigate(host+"home/index.html");
        await WaitLab(()=>page.PageReady&&core.Source==host+"home"&&core.DocumentTitle.StartsWith("idle"),"Local homepage fixture loaded");
        page.WindowState=WindowState.Minimized;
        await Task.Delay(500);
        Check(!core.IsSuspended&&core.MemoryUsageTargetLevel==CoreWebView2MemoryUsageTargetLevel.Low,"Home gets a grace period before sleep");
        await WaitLab(()=>core.IsSuspended,"Inactive home sleeps after its grace period",22);
        await Task.Delay(300);var pausedTitle=core.DocumentTitle;
        await Task.Delay(2200);
        Check(core.IsSuspended&&core.DocumentTitle==pausedTitle,"Sleeping homepage timer stopped");
        page.WindowState=WindowState.Normal;
        await WaitLab(()=>!core.IsSuspended&&core.DocumentTitle!=pausedTitle&&core.MemoryUsageTargetLevel==CoreWebView2MemoryUsageTargetLevel.Normal,
            "Homepage resumes timers on restore",6);
        page.WindowState=WindowState.Minimized;
        await Task.Delay(200);
        core.Navigate(host+"games/index.html");
        await WaitLab(()=>core.Source==host+"games/index.html"&&page.PageReady&&core.IsSuspended,
            "Hidden navigation to an idle game enters sleep after the page loads",6);
        page.WindowState=WindowState.Normal;
        await WaitLab(()=>!core.IsSuspended,"Restore after a background navigation",5);
    }
}
