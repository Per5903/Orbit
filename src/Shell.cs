using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    const string FarmTab="Ферма";
    readonly Border tabsFrame=new Border();
    StackPanel windowActions;
    string builtSection="";
    int sidebarCount=-1;
    ScrollViewer menuViewport;
    static string MainSection(string pageName){
        switch(pageName){
            case "Группы":case "Группа":case "Избранное":return "Все аккаунты";
            case "Вместе":return "Игры";
            case FiveTab:return FarmTab;
            case "Клиенты":return "В игре";
            case "История":case "Тест игры":return "Нагрузка";
            default:return pageName;
        }
    }
    void RefreshWatermark(){
        if(watermark==null)return;
        var hint=tab==FarmTab?"Ник, группа или задача":"Ник, группа или заметка";
        watermark.Text=search.ActualWidth>270?hint+"    ·    Ctrl + F":search.ActualWidth>145?"Найти аккаунт":"Поиск";
        search.ToolTip=hint+"    ·    Ctrl + F";
        System.Windows.Automation.AutomationProperties.SetName(search,hint);
    }
    static string GroupLabel(string value){return String.IsNullOrEmpty(value)?"Без группы":value;}
    FrameworkElement BuildSidebar(){
        var sidebar=new DockPanel{Width=186};
        var logo=Brand();logo.Margin=new Thickness(9,3,0,18);Put(sidebar,logo,Dock.Top);
        topCPU=T("—",13,White,true);topRAM=T("—",13,White,true);topWindows=T("0",12,Muted,true);
        var mini=IconButton("\uE8A7","Мини-окно   ·   Ctrl + M",MiniMonitor,"Transparent",Muted);
        mini.Padding=new Thickness(4);
        var panel=Col(Split(Row(Icon("\uE9D9",14,Accent),T("Система",13,White,true)),mini),
            Split(T("Процессор",12,Muted),topCPU),Split(T("Свободно",12,Muted),topRAM));
        var system=Framed(panel,"#191B26",0,10,"#2A2C3B");system.Padding=new Thickness(12,7,9,11);
        system.ToolTip="Загрузка процессора и доступная оперативная память";
        var limits=LabelButton("\uE713","Лимиты",Settings,"Transparent",Muted);
        limits.HorizontalContentAlignment=HorizontalAlignment.Left;limits.ToolTip="Настройки производительности";
        var help=IconButton("\uE897","Помощь и сочетания клавиш",Help,"Transparent",Muted,16);
        help.Padding=new Thickness(9);var footer=Col(system,Split(limits,help));
        Put(sidebar,footer,Dock.Bottom);
        menuViewport=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        sidebar.Children.Add(menuViewport);
        return new Border{Child=sidebar,Background=B("#11121B"),BorderBrush=B("#232532"),BorderThickness=new Thickness(0,0,1,0),Padding=new Thickness(13,13,13,9)};
    }
    void RefreshSidebarMeter(){
        topCPU.Text=cpuNow.Text;topRAM.Text=ramNow.Text;topWindows.Text=seen.Count.ToString();
        topWindows.Foreground=B(seen.Count>0?Mint:"#B3B7CB");
    }
    void Nav(string target,string label,TextBlock count=null){
        bool active=builtSection==target;
        var b=Btn("",()=>Navigate(target),active?"#332B4F":"Transparent");
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(11,7,10,7);b.Height=39;
        var content=new DockPanel();
        var glyph=Icon(GlyphFor(target),16,active?"#D1C0FF":"#A4AAC2");
        glyph.Margin=new Thickness(0,0,11,0);Put(content,glyph,Dock.Left);
        if(count!=null){
            var total=Box(count,active?"#4A3E6C":"#232634",0,6);
            total.Padding=new Thickness(6,1,6,2);total.VerticalAlignment=VerticalAlignment.Center;Put(content,total,Dock.Right);
        }
        content.Children.Add(T(label,14,active?"#EFEAFF":"#B9BED3",active));
        b.Content=content;AutomationProperties.SetName(b,label);
        Gap(side,b,1,2);
    }
    void Sidebar(){
        var next=MainSection(tab);
        if(builtSection==next&&sidebarCount==data.Profiles.Count)return;
        builtSection=next;sidebarCount=data.Profiles.Count;
        side.Children.Clear();
        // Detach the live counter before moving it into the new active navigation row.
        var old=topWindows.Parent as Border;if(old!=null)old.Child=null;
        Section("МЕНЮ",0);
        Nav("Обзор","Обзор");
        Nav("Все аккаунты","Аккаунты",T(sidebarCount.ToString(),12,next=="Все аккаунты"?"#E2DAFF":"#B3B7CB",true));
        Nav("Игры","Игры");Nav(FarmTab,FarmTab);
        Section("МОНИТОРИНГ",18);
        Nav("В игре","Окна Player",topWindows);Nav("Нагрузка","Нагрузка");
    }
    void TabLink(StackPanel row,string target,string caption){
        bool active=target==tab||target=="Группы"&&tab=="Группа";
        var b=Btn(caption,()=>Navigate(target),active?"#383054":"Transparent",active?"#ECE6FF":"#B2B7CF");
        b.Padding=new Thickness(13,5,13,6);b.FontSize=13;b.MinHeight=31;
        b.Margin=new Thickness(0,0,3,0);row.Children.Add(b);
        if(active)AutomationProperties.SetItemStatus(b,"Выбрано");
    }
    void AccountTab(StackPanel row,string target,string caption,int count){
        bool active=target==tab||target=="Группы"&&tab=="Группа";
        var b=Btn("",()=>Navigate(target),"Transparent");
        b.Padding=new Thickness(9,5,9,7);
        var badge=Box(T(count.ToString(),11,active?"#E8E1FF":"#BDC2D7",true),active?"#423769":"#222431",0,6);
        badge.Padding=new Thickness(7,2,7,3);
        b.Content=Row(T(caption,14,active?White:Muted,true),badge);
        AutomationProperties.SetName(b,caption+"   "+count);
        if(active)AutomationProperties.SetItemStatus(b,"Выбрано");
        row.Children.Add(new Border{Child=b,BorderThickness=new Thickness(0,0,0,2),
            BorderBrush=B(active?Accent:"Transparent"),Margin=new Thickness(0,0,11,0)});
    }
    void SectionTabs(){
        windowActions.Visibility=tab=="Клиенты"?Visibility.Visible:Visibility.Collapsed;
        tabsFrame.Child=null;tabsFrame.Visibility=Visibility.Collapsed;
        var row=Row();
        var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        switch(MainSection(tab)){
            case "Все аккаунты":
                AccountTab(row,"Все аккаунты","Все",data.Profiles.Count);
                AccountTab(row,"Избранное","Избранное",data.Profiles.Count(p=>p.Star));
                AccountTab(row,"Группы","Группы",data.Profiles.Select(p=>p.Group??"").Distinct(StringComparer.OrdinalIgnoreCase).Count());
                if(group!=null)right.Children.Add(Btn("Все группы",()=>Navigate("Группы"),"Transparent",Accent));
                break;
            case "Игры":TabLink(row,"Игры","Библиотека");TabLink(row,"Вместе","Вместе");break;
            case FarmTab:TabLink(row,FarmTab,"Задачи");TabLink(row,FiveTab,"Мультизапуск");if(tab==FarmTab)FarmLinks(right);break;
            case "В игре":TabLink(row,"В игре","В игре");TabLink(row,"Клиенты","Клиенты и журнал");break;
            case "Нагрузка":TabLink(row,"Нагрузка","Монитор");TabLink(row,"Тест игры","Тест игры");TabLink(row,"История","История");break;
            default:return;
        }
        tabsFrame.Child=Split(row,right);tabsFrame.Visibility=Visibility.Visible;
        tabsFrame.BorderThickness=new Thickness(0,0,0,1);tabsFrame.BorderBrush=B("#252733");
        tabsFrame.Padding=MainSection(tab)=="Все аккаунты"?new Thickness():new Thickness(0,0,0,10);tabsFrame.Margin=new Thickness(0,0,0,13);
    }
    void GroupsPage(){
        var groups=data.Profiles.GroupBy(p=>p.Group??"",StringComparer.OrdinalIgnoreCase)
            .OrderBy(g=>String.IsNullOrEmpty(g.Key)).ThenBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase).ToList();
        sub.Text="Групп   "+groups.Count(g=>g.Key!="")+"     ·     Без группы   "+data.Profiles.Count(p=>String.IsNullOrEmpty(p.Group));
        var create=LabelButton("\uE710","Создать группу",NewGroup,"#6952DF");create.IsEnabled=data.Profiles.Count>0;
        Put(tools,create,Dock.Right);
        tools.Children.Add(T("Выберите группу, чтобы увидеть её карточки.",13,Muted));
        if(groups.Count==0){Empty("Сначала добавьте аккаунт","Назначьте ему группу в настройках профиля.","Добавить аккаунт",Add);return;}
        var grid=new UniformGrid{Columns=2,Margin=new Thickness(-5)};
        foreach(var g in groups){
            string key=g.Key;var list=g.ToList();
            var name=T(GroupLabel(key),16,White,true);name.ToolTip=name.Text;
            var folder=Box(Icon("\uE8B7",19,key==""?Muted:tileColors[ProfileHue(key)]),"#242636",9,10);
            folder.VerticalAlignment=VerticalAlignment.Center;
            var info=Split(Col(name,T("Аккаунты   "+list.Count+"      ·      Избранное   "+list.Count(p=>p.Star),12,Muted)),
                IconButton("\uE76C","Открыть группу",()=>Navigate("Группа",key),"Transparent",Accent,16));
            folder.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(folder,Dock.Left);info.Children.Insert(0,folder);
            var team=Row();
            foreach(var p in list.Take(5)){
                var avatar=Avatar(p,28);avatar.ToolTip="@"+p.Name;avatar.Margin=new Thickness(0,0,5,0);team.Children.Add(avatar);
            }
            if(list.Count>5)team.Children.Add(T("+"+(list.Count-5),12,Muted,true));
            var edit=Btn("К задачам",()=>FarmSelection(list),"#302940","#D4C7FF");
            edit.Padding=new Thickness(10,6,10,6);edit.FontSize=13;
            var bottom=Split(team,edit);var card=Col(info,bottom);bottom.Margin=new Thickness(0,16,0,0);
            var panel=Framed(card);panel.Margin=new Thickness(5);grid.Children.Add(panel);
        }
        cards.Children.Add(grid);
    }
    void NewGroup(){
        var f=new Form(this,"Создать группу","Выбранные карточки перейдут в эту группу. У каждой карточки может быть одна группа.");
        var name=f.Input("Название","",40);PreventSecretPaste(f,name,false);
        var picked=new HashSet<string>();
        var column=new StackPanel();
        foreach(var p in data.Profiles.OrderBy(p=>p.Name)){
            var box=new CheckBox{Content="@"+p.Name+"   ·   "+GroupLabel(p.Group),Foreground=B(White),Margin=new Thickness(0,5,0,5)};
            box.Click+=delegate{if(box.IsChecked==true)picked.Add(p.Key);else picked.Remove(p.Key);};column.Children.Add(box);
        }
        Gap(f.Body,new ScrollViewer{Content=column,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},13);
        if(f.Run(delegate{
            string next=name.Text.Trim();
            if(next.Length==0||Storage.Sensitive(next)){f.Warn("Укажите название без данных входа.");return false;}
            if(picked.Count==0){f.Warn("Выберите хотя бы одну карточку.");return false;}
            if(data.Profiles.Any(p=>String.Equals(p.Group,next,StringComparison.OrdinalIgnoreCase))){f.Warn("Такая группа уже есть. Чтобы добавить к ней аккаунты, выберите их в «Аккаунтах» и нажмите «Действия».");return false;}
            return ChangeFarm(data.Profiles.Where(p=>picked.Contains(p.Key)).ToList(),p=>p.Group=next,"Создана группа");
        },"Создать"))Navigate("Группа",name.Text.Trim());
    }
}
