using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;

partial class Browser {
    internal FrameworkElement BrowserToolbar {get;private set;}
    internal FrameworkElement BrowserGuide {get{return guideBar;}}
    internal static Browser ToolbarPreview(Profile p){
        if(!Orbit.Isolated||!Orbit.Headless||Orbit.Demo)throw new InvalidOperationException();
        return new Browser(p,"",null,null,true);
    }
    Button navBack,navForward,navRefresh,navHome,navLogin,navClose,zoomOut,zoomReset,zoomIn;
    Action fitToolbar;
    bool rateWarning;
    static readonly FontFamily Symbols=new FontFamily("Segoe MDL2 Assets");
    static TextBlock Symbol(string glyph,double size,string color){
        var icon=T(glyph,size,color);icon.FontFamily=Symbols;icon.TextAlignment=TextAlignment.Center;
        icon.Width=size+3;return icon;
    }
    sealed class SiteAction {
        internal TextBlock Icon,Label;
        internal void Compact(Button b,bool compact){
            Label.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            b.Padding=compact?new Thickness(4,0,4,0):new Thickness(10,0,10,0);
            b.Width=compact?32:Double.NaN;
        }
    }
    static Button SiteButton(string glyph,string label,Action action,string bg="Transparent",string fg="#D0D3E5"){
        var button=Btn("",action,bg,fg);
        var face=new SiteAction{Icon=Symbol(glyph,14,fg),Label=T(label,13,fg,true)};
        button.Content=Row(face.Icon,face.Label);button.Height=32;
        button.Tag=face;button.Margin=new Thickness(2,0,0,0);
        button.ToolTip=label;AutomationProperties.SetName(button,label);
        face.Compact(button,true);
        return button;
    }
    static void CompactSiteButton(Button b,bool compact){
        ((SiteAction)b.Tag).Compact(b,compact);
    }
    void RefreshBrowserTools(){
        if(released||pauseButton==null)return;
        var face=(SiteAction)pauseButton.Tag;
        string label=hold?"Снять паузу":"Пауза";
        face.Icon.Text=hold?"\uE768":"\uE769";face.Label.Text=label;
        face.Label.Foreground=face.Icon.Foreground=B(hold?"#FFE0A7":"#D7DAEB");
        pauseButton.Background=B(hold?"#483727":Line);
        AutomationProperties.SetName(pauseButton,label);
        pauseButton.ToolTip=hold?"Снять паузу запуска":"Пауза запуска для всех профилей";
        var core=View.CoreWebView2;
        bool ready=core!=null&&!hold;
        bool canMove=ready&&!directIntent;
        navBack.IsEnabled=canMove&&core.CanGoBack;
        navForward.IsEnabled=canMove&&core.CanGoForward;
        navRefresh.IsEnabled=canMove&&PageReady&&!cancelledIntent&&LaunchNumber==0;
        navHome.IsEnabled=navLogin.IsEnabled=!hold&&!directIntent;
        gameButton.IsEnabled=directButton.IsEnabled=!hold&&!directIntent&&!cancelledIntent&&LaunchNumber==0;
        RefreshPageZoom();
        if(fitToolbar!=null)fitToolbar();
    }
    static readonly int[] ZoomStops={50,67,75,80,90,100,110,125,133,150,175,200};
    internal static int NextZoom(int current,int direction){
        if(direction==0)return 100;
        return direction>0?ZoomStops.Where(x=>x>current).DefaultIfEmpty(200).First():
            ZoomStops.Where(x=>x<current).DefaultIfEmpty(50).Last();
    }
    void RefreshPageZoom(){
        if(released)return;
        bool ready=View.CoreWebView2!=null;
        int z=ready?(int)Math.Round(View.ZoomFactor*100):100;
        zoomReset.Content=z+"%";
        AutomationProperties.SetName(zoomReset,"Масштаб страницы "+z+"%. Сбросить до 100%");
        zoomIn.IsEnabled=ready&&z<200;
        zoomOut.IsEnabled=ready&&z>50;
        zoomReset.IsEnabled=ready;
    }
    internal void ChangePageZoom(int direction){
        if(released||WindowState==WindowState.Minimized||View.CoreWebView2==null)return;
        View.ZoomFactor=NextZoom((int)Math.Round(View.ZoomFactor*100),direction)/100.0;
        RefreshPageZoom();
    }
    void BrowserHistory(int step){
        if(released||hold||directIntent||View.CoreWebView2==null)return;
        var core=View.CoreWebView2;
        if(step<0&&core.CanGoBack)core.GoBack();
        if(step>0&&core.CanGoForward)core.GoForward();
        if(step==0&&PageReady&&!cancelledIntent&&LaunchNumber==0)core.Reload();
    }
    Border MakeBrowserToolbar(Profile p){
        var letter=T(String.IsNullOrEmpty(p.Name)?"?":p.Name.Substring(0,1).ToUpperInvariant(),14,"#E1D8FF",true);
        letter.HorizontalAlignment=HorizontalAlignment.Center;
        var avatar=Box(letter,"#403169",0,10);
        avatar.Width=avatar.Height=30;
        var alias=T("@"+p.Name,13,White,true);
        var identity=Row(avatar,alias);
        identity.ToolTip="Карточка Orbit   ·   @"+p.Name+"\nИмя на сайте может отличаться.";
        var divider=Box(null,"#343746",0,0);
        divider.Height=22;divider.Width=1;divider.Margin=new Thickness(14,0,10,0);
        navBack=SiteButton("\uE72B","Назад",()=>BrowserHistory(-1));
        navForward=SiteButton("\uE72A","Вперёд",()=>BrowserHistory(1));
        navRefresh=SiteButton("\uE72C","Обновить страницу",()=>BrowserHistory(0));
        navHome=SiteButton("\uE80F","Главная",()=>Go("home"));
        var nav=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var element in new FrameworkElement[]{identity,divider,navBack,navForward,navRefresh,navHome})nav.Children.Add(element);

        navLogin=SiteButton("\uE77B","Вход",()=>Go("login"),Line);
        gameButton=SiteButton("\uE7FC","К игре",()=>{if(currentPlace!="")Go("games/"+currentPlace);},Line);
        directButton=SiteButton("\uE768","Играть",delegate{if(currentPlace!="")Go("games/start?placeId="+currentPlace);},"#6952DF",White);
        directButton.ToolTip="Играть через сайт Roblox. Если откроется страница игры, нажмите Play.";
        pauseButton=SiteButton("\uE769","Пауза",delegate{if(Paused!=null)Paused();},Line);
        navClose=SiteButton("\uE8BB","Закрыть сайт",Close,"#342B53","#E2D9FF");
        navClose.ToolTip="Закрыть сайт и сохранить сеанс профиля";
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var button in new[]{navLogin,gameButton,directButton,pauseButton,navClose})actions.Children.Add(button);

        zoomOut=SiteButton("\uE738","Уменьшить страницу",()=>ChangePageZoom(-1));
        zoomIn=SiteButton("\uE710","Увеличить страницу",()=>ChangePageZoom(1));
        zoomReset=Btn("100%",()=>ChangePageZoom(0),"Transparent","#DBDDF0");
        zoomReset.Width=49;zoomReset.Height=30;zoomReset.FontSize=12;zoomReset.Padding=new Thickness(1);
        zoomReset.ToolTip="Сбросить масштаб страницы до 100%";
        var zoom=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var b in new[]{zoomOut,zoomReset,zoomIn}){
            b.Margin=new Thickness(0);b.Height=29;if(b!=zoomReset)b.Width=28;zoom.Children.Add(b);
        }
        var site=new DockPanel();
        var globe=Symbol("\uE774",14,Accent);globe.Margin=new Thickness(8,0,7,0);
        Put(site,globe,Dock.Left);Put(site,zoom,Dock.Right);
        Status.Margin=new Thickness(0,0,5,0);
        Status.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=Status});
        site.Children.Add(Status);
        var address=Box(site,"#101119",0,9);
        address.Height=34;address.BorderThickness=new Thickness(1);address.BorderBrush=B("#2C2F3D");
        address.VerticalAlignment=VerticalAlignment.Center;
        var grid=new DockPanel();
        Put(grid,nav,Dock.Left);Put(grid,actions,Dock.Right);grid.Children.Add(address);
        var bar=Box(grid,PanelBg,0,0);
        bar.Padding=new Thickness(14,9,13,9);
        bar.BorderBrush=B("#2B2D3B");bar.BorderThickness=new Thickness(0,0,0,1);
        int layout=-1;
        fitToolbar=delegate{
            double w=bar.ActualWidth>0?bar.ActualWidth:Width;
            bool game=currentPlace!="";
            int level=w<705?0:w<880?1:w<(game?1130:925)?2:w<1220?3:4;
            int state=level+10*(game?1:0)+20*(hold?1:0);
            if(state==layout)return;
            layout=state;
            bool tight=level<=1;
            CompactSiteButton(navLogin,level<3);
            CompactSiteButton(gameButton,level<3);
            CompactSiteButton(directButton,level<=1);
            CompactSiteButton(pauseButton,level<3);
            CompactSiteButton(navClose,level<2);
            foreach(Button b in actions.Children)b.Margin=new Thickness(tight?3:6,0,0,0);
            foreach(var b in new[]{navBack,navForward,navRefresh,navHome})b.Width=tight?27:32;
            zoomOut.Width=zoomIn.Width=tight?24:28;
            alias.MaxWidth=level==4?174:level==3?123:level==2?95:104;
            divider.Margin=tight?new Thickness(7,0,3,0):new Thickness(14,0,10,0);
            address.Margin=new Thickness(tight?4:12,0,tight?1:6,0);
            bar.Padding=tight?new Thickness(7,7,7,7):new Thickness(14,9,13,9);
            DockPanel.SetDock(nav,level==0?Dock.Top:Dock.Left);
            nav.Margin=level==0?new Thickness(0,0,0,5):new Thickness();
        };
        bar.SizeChanged+=delegate{fitToolbar();};
        SetTestGame(p.Place);RefreshBrowserTools();
        return bar;
    }
}
