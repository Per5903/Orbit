using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using System.Threading.Tasks;

partial class Browser : Ui {
    public WebView2 View=new WebView2();
    public TextBlock Status=T("Подготовка профиля…",13,Muted);
    string destination;
    PlayerTarget nativeTarget;
    internal PartySession Party;
    internal Version RequestedBuild;
    string PublisherIssue {get{return RequestedBuild==null?"Не удалось проверить издателя Roblox Player.":
        "Выбранная сборка Player недоступна или не прошла проверку. Проверьте версии перед новым запуском.";}}
    bool directIntent,cancelledIntent;
    string requestedPlace="";
    public string DirectResult {get;private set;}
    internal const string GameUnavailable="game-unavailable";
    internal static bool UnavailableRoute(string source,string place,int status){
        if(!(status>=200&&status<300||status==403||status==404||status==410||status==451))return false;
        if(String.IsNullOrEmpty(source)||source.IndexOf("/Title-Unavailable",StringComparison.OrdinalIgnoreCase)<0||
            String.IsNullOrEmpty(place)||Storage.Place(place)!=place)return false;
        // Match the exact official route, never a slug embedded in a return URL or a description.
        return System.Text.RegularExpressions.Regex.IsMatch(source,
            @"\Ahttps://www\.roblox\.com/(?:[a-z]{2}(?:-[a-z]{2})?/)?games/"+place+@"/Title-Unavailable/?(?:[?#].*)?\z",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
    string SelectedPlace {get{return requestedPlace!=""?requestedPlace:currentPlace;}}
    void RefuseGame(){
        if(released||hold||cancelledIntent||LaunchNumber!=0||DirectResult!=null)return;
        DirectResult=GameUnavailable;
        CancelAuto();
        RevealPage();
    }
    public bool WebsiteLaunch {get;private set;}
    public event Action<int,string> Dispatched;
    public event Action<bool> DispatchFailure;
    public void PrepareNative(string id){
        if(Storage.Place(id)!=id||String.IsNullOrEmpty(id))throw new ArgumentException("Проверьте игру.");
        directIntent=true;requestedPlace=id;RefreshBrowserTools();
        StartInPlayer();
    }
    // A minimized launch needs a live page only until its intent is cancelled.
    // Keep Quiet itself intact so the queue can still close or reveal the page.
    bool KeepLaunchAwake {get{return quietPlayer&&!cancelledIntent;}}
    public void CancelAuto(){
        bool wasLaunching=KeepLaunchAwake;
        cancelledIntent=true;
        directIntent=false;
        if(DirectResult==GameUnavailable){
            Status.Text=Orbit.UnavailableNotice(SelectedPlace);
            guideInfo.Text=Status.Text;
            advanceButton.IsEnabled=false;
        }else Status.Text="Запуск отменён. Для нового запуска закройте эту страницу и снова выберите игру.";
        RefreshBrowserTools();
        if(nativeTarget!=null){nativeTarget.Dispose();nativeTarget=null;}
        if(wasLaunching)RecheckHiddenPage();
    }
    public event Action OnPlayerRequest,Paused,RateLimited;
    public Func<string> AuthorizePlayer;
    readonly Profile profile;
    readonly string fixture;
    readonly WebLifetime.Lease lease;
    readonly System.Collections.Generic.HashSet<ulong> external=new System.Collections.Generic.HashSet<ulong>();
    ulong blockedId;
    ulong activeNavigation;
    bool login,lowMode,suspending;
    int visibilityVersion;
    Button pauseButton,gameButton,directButton,friendButton,requestsButton,advanceButton,addProfileButton;
    Action addProfile;
    public bool PageReady {get;private set;}
    public void FiveGuide(Action append){
        addProfile=append;
        addProfileButton.Visibility=append==null?Visibility.Collapsed:Visibility.Visible;
        if(Guided)advanceButton.Content="Я в игре  →";
    }
    Border guideBar;
    TextBlock guideInfo;
    Action advance;
    bool hold;
    string friendPage;
    string currentPlace;
    public bool Guided {get{return advance!=null;}}
    public int LaunchNumber {get;private set;}
    public void SetTestGame(string id){
        currentPlace=Storage.Place(id);
        gameButton.Visibility=directButton.Visibility=currentPlace==""?Visibility.Collapsed:Visibility.Visible;
        if(fitToolbar!=null)fitToolbar();
    }
    public void Guide(string text,string friend,bool last,Action next){
        advance=next;friendPage=friend;FiveGuide(null);
        guideBar.Visibility=Guided?Visibility.Visible:Visibility.Collapsed;
        guideInfo.Text=text;
        friendButton.Visibility=String.IsNullOrEmpty(friend)?Visibility.Collapsed:Visibility.Visible;
        requestsButton.Visibility=friendButton.Visibility;
        advanceButton.Content=last?"Готово":"Далее  →";
    }
    public void PauseLabel(bool paused){
        bool changed=hold!=paused;
        hold=paused;
        RefreshBrowserTools();
        if(!paused&&rateWarning){rateWarning=false;Status.Text="Пауза снята. Продолжите вручную.";}
        advanceButton.IsEnabled=!paused&&DirectResult!=GameUnavailable;
        friendButton.IsEnabled=requestsButton.IsEnabled=!paused;
        if(changed)RecheckHiddenPage();
    }
    public int NavigationCount;
    public bool GamePage {get{return !released && View.CoreWebView2!=null && View.CoreWebView2.Source.IndexOf("/games/",StringComparison.OrdinalIgnoreCase)>=0;}}
    public static string NameFor(Profile p){
        Guid id=Guid.ParseExact(p.Key,"N");
        if(id==Guid.Empty)throw new InvalidOperationException("Некорректный ключ карточки.");
        return "orbit"+id.ToString("N");
    }
    public static string Folder(Profile p){return p.SharedSite?Path.Combine(Storage.Root,"WebShared"):
        Path.Combine(Storage.Root,"Web",Guid.ParseExact(p.Key,"N").ToString("N"));}
    static bool Trusted(string url){
        Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.IsDefaultPort&&String.IsNullOrEmpty(u.UserInfo)&&(u.Host=="roblox.com"||u.Host.EndsWith(".roblox.com",StringComparison.OrdinalIgnoreCase));
    }
    internal static bool LaunchOrigin(string origin,string source,bool fromCard,bool userInitiated){
        return (fromCard||userInitiated)&&PlayerTarget.OfficialOrigin(origin)&&Trusted(source)&&
            source.StartsWith("https://www.roblox.com/",StringComparison.OrdinalIgnoreCase);
    }
    static bool PlayerLink(string url){return url.StartsWith("roblox-player:",StringComparison.OrdinalIgnoreCase)||url.StartsWith("roblox:",StringComparison.OrdinalIgnoreCase);}
    DockPanel PageActions(FrameworkElement detail,params Button[] actions){
        if(fixture!=null||Orbit.Headless)return Split(detail,Row(actions));
        var bar=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        foreach(var action in actions)bar.Children.Add(action);
        var row=Split(detail,bar);
        int previous=-1;
        row.SizeChanged+=delegate{
            int mode=PortableLayout.BrowserBar(row.ActualWidth);
            if(mode==previous)return;
            previous=mode;
            // Only the native web surface resizes. The WPF buttons compact and
            // finally flow onto separate lines, leaving the full title reachable.
            DockPanel.SetDock(bar,mode==2?Dock.Top:Dock.Right);
            bar.HorizontalAlignment=mode==2?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
            for(int i=0;i<actions.Length;i++){
                actions[i].Padding=mode==0?new Thickness(12,8,12,8):new Thickness(6,5,6,5);
                actions[i].Margin=new Thickness(i==0?0:mode==0?8:4,0,0,mode==2?4:0);
            }
        };
        return row;
    }
    public Browser(Profile p,string page,WebLifetime.Lease site=null,string localFixture=null)
        :this(p,page,site,localFixture,false){}
    Browser(Profile p,string page,WebLifetime.Lease site,string localFixture,bool previewOnly) {
        profile=p;lease=site;fixture=localFixture;
        if(fixture!=null){
            ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-30000;Top=-30000;
        }
        Title="Orbit   /   @"+p.Name+"   /   Roblox";Width=1100;Height=770;MinWidth=720;MinHeight=500;
        destination=page;
        var body=new DockPanel();
        BrowserToolbar=MakeBrowserToolbar(p);
        Put(body,BrowserToolbar,Dock.Top);
        guideInfo=T("",13,White,true);guideInfo.TextWrapping=TextWrapping.Wrap;
        friendButton=Btn("Профиль",delegate{if(!String.IsNullOrEmpty(friendPage))Go(friendPage);},"#393553");
        requestsButton=Btn("Заявки",()=>Go("users/friends#!/friend-requests"),"#393553");
        advanceButton=Btn("Далее  →",delegate{if(advance!=null&&!hold)advance();},"#24534D",Mint);
        advanceButton.ToolTip="Закрыть только эту страницу после проверки карты. Окно Player останется открытым.";
        addProfileButton=Btn("＋  Профиль",delegate{if(addProfile!=null)addProfile();},"#403455","#E6D8FF");
        addProfileButton.Visibility=Visibility.Collapsed;
        guideBar=Box(PageActions(guideInfo,friendButton,requestsButton,addProfileButton,advanceButton),"#242036",10,0);
        guideBar.Visibility=Visibility.Collapsed;
        Put(body,guideBar,Dock.Top);
        if(previewOnly){Content=body;return;}
        body.Children.Add(View);Content=body;
        if(fixture==null)FitToWorkArea(body,false,true);
        // Always supply the explicit environment before navigation. Never fall back to a shared default profile.
        Loaded+=async delegate{
            if(released||initializing)return;
            initializing=true;
            try{await Initialize();}
            finally{initializing=false;if(released)DisposeView();}
        };
        StateChanged+=async delegate{if(WindowState!=WindowState.Minimized){quietPlayer=false;View.MinWidth=View.MinHeight=0;}await OptimizeWeb();};
        Closed+=delegate{
            released=true;visibilityVersion++;Party=null;destination="";
            if(homeDelay!=null)homeDelay.Stop();
            if(nativeTarget!=null){nativeTarget.Dispose();nativeTarget=null;}
            if(lease!=null)lease.Close(WebLifetime.Now,initializing);
            if(!initializing)DisposeView();
        };
    }
    bool released,initializing,viewDisposed;
    void DisposeView(){
        if(viewDisposed)return;
        viewDisposed=true;
        try{
            if(lease!=null&&View.CoreWebView2!=null)lease.Ready((int)View.CoreWebView2.BrowserProcessId);
        }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
        finally{
            View.Dispose();
            if(lease!=null)lease.ControlDisposed();
        }
    }
    // Navigation can wake WebView2 without a WPF StateChanged event. Defer
    // browser calls until the navigation/verification callback has returned.
    void RecheckHiddenPage(){
        if(released||KeepLaunchAwake||WindowState!=WindowState.Minimized)return;
        Dispatcher.BeginInvoke(new Action(async delegate{
            if(!released&&WindowState==WindowState.Minimized)await OptimizeWeb();
        }));
    }
    System.Windows.Threading.DispatcherTimer homeDelay;
    bool PlainHome(Uri uri){
        if(uri.Scheme!=Uri.UriSchemeHttps||!uri.IsDefaultPort||uri.Query!=""||uri.Fragment!="")return false;
        if(uri.AbsolutePath!="/home"&&uri.AbsolutePath!="/home/")return false;
        if(fixture!=null)return uri.Host=="orbit-fixture.invalid";
        return uri.Host=="www.roblox.com"||uri.Host=="roblox.com";
    }
    async Task OptimizeWeb(bool idleHome=false){
        if(homeDelay!=null)homeDelay.Stop();
        if(released||KeepLaunchAwake)return;
        int now=++visibilityVersion;
        bool hidden=WindowState==WindowState.Minimized;
        View.Visibility=hidden?Visibility.Hidden:Visibility.Visible;
        var core=View.CoreWebView2;
        if(core==null)return;
        try{
            if(!hidden){
                if(core.IsSuspended||suspending)core.Resume();
                if(lowMode){core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Normal;lowMode=false;}
                return;
            }
            // An in-flight suspend owns the memory target until its callback
            // reconciles visibilityVersion. Never set Low while it is pending.
            if(suspending)return;
            Uri uri;
            bool loaded=PageReady&&!login&&!hold&&!directIntent;
            bool home=false,game=false;
            if(loaded&&Uri.TryCreate(core.Source,UriKind.Absolute,out uri)){
                home=!Guided&&PlainHome(uri);
                game=uri.AbsolutePath.IndexOf("/games/",StringComparison.OrdinalIgnoreCase)>=0&&
                    !uri.AbsolutePath.TrimEnd('/').EndsWith("/games/start",StringComparison.OrdinalIgnoreCase);
            }
            if(!game&&!(home&&idleHome)){
                if(core.IsSuspended)core.Resume();
                if(!lowMode){core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Low;lowMode=true;}
                if(home){
                    // Allow login redirects to settle. No timer for visible, paused or sleeping pages.
                    if(homeDelay==null){
                        homeDelay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
                        homeDelay.Tick+=async delegate{await OptimizeWeb(true);};
                    }
                    homeDelay.Start();
                }
                return;
            }
            if(core.IsSuspended)return;
            // End manual Low mode before entering WebView2's suspend/resume cycle.
            if(lowMode){core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Normal;lowMode=false;}
            suspending=true;
            bool ok;
            try{ok=await core.TrySuspendAsync();}finally{suspending=false;}
            if(released)return;
            if(now!=visibilityVersion||WindowState!=WindowState.Minimized){
                if(ok)core.Resume();
                if(WindowState==WindowState.Minimized)await OptimizeWeb();
            }else if(!ok){
                core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Low;lowMode=true;
                Status.SetCurrentValue(ToolTipProperty,"Страница осталась активной. WebView2 не подтвердил приостановку.");
            }
        }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}catch(NotImplementedException){}
    }
    internal static string NavigationResult(bool success,bool isExternal,CoreWebView2WebErrorStatus error){
        if(isExternal&&error==CoreWebView2WebErrorStatus.ConnectionAborted)return "Проверьте открытие Player";
        return success?"":"Не удалось открыть страницу. Проверьте подключение.";
    }
    async Task Initialize(){
        try{
            if(directIntent&&fixture==null){
                var verified=await Task.Run(()=>PlayerTarget.Find(RequestedBuild));
                if(released||!directIntent){if(verified!=null)verified.Dispose();return;}
                if(verified==null){
                    DirectResult="publisher";Status.Text=PublisherIssue;
                    RevealPage();return;
                }
                nativeTarget=verified;
            }
            var env=await CoreWebView2Environment.CreateAsync(null,Folder(profile));
            if(released)return;
            if(lease!=null)lease.Connect(env);
            if(profile.SharedSite){
                var options=env.CreateCoreWebView2ControllerOptions();
                options.ProfileName=NameFor(profile);
                await View.EnsureCoreWebView2Async(env,options);
            }else await View.EnsureCoreWebView2Async(env);
            if(released)return;
            var core=View.CoreWebView2;
            if(lease!=null)lease.Ready((int)core.BrowserProcessId);
            if(profile.SharedSite&&!String.Equals(core.Profile.ProfileName,NameFor(profile),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Имя профиля сайта не совпадает. Вход отменён.");
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsWebMessageEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            if(fixture!=null)core.SetVirtualHostNameToFolderMapping("orbit-fixture.invalid",fixture,CoreWebView2HostResourceAccessKind.DenyCors);
            core.HistoryChanged+=delegate{if(!released)RefreshBrowserTools();};
            View.ZoomFactorChanged+=delegate{if(!released)RefreshPageZoom();};
            RefreshBrowserTools();
            core.NavigationStarting+=(s,e)=>{
                if(fixture!=null){
                    if(!e.Uri.StartsWith("https://orbit-fixture.invalid/",StringComparison.Ordinal)){e.Cancel=true;return;}
                    PageReady=false;RefreshBrowserTools();activeNavigation=e.NavigationId;return;
                }
                if(!Trusted(e.Uri)&&!PlayerLink(e.Uri)){e.Cancel=true;Status.Text="Внешняя ссылка заблокирована";return;}
                activeNavigation=e.NavigationId;
                if(PlayerLink(e.Uri))external.Add(e.NavigationId);
                if(Trusted(e.Uri)){
                    PageReady=false;RefreshBrowserTools();NavigationCount++;login=e.Uri.IndexOf("/login",StringComparison.OrdinalIgnoreCase)>=0;
                    if(quietPlayer&&login)RevealPage();
                }
                Status.Text="Загрузка…";
            };
            core.NavigationCompleted+=(s,e)=>{
                if(released)return;
                bool forwarded=external.Remove(e.NavigationId);
                if(e.HttpStatusCode==429){
                    RevealPage();rateWarning=true;
                    if(RateLimited!=null)RateLimited();
                    Status.Text="Ошибка 429 · пауза";
                    return;
                }
                if(e.NavigationId!=activeNavigation||e.NavigationId==blockedId)return;
                // Some unavailable pages finish as HTTP errors and never become PageReady.
                // Preserve the more specific 429 path and ignore aborted or failed network loads.
                if(!forwarded&&!hold&&!cancelledIntent&&LaunchNumber==0&&DirectResult==null&&
                    UnavailableRoute(core.Source,SelectedPlace,e.HttpStatusCode)){
                    if(directIntent||Party!=null)RefuseGame();
                    else{
                        PageReady=e.IsSuccess&&e.HttpStatusCode<300;RefreshBrowserTools();
                        Status.Text=Orbit.UnavailableNotice(SelectedPlace);
                        RecheckHiddenPage();
                    }
                    return;
                }
                if(!forwarded&&!e.IsSuccess)RevealPage();
                if(!forwarded){
                    PageReady=e.IsSuccess&&e.HttpStatusCode>=200&&e.HttpStatusCode<400;
                    RecheckHiddenPage();
                }
                Status.Text=e.IsSuccess?new Uri(core.Source).Host:NavigationResult(false,forwarded,e.WebErrorStatus);
                RefreshBrowserTools();
            };
            core.NewWindowRequested+=(s,e)=>{e.Handled=true;if(Trusted(e.Uri)||PlayerLink(e.Uri))core.Navigate(e.Uri);};
            core.LaunchingExternalUriScheme+=(s,e)=>{
                // Never send an external URI to a system handler or log a launch argument.
                e.Cancel=true;
                if(hold||released||cancelledIntent||!PlayerLink(e.Uri)||Orbit.Isolated){blockedId=activeNavigation;return;}
                bool authorized=false;
                try{
                    if(!LaunchOrigin(e.InitiatingOrigin,core.Source,directIntent,e.IsUserInitiated)){
                        DirectResult="origin";Status.Text="Запуск не подтверждён. Откройте игру кнопкой «Играть» в карточке.";RevealPage();return;
                    }
                    if(directIntent){
                        if(LaunchNumber>0)return;
                        if(nativeTarget==null&&!PlayAttempted){DirectResult="used";return;}
                        if(!PlayerTarget.GameSource(core.Source,requestedPlace)){DirectResult="place";Status.Text="Игра не совпадает с выбранной.";RevealPage();return;}
                    }
                    if(!e.Uri.StartsWith("roblox-player:",StringComparison.OrdinalIgnoreCase)){
                        DirectResult="shared";Status.Text="Roblox предложил общий вход приложения. Сеанс оставлен без изменений.";RevealPage();return;
                    }
                    if(!PlayerTarget.SingleProtocolArgument(e.Uri)){DirectResult="player-format";Status.Text="Неизвестный формат ссылки Player.";RevealPage();return;}
                    // Direct play pre-validates a publisher. A manual Play needs the same check.
                    if(nativeTarget==null)nativeTarget=PlayerTarget.Find(RequestedBuild);
                    if(nativeTarget==null){DirectResult="publisher";Status.Text=PublisherIssue;RevealPage();return;}
                    using(var verified=nativeTarget){
                        nativeTarget=null;
                        string why=AuthorizePlayer!=null?AuthorizePlayer():"Запуск недоступен";
                        if(!String.IsNullOrEmpty(why)){
                            blockedId=activeNavigation;if(directIntent)DirectResult="hold";RevealPage();Status.Text=why;return;
                        }
                        authorized=true;
                        using(var dispatched=verified.Dispatch(e.Uri,Party)){
                            if(dispatched==null)throw new InvalidOperationException();
                            if(Dispatched!=null)Dispatched(dispatched.Id,LoadMeter.Key(dispatched));
                        }
                    }
                    WebsiteLaunch=true;
                    DirectResult="sent";
                    LaunchNumber++;RefreshBrowserTools();
                    if(OnPlayerRequest!=null&&GamePage)OnPlayerRequest();
                }catch(Exception ex){
                    blockedId=activeNavigation;DirectResult="failed";
                    if(authorized&&DispatchFailure!=null)DispatchFailure(ex is PlayerTarget.RefusedBeforeStart);
                    RevealPage();Status.Text=ex is PlayerTarget.RefusedBeforeStart?
                        "Условия изменились. Player не запускался.":"Проверьте доступность Player.";
                }
            };
            core.DownloadStarting+=(s,e)=>{e.Cancel=true;Status.Text="Скачивание отключено";};
            if(fixture!=null)core.Navigate("https://orbit-fixture.invalid/games/index.html");else Go(destination);
            if(WindowState==WindowState.Minimized)await OptimizeWeb();
        }catch(Exception e){if(released)return;RevealPage();Status.Text="Ошибка WebView2";Status.ToolTip=e.Message;if(IsVisible&&fixture==null)Warn(e.Message);}
    }
    public void Go(string page){
        if(fixture!=null)return;
        if(hold||released){if(hold)Status.Text="Открытие на паузе";return;}
        destination=page;
        if(View.CoreWebView2!=null)View.CoreWebView2.Navigate("https://www.roblox.com/"+page);
    }
}
