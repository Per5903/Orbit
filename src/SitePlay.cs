using System;
using System.Threading.Tasks;

// A profile launch is one press of the ordinary Play control on the selected game.
// It never reads account data, submits a form or accepts a prompt.
partial class Browser {
    bool playAttempted;
    public bool PlayAttempted {get{return playAttempted;}}
    internal static string PlayControlScript(string place,bool fixturePage,bool click){
        if(String.IsNullOrEmpty(place)||Storage.Place(place)!=place)throw new ArgumentException("Неверный Place ID.");
        var route=fixturePage?"location.origin==='https://orbit-fixture.invalid' && location.pathname==='/games/index.html'":
            @"location.origin==='https://www.roblox.com' && /^\/(?:[a-z]{2}(?:-[a-z]{2})?\/)?games\/"+place+@"(?:\/|$)/i.test(location.pathname)";
        return @"(() => {
            if (!("+route+@")) return 'route';
            const visible = node => {
                if (!node || !node.getClientRects().length || node.closest('[hidden],[inert],[aria-hidden=true]')) return false;
                const style = getComputedStyle(node);
                return style.visibility === 'visible' && style.display !== 'none' && style.opacity !== '0';
            };
            const overlays = document.querySelectorAll('dialog[open],[aria-modal=true],[role=dialog],.modal.in');
            if (Array.from(overlays).some(visible)) return 'dialog';
            // A same-document redirect or late denial may replace a previously valid Play.
            // Inspect only the game status area. No page text leaves the WebView.
            const denied = document.getElementById('game-details-unavailable-container');
            if (/\/games\/"+place+@"\/Title-Unavailable\/?$/i.test(location.pathname) ||
                (visible(denied) && /\b(?:content not accessible|this experience is currently not available)\b/i
                    .test(denied.innerText.replace(/\s+/g,' ')))) return 'game-unavailable';
            const matches = Array.from(document.querySelectorAll(
                '#game-details-play-button-container button[data-testid=""play-button""]'
            )).filter(visible);
            if (matches.length !== 1) return matches.length ? 'several' : 'missing';
            const play = matches[0];
            if (play.disabled || play.matches('[aria-disabled=true],[aria-busy=true],.disabled') ||
                play.form || play.closest('[role=dialog],dialog,form')) return 'locked';
            if (play.innerText.trim() !== '' || !play.querySelector('[class*=play],svg[data-testid=""play-icon""]') ||
                play.querySelector('[class*=spinner],[class*=loading]')) return 'icon';
            let rect = play.getBoundingClientRect();
            if (!rect.width || !rect.height || innerWidth < 250 || innerHeight < 200) return 'small';
            if (rect.left<0 || rect.top<60 || rect.right>innerWidth || rect.bottom>innerHeight) {
                play.scrollIntoView({block:'center',inline:'center',behavior:'instant'});
                rect=play.getBoundingClientRect();
            }
            const top = document.elementFromPoint(rect.left+rect.width/2,rect.top+rect.height/2);
            if (!top || !play.contains(top)) return 'covered';
            "+(click?"play.click();return 'pressed';":"return 'ready';")+@"
        })()";
    }
    internal async Task<string> PlayControl(bool click){
        if(released||cancelledIntent||!IsVisible||hold||login||!PageReady||View.CoreWebView2==null||LaunchNumber>0||playAttempted)return "wait";
        if(fixture==null&&(!directIntent||nativeTarget==null||!PlayerTarget.GameSource(View.CoreWebView2.Source,requestedPlace)))return "route";
        if(click)playAttempted=true;
        try{
            ulong navigation=activeNavigation;
            var value=await View.CoreWebView2.ExecuteScriptAsync(PlayControlScript(fixture==null?requestedPlace:"1537690962",fixture!=null,click));
            switch(value){
                case "\"game-unavailable\"":
                    if(released||navigation!=activeNavigation||!PageReady||hold||LaunchNumber>0)return "wait";
                    RefuseGame();return GameUnavailable;
                case "\"ready\"":return "ready";
                case "\"pressed\"":return "pressed";
                case "\"missing\"":return "missing";
                case "\"dialog\"":return "dialog";
                case "\"several\"":return "several";
                case "\"icon\"":return "icon";
                case "\"locked\"":return "locked";
                case "\"covered\"":return "covered";
                case "\"small\"":return "small";
                case "\"route\"":return "route";
                default:return "unavailable";
            }
        }catch(InvalidOperationException){return "closed";}
         catch(System.Runtime.InteropServices.COMException){return "closed";}
    }
}
