using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Collections.Generic;

partial class Orbit {
    UniformGrid tileGrid;
    StackPanel views;
    TextBlock topCPU,topRAM,topWindows;
    static readonly string[] tileColors={"#A991FF","#66DFC1","#CFADFF","#8EB5FF","#E6A6D2","#FFCD8C","#7BD4EA"};
    static int ProfileHue(string key){int n=0;foreach(char ch in key)n=(n*31+ch)%tileColors.Length;return n;}
    new static TextBlock Icon(string code,double size=16,string color=Muted){
        var t=T(code,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");t.TextAlignment=TextAlignment.Center;
        t.Width=size+4;return t;
    }
    static Button IconButton(string glyph,string hint,Action click,string bg="Transparent",string fg=Muted,double size=15){
        var b=Btn("",click,bg,fg);b.Padding=new Thickness(7);b.Content=Icon(glyph,size,fg);b.ToolTip=hint;
        System.Windows.Automation.AutomationProperties.SetName(b,hint);return b;
    }
    static Button LabelButton(string code,string text,Action click,string bg,string color=White){
        var b=Btn("",click,bg,color);b.Content=Row(Icon(code,14,color),T(text,13,color,true));
        System.Windows.Automation.AutomationProperties.SetName(b,text);return b;
    }
    static Border Framed(UIElement element,string bg=PanelBg,int pad=14,int radius=12,string edge="#2A2D3A"){
        var card=Box(element,bg,pad,radius);card.BorderBrush=B(edge);card.BorderThickness=new Thickness(1);return card;
    }
    static string GlyphFor(string name){
        switch(name){
            case FarmTab:return "\uE9D5";
            case "Обзор":return "\uE80F";
            case "Все аккаунты":return "\uE716";
            case FiveTab:return "\uE8B1";
            case "Вместе":return "\uE902";
            case "В игре":return "\uE7F4";
            case "Избранное":return "\uE734";
            case "Игры":return "\uE7FC";
            case "Клиенты":return "\uE8A9";
            case "Нагрузка":return "\uE9D9";
            case "История":return "\uE81C";
            case "Тест игры":return "\uE9F9";
            default:return "\uE8B7";
        }
    }
    void Section(string name,int before=16){
        var t=T(name,11,"#838793",true);t.Margin=new Thickness(12,before,0,7);side.Children.Add(t);
    }
    void BuildViews(){
        views.Children.Clear();
        var art=LabelButton("\uE77B","Скины",SkinOptions,"Transparent",data.ShowSkins?"#D5C9FF":Muted);
        art.ToolTip="Настроить скины аккаунтов";
        art.Margin=new Thickness(0,0,6,0);views.Children.Add(art);
        var modes=Row();
        var names=new[]{"Сетка","Список","Компактно"};
        var icons=new[]{"\uE80A","\uE8FD","\uE700"};
        for(int i=0;i<3;i++){
            int idx=i;
            bool selected=idx==data.ViewMode;
            var b=IconButton(icons[i],names[i],delegate{data.ViewMode=idx;data.Compact=idx==2;Save();scroll.ScrollToTop();Draw();},selected?"#40365E":"Transparent",selected?"#EAE5FF":Muted,16);
            b.Width=34;b.Height=30;b.Padding=new Thickness(2);
            if(selected)System.Windows.Automation.AutomationProperties.SetItemStatus(b,"Выбрано");
            b.Margin=new Thickness(1,0,1,0);modes.Children.Add(b);
        }
        views.Children.Add(Framed(modes,"#151720",2,9));
    }
    void ResizeTiles(){
        if(tileGrid==null)return;
        double w=scroll.ViewportWidth>0?scroll.ViewportWidth:Math.Max(600,ActualWidth-276);
        int limit=Math.Min(8,Math.Max(2,tileGrid.Children.Count));
        tileGrid.Columns=Math.Max(2,Math.Min(limit,(int)((w+12)/296)));
    }
    Button ChooseCardPlace(Profile p,bool joined=false){
        var b=IconButton("\uE70D","Выбрать другую игру",()=>Play(p,true),joined?"Transparent":"#352D51","#E7DEFF",12);
        b.Width=34;b.Height=36;b.Padding=new Thickness(3);
        return b;
    }
    void FocusProfile(Profile p,string expected){
        if(Isolated||testingMode||closedApp)return;
        if(goodSnapshot&&expected!=null&&seen.ContainsKey(expected)){
            using(var batch=Players.Capture()){
                if(ConfirmProfileFocus(goodSnapshot,expected,LinkedKey(p),batch.Complete,stableKeys,
                    batch.Windows.Select(WindowKey).ToArray())&&!batch.Windows.Any(PlayerDialog)){
                    var win=batch.Windows.FirstOrDefault(w=>w.Id==seen[expected]&&WindowKey(w)==expected);
                    if(win!=null&&LoadMeter.ForegroundPid(win.MainWindowHandle)==win.Id&&!win.HasExited){
                        FocusGame(win);return;
                    }
                }
            }
        }
        notice.Text="Не удалось подтвердить окно Player. Обновляем список.";
        RequestFlowUpdate();
    }
    static string Relative(DateTime date){
        if(date==default(DateTime))return "Ещё не открывали";
        var delta=DateTime.UtcNow-date.ToUniversalTime();
        if(delta.TotalMinutes<1)return "Только что";
        if(delta.TotalHours<1)return (int)delta.TotalMinutes+" мин назад";
        if(delta.TotalDays<1)return (int)delta.TotalHours+" ч назад";
        return date.ToLocalTime().ToString("dd.MM.yyyy");
    }
    static Color Tint(string hex,byte alpha){
        Color c=((SolidColorBrush)B(hex)).Color;
        return Color.FromArgb(alpha,c.R,c.G,c.B);
    }
    Grid SkinStage(Profile p,string accent){
        var stage=new Grid{Width=108,Height=108,ClipToBounds=true};
        stage.Clip=new RectangleGeometry(new Rect(0,0,108,108),13,13);
        var field=new RadialGradientBrush(Tint(accent,64),Tint(accent,5)){RadiusX=.76,RadiusY=.72,Center=new Point(.48,.44),GradientOrigin=new Point(.48,.44)};
        field.Freeze();stage.Background=field;
        var shade=new Ellipse{Width=86,Height=11,Fill=new RadialGradientBrush(Tint("#000000",144),Tint("#000000",0)),
            VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,4)};
        stage.Children.Add(shade);
        var fallback=Box(T(Initials(p.Name),24,White,true),PanelBg,0,33);
        fallback.Width=fallback.Height=66;fallback.Background=new SolidColorBrush(Tint(accent,42));
        fallback.BorderThickness=new Thickness(1);fallback.BorderBrush=new SolidColorBrush(Tint(accent,80));
        ((TextBlock)fallback.Child).HorizontalAlignment=HorizontalAlignment.Center;
        stage.Children.Add(fallback);
        var image=new Image{Width=116,Height=116,Stretch=Stretch.Uniform,Margin=new Thickness(-4,-4,-4,-4),SnapsToDevicePixels=true,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        stage.Children.Add(image);
        PaintSkin(p,true,delegate(System.Windows.Media.Imaging.BitmapSource src){image.Source=src;fallback.Visibility=Visibility.Hidden;});
        return stage;
    }
    readonly Dictionary<string,Control> cardFocus=new Dictionary<string,Control>();
    void CardRedraw(string key){
        double y=scroll.VerticalOffset;
        Draw();scroll.ScrollToVerticalOffset(y);
        Control next;
        if(cardFocus.TryGetValue(key,out next))next.Focus();
    }
    CheckBox Mark(Profile profile,bool selected){
        var cb=new CheckBox{IsChecked=selected,Cursor=Cursors.Hand,ToolTip="Выбрать @"+profile.Name,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        System.Windows.Automation.AutomationProperties.SetName(cb,"Выбрать @"+profile.Name);
        cb.Click+=delegate{if(cb.IsChecked==true)marked.Add(profile.Key);else marked.Remove(profile.Key);CardRedraw(profile.Key);};
        cardFocus[profile.Key]=cb;
        return cb;
    }
    Button AccountStar(Profile p){
        var star=IconButton(p.Star?"\uE735":"\uE734",(p.Star?"Убрать из избранного @":"В избранное @")+p.Name,
            delegate{
                p.Star=!p.Star;try{Save();}catch{p.Star=!p.Star;throw;}CardRedraw("star:"+p.Key);
            },"Transparent",p.Star?"#FFCE6B":"#969AAF",14);
        cardFocus["star:"+p.Key]=star;
        return star;
    }
    Border AccountCard(Profile p){
        string linked=goodSnapshot?LinkedKey(p):null;
        bool chosen=marked.Contains(p.Key),web=sessions.ContainsKey(p.Key),client=linked!=null;
        string accent=tileColors[ProfileHue(p.Name.ToLowerInvariant())];
        string state=!goodSnapshot&&labels.ContainsValue(p.Key)?"Проверяем окно":client?(web?"Player и сайт":"Окно Player"):web?"Сайт открыт":p.Used==default(DateTime)?"Новый профиль":"Не запущен";
        string statusColor=client?Mint:web?"#A9C6FF":"#B4B9D0";
        var portrait=SkinStage(p,accent);
        var select=Mark(p,chosen);
        var star=AccountStar(p);
        var more=IconButton("\uE712","Настройки @"+p.Name,()=>Edit(p),"Transparent",Muted,15);
        star.Padding=more.Padding=new Thickness(4);
        var extra=Row(star,more);more.Margin=new Thickness(1,0,0,0);
        var header=new DockPanel();
        Put(header,select,Dock.Left);Put(header,extra,Dock.Right);
        string groupHue=p.Group==""?Muted:tileColors[ProfileHue(p.Group)];
        var groupText=T(GroupLabel(p.Group),12,groupHue,true);
        var tag=Box(groupText,Line,0,6);tag.HorizontalAlignment=HorizontalAlignment.Left;
        tag.Background=new SolidColorBrush(Tint(groupHue,24));tag.Padding=new Thickness(8,3,8,4);
        tag.Margin=new Thickness(6,0,6,0);tag.ToolTip=groupText.Text;header.Children.Add(tag);

        var info=new StackPanel{Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        var name=T("@"+p.Name,16,White,true);name.ToolTip=name.Text;
        name.TextWrapping=TextWrapping.Wrap;name.MaxHeight=44;
        Gap(info,name,0,6);
        var dot=Box(null,client||web?statusColor:"#767C95",0,3);
        dot.Width=dot.Height=6;dot.Margin=new Thickness(1,0,7,0);
        var line=new DockPanel();Put(line,dot,Dock.Left);line.Children.Add(T(state,12,statusColor));
        line.ToolTip=p.Used==default(DateTime)?"Профиль ещё не открывали":"Последнее открытие сайта   ·   "+Relative(p.Used);
        info.Children.Add(line);
        if(!String.IsNullOrWhiteSpace(p.Note)){
            var note=T(p.Note.Replace("\r"," ").Replace("\n"," "),12,"#CCC7E2");
            note.TextWrapping=TextWrapping.Wrap;note.MaxHeight=32;note.ToolTip=note.Text;
            Gap(info,note,7);
        }
        var identity=new DockPanel();Put(identity,portrait,Dock.Left);identity.Children.Add(info);
        var surface=Box(identity,PanelBg,0,13);
        var wash=new LinearGradientBrush(Tint(accent,20),Tint(accent,0),0);wash.Freeze();
        surface.Background=wash;
        string game=PlaceLabel(data,DefaultCardPlace(data,p));
        var meta=new DockPanel();
        var glyph=Icon("\uE7FC",14,Muted);glyph.Margin=new Thickness(2,0,8,0);
        Put(meta,glyph,Dock.Left);
        var launchLabel=T("Запуск",12,Muted);launchLabel.Margin=new Thickness(0,0,7,0);Put(meta,launchLabel,Dock.Left);
        meta.Children.Add(T(game,12,"#DDDFEF",true));
        meta.ToolTip="Игра для следующего запуска   ·   "+game;
        var body=new StackPanel();body.Children.Add(surface);Gap(body,meta,11,0);

        var site=LabelButton("\uE774",web?"К сайту":p.Used==default(DateTime)?"Войти":"Сайт",
            ()=>Open(p,p.Used==default(DateTime)?"login":"home"),Line);
        site.ToolTip=web?"Вернуться к открытой странице аккаунта":"Открыть сайт в отдельном профиле";
        var play=LabelButton(client?"\uE7F4":"\uE768",client?"На экран":"Играть",
            delegate{if(client)FocusProfile(p,linked);else Play(p);},"Transparent",client?Mint:White);
        play.ToolTip=client?"Развернуть привязанный Player":"Открыть в Player   ·   "+game;
        play.Padding=site.Padding=new Thickness(3,0,3,0);play.Height=site.Height=36;
        var choice=new DockPanel{IsEnabled=goodSnapshot};
        if(!client){
            var pick=ChooseCardPlace(p,true);
            Put(choice,pick,Dock.Right);
            var divider=Box(null,"#4DFFFFFF",0,0);divider.Width=1;divider.Height=18;
            Put(choice,divider,Dock.Right);
            var triangle=new Path{Data=Geometry.Parse("M 1,1 Q 1,0 2,0.5 L 10,5.3 Q 11,6 10,6.7 L 2,11.5 Q 1,12 1,11 Z"),Fill=B(White),Width=11,Height=12,VerticalAlignment=VerticalAlignment.Center};
            play.Content=Row(triangle,T("Играть",13,White,true));
        }
        choice.Children.Add(play);
        var action=Box(choice,client?"#1D433D":chosen?"#7357EB":"#514094",0,9);
        var buttons=new Grid();
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(36,GridUnitType.Star)});
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(64,GridUnitType.Star)});
        Grid.SetColumn(action,2);buttons.Children.Add(site);buttons.Children.Add(action);

        var content=new DockPanel();
        header.Margin=new Thickness(0,0,0,10);Put(content,header,Dock.Top);
        buttons.Margin=new Thickness(0,12,0,0);Put(content,buttons,Dock.Bottom);
        content.Children.Add(body);
        var border=Framed(content,chosen?"#24203A":"#161820",12,14,chosen?Accent:"#2A2D3A");
        border.Margin=new Thickness(6,6,6,6);
        border.MouseEnter+=delegate{if(!chosen)border.BorderBrush=B("#565D77");};
        border.MouseLeave+=delegate{if(!chosen)border.BorderBrush=B("#2A2D3A");};
        portrait.Cursor=Cursors.Hand;portrait.ToolTip=select.ToolTip;
        portrait.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
            if(e.Handled)return;e.Handled=true;
            if(!marked.Add(p.Key))marked.Remove(p.Key);CardRedraw(p.Key);
        };
        return border;
    }
}
