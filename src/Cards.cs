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
        var art=LabelButton("\uE77B","Скины",SkinOptions,Line,data.ShowSkins?"#D5C9FF":Muted);
        art.ToolTip="Настроить скины аккаунтов";
        art.Margin=new Thickness(0,0,6,0);views.Children.Add(art);
        var names=new[]{"Сетка","Список","Компактно"};
        var icons=new[]{"\uE80A","\uE8FD","\uE700"};
        for(int i=0;i<3;i++){
            int idx=i;
            bool selected=idx==data.ViewMode;
            var b=IconButton(icons[i],names[i],delegate{data.ViewMode=idx;data.Compact=idx==2;Save();scroll.ScrollToTop();Draw();},selected?"#40365E":"Transparent",selected?"#EAE5FF":Muted,16);
            b.Margin=new Thickness(1);views.Children.Add(b);
        }
    }
    void ResizeTiles(){
        if(tileGrid==null)return;
        double w=scroll.ViewportWidth>0?scroll.ViewportWidth:Math.Max(600,ActualWidth-276);
        int limit=Math.Min(6,tileGrid.Children.Count);
        tileGrid.Columns=Math.Max(2,Math.Min(limit,(int)((w+12)/296)));
    }
    Button ChooseCardPlace(Profile p,bool joined=false){
        var b=IconButton("\uE70D","Выбрать другую игру",()=>Play(p,true),joined?"Transparent":"#352D51","#E7DEFF",12);
        b.Width=34;b.Height=36;b.Padding=new Thickness(3);
        return b;
    }
    void FocusProfile(Profile p){
        var all=Players.Windows();
        try{
            var win=all.FirstOrDefault(w=>labels.ContainsKey(WindowKey(w))&&labels[WindowKey(w)]==p.Key);
            if(win!=null)FocusGame(win);else {UpdatePlayers();Draw();}
        }finally{foreach(var w in all)w.Dispose();}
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
        var stage=new Grid{Width=99,Height=106,ClipToBounds=true};
        stage.Clip=new RectangleGeometry(new Rect(0,0,99,106),11,11);
        stage.Background=new LinearGradientBrush(Tint(accent,90),Tint(accent,15),65);
        var glow=new Ellipse{Width=120,Height=120,Fill=new RadialGradientBrush(Tint(accent,104),Tint(accent,0)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        stage.Children.Add(glow);
        var halo=new Ellipse{Width=98,Height=48,Stroke=new SolidColorBrush(Tint(accent,100)),StrokeThickness=1.2,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-36)};
        stage.Children.Add(halo);
        var satellite=Box(null,accent,0,3);
        satellite.Height=satellite.Width=5;satellite.HorizontalAlignment=HorizontalAlignment.Right;satellite.VerticalAlignment=VerticalAlignment.Top;
        satellite.Margin=new Thickness(0,16,14,0);stage.Children.Add(satellite);
        var baseLine=new Ellipse{Width=70,Height=11,Fill=new RadialGradientBrush(Tint("#000000",130),Tint("#000000",0)),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,4)};
        stage.Children.Add(baseLine);
        var fallback=Col(T(Initials(p.Name),26,White,true));
        fallback.HorizontalAlignment=HorizontalAlignment.Center;stage.Children.Add(fallback);
        var image=new Image{Width=121,Height=121,Stretch=Stretch.Uniform,Margin=new Thickness(-11,-4,-11,-11),SnapsToDevicePixels=true,IsHitTestVisible=false};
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
        bool chosen=marked.Contains(p.Key),web=sessions.ContainsKey(p.Key),client=labels.ContainsValue(p.Key);
        string accent=tileColors[ProfileHue(p.Name.ToLowerInvariant())];
        string state=client?(web?"Player и сайт":"Окно Player"):web?"Сайт открыт":p.Used==default(DateTime)?"Новый профиль":Relative(p.Used);
        string statusColor=client?Mint:web?"#A9C6FF":Muted;
        var portrait=SkinStage(p,accent);
        var select=Mark(p,chosen);
        var star=AccountStar(p);
        var more=IconButton("\uE712","Настройки @"+p.Name,()=>Edit(p),"Transparent",Muted,15);
        star.Padding=more.Padding=new Thickness(4);
        var extra=Row(star,more);more.Margin=new Thickness(1,0,0,0);
        var header=new DockPanel();
        Put(header,select,Dock.Left);Put(header,extra,Dock.Right);
        var name=T("@"+p.Name,16,White,true);name.ToolTip=name.Text;name.TextWrapping=TextWrapping.Wrap;
        name.Margin=new Thickness(6,0,5,0);
        header.Children.Add(name);

        var info=new StackPanel{Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        string groupHue=p.Group==""?Muted:tileColors[ProfileHue(p.Group)];
        var groupText=T(p.Group==""?"Без группы":p.Group,12,groupHue,true);
        groupText.TextWrapping=TextWrapping.Wrap;groupText.MaxHeight=34;
        var tag=Box(groupText,Line,0,6);tag.HorizontalAlignment=HorizontalAlignment.Left;
        tag.Background=new SolidColorBrush(Tint(groupHue,30));tag.Padding=new Thickness(8,3,8,4);
        tag.ToolTip=groupText.Text;Gap(info,tag,0,9);
        var dot=Box(null,client||web?statusColor:"#767C95",0,3);
        dot.Width=dot.Height=6;dot.Margin=new Thickness(1,0,7,0);
        var line=new DockPanel();Put(line,dot,Dock.Left);line.Children.Add(T(state,13,statusColor,true));
        Gap(info,line,0,7);
        string game=PlaceLabel(data,DefaultCardPlace(data,p));
        bool note=p.Note.Trim().Length>0;
        var detail=T(note?p.Note.Replace("\r"," ").Replace("\n"," "):game,12,Muted);
        detail.TextWrapping=TextWrapping.Wrap;detail.MaxHeight=34;detail.ToolTip=detail.Text;
        var meta=new DockPanel();
        var glyph=Icon(note?"\uE70F":"\uE7FC",13,Muted);glyph.Margin=new Thickness(0,0,5,0);
        Put(meta,glyph,Dock.Left);meta.Children.Add(detail);info.Children.Add(meta);
        var identity=new DockPanel();Put(identity,portrait,Dock.Left);identity.Children.Add(info);

        var site=LabelButton("\uE774",web?"К сайту":p.Used==default(DateTime)?"Войти":"Сайт",
            ()=>Open(p,p.Used==default(DateTime)?"login":"home"),Line);
        site.ToolTip=web?"Вернуться к открытой странице аккаунта":"Открыть сайт в отдельном профиле";
        var play=LabelButton(client?"\uE7F4":"\uE768",client?"На экран":"Играть",
            delegate{if(client)FocusProfile(p);else Play(p);},"Transparent",client?Mint:White);
        play.ToolTip=client?"Развернуть привязанный Player":"Открыть в Player   ·   "+game;
        play.Padding=site.Padding=new Thickness(3,0,3,0);play.Height=site.Height=36;
        var choice=new DockPanel();
        if(!client){
            var pick=ChooseCardPlace(p,true);
            Put(choice,pick,Dock.Right);
            var divider=Box(null,"#4DFFFFFF",0,0);divider.Width=1;divider.Height=18;
            Put(choice,divider,Dock.Right);
            var triangle=new Path{Data=Geometry.Parse("M 1,1 Q 1,0 2,0.5 L 10,5.3 Q 11,6 10,6.7 L 2,11.5 Q 1,12 1,11 Z"),Fill=B(White),Width=11,Height=12,VerticalAlignment=VerticalAlignment.Center};
            play.Content=Row(triangle,T("Играть",13,White,true));
        }
        choice.Children.Add(play);
        var action=Box(choice,client?"#1D433D":chosen?"#674CD1":"#483978",0,9);
        var buttons=new Grid();
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(41,GridUnitType.Star)});
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
        buttons.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(59,GridUnitType.Star)});
        Grid.SetColumn(action,2);buttons.Children.Add(site);buttons.Children.Add(action);

        var content=new DockPanel();
        header.Margin=new Thickness(0,0,0,10);Put(content,header,Dock.Top);
        buttons.Margin=new Thickness(0,12,0,0);Put(content,buttons,Dock.Bottom);
        content.Children.Add(identity);
        var border=Framed(content,chosen?"#25213D":PanelBg,12,14,chosen?Accent:"#2A2D3A");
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
