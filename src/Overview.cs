using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

partial class Orbit {
    TextBlock overviewCPU,overviewFree,overviewPlayers,overviewGame,overviewStatus,overviewInfo;
    Button overviewAction;
    OverviewChart overviewChart;
    string overviewLastGame="",overviewPlace="";
    bool overviewPlaying;

    void Overview(){
        sub.Text="Избранных аккаунтов   "+data.Profiles.Count(p=>p.Star)+"     ·     Открыто на сайте   "+sessions.Count;
        if(data.Profiles.Count>0){
            add.Content="＋  Аккаунт";
            add.Visibility=Visibility.Visible;
        }
        var layout=new Grid{MinHeight=320,MaxHeight=790};
        layout.SetBinding(HeightProperty,new Binding("ViewportHeight"){Source=scroll});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(36,GridUnitType.Star),MinHeight=125});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(14)});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(64,GridUnitType.Star)});
        layout.Children.Add(OverviewHero());
        var panels=new Grid();
        panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(51,GridUnitType.Star)});
        panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
        panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(49,GridUnitType.Star)});
        panels.Children.Add(OverviewAccounts());
        var system=OverviewResources();
        Grid.SetColumn(system,2);panels.Children.Add(system);
        Grid.SetRow(panels,2);layout.Children.Add(panels);
        cards.Children.Add(layout);
        RefreshOverview();
    }
    void RefreshOverview(){
        // Only a confirmed connection can update the last game for this Orbit session.
        if(tab!="Обзор"&&gameLinks.Count==0)return;
        var connected=gameLinks.Where(g=>ServerConfirmed(g.Key)).OrderByDescending(g=>g.Value.Since).ToArray();
        if(connected.Length>0)overviewLastGame=connected[0].Value.Place;
        if(tab!="Обзор"||overviewCPU==null||WindowState==WindowState.Minimized)return;
        var preferred=connected.FirstOrDefault(g=>g.Key==primaryKey).Value;
        overviewPlaying=connected.Length>0;
        overviewPlace=preferred!=null?preferred.Place:overviewLastGame!=""?overviewLastGame:Storage.Place(data.QuickPlace);
        if(overviewPlace=="")overviewPlace=Bee;
        overviewGame.Text=PlaceLabel(data,overviewPlace);
        overviewGame.ToolTip=overviewGame.Text+"   ·   Place ID "+overviewPlace;
        overviewStatus.Text=overviewPlaying?"СЕЙЧАС В ИГРЕ":overviewLastGame!=""?"ПОСЛЕДНЯЯ ИГРА":"ИГРА ПО УМОЛЧАНИЮ";
        overviewStatus.Foreground=B(overviewPlaying?Mint:"#C7B5FF");
        overviewInfo.Text=overviewPlaying?"Активных подключений   "+connected.Count(g=>g.Value.Place==overviewPlace)
            :seen.Count>0?"Открыт Player   ·   Игра не подтверждена":overviewLastGame!=""?"За текущий сеанс Orbit":"Place ID   "+overviewPlace;
        overviewAction.Content=overviewPlaying?"Управление игрой":plan!=null?"К запуску":seen.Count>0?"Окна Player":data.Profiles.Count==0?"Добавить аккаунт":"Выбрать аккаунт";
        overviewCPU.Text=cpuNow.Text;overviewCPU.Foreground=cpuNow.Foreground;
        overviewFree.Text=ramNow.Text;overviewFree.Foreground=ramNow.Foreground;
        overviewPlayers.Text=seen.Count.ToString();
        overviewChart.Update(livePoints);
    }
    void OverviewSetup(){
        if(plan!=null){Navigate("Вместе");return;}
        if(overviewPlaying||seen.Count>0){Navigate("В игре");return;}
        if(data.Profiles.Count==0){Add();return;}
        var match=data.Games.FirstOrDefault(g=>g.Id==overviewPlace);
        LibraryProfiles(match??new Game{Id=overviewPlace,Title=PlaceLabel(data,overviewPlace)});
    }
    FrameworkElement OverviewHero(){
        var section=new Grid();
        section.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55,GridUnitType.Star)});
        section.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45,GridUnitType.Star)});
        var art=new Image{Source=OverviewPlanet(),Stretch=Stretch.Uniform,IsHitTestVisible=false};
        Grid.SetColumn(art,1);section.Children.Add(art);
        overviewStatus=T("",12,"#C7B5FF",true);
        overviewGame=T("",32,White,true);
        overviewInfo=T("",13,"#BFB9D8");
        overviewAction=Btn("",OverviewSetup,Accent,"#19102E");
        var games=Btn("Все игры",()=>Navigate("Игры"),"#3B335A","#EFEAFF");
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(26,0,0,0)};
        text.Children.Add(Row(Icon(GlyphFor("Игры"),16,"#C7B5FF"),overviewStatus));
        Gap(text,overviewGame,6,1);
        text.Children.Add(overviewInfo);
        var actions=Row(overviewAction,games);
        Gap(text,actions,19);
        section.SizeChanged+=delegate{
            bool compact=section.ActualHeight<175;
            overviewInfo.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            overviewGame.FontSize=compact||section.ActualWidth<770?26:32;
            actions.Margin=new Thickness(0,compact?12:19,0,0);
        };
        section.Children.Add(text);
        var hero=Framed(section,PanelBg,0,16,"#433862");
        hero.Background=new LinearGradientBrush(Tint("#211D34",255),Tint("#30244E",255),12);
        return hero;
    }
    static Button OverviewLink(string label,Action action){
        var b=Btn(label,action,"Transparent","#C4B4FF");
        b.FontSize=13;b.Padding=new Thickness(6,5,6,5);return b;
    }
    FrameworkElement OverviewAccounts(){
        var panel=new DockPanel();
        var heading=T("Аккаунты",17,White,true);
        var skins=OverviewLink("Скины",SkinOptions);
        var all=OverviewLink("Все  →",()=>Navigate("Все аккаунты"));
        var links=Row(skins,all);
        Put(panel,Split(heading,links),Dock.Top);
        if(data.Profiles.Count==0){
            links.Visibility=Visibility.Collapsed;
            var hint=Col(Icon(GlyphFor("Все аккаунты"),27,Accent),T("Пока нет аккаунтов",16,White,true),
                Wrapped("Добавьте аккаунт, чтобы выбирать его здесь.",13));
            foreach(FrameworkElement element in hint.Children)element.HorizontalAlignment=HorizontalAlignment.Center;
            ((TextBlock)hint.Children[2]).TextAlignment=TextAlignment.Center;
            panel.Children.Add(hint);
        }else{
            var list=new UniformGrid{Columns=1,Margin=new Thickness(0,6,0,0)};
            var current=data.Profiles.OrderByDescending(p=>labels.ContainsValue(p.Key))
                .ThenByDescending(p=>p.Star).ThenByDescending(p=>p.Used).Take(6);
            foreach(var p in current)list.Children.Add(OverviewAccount(p));
            var area=new Grid();area.Children.Add(list);
            area.SizeChanged+=delegate{
                double available=Math.Max(0,area.ActualHeight-6);
                int count=Math.Max(1,Math.Min(list.Children.Count,(int)(available/52)));
                list.MaxHeight=71*count;
                list.VerticalAlignment=available>list.MaxHeight?VerticalAlignment.Top:VerticalAlignment.Stretch;
                for(int i=0;i<list.Children.Count;i++)
                    list.Children[i].Visibility=i<count?Visibility.Visible:Visibility.Collapsed;
            };
            panel.Children.Add(area);
        }
        return Framed(panel,PanelBg,16,14,"#2A2D3A");
    }
    FrameworkElement OverviewAccount(Profile p){
        bool running=labels.ContainsValue(p.Key);
        var item=Btn("",delegate{
            Navigate("Все аккаунты");search.Text=p.Name;
        },"Transparent");
        item.ToolTip="Найти @"+p.Name+" в аккаунтах";
        System.Windows.Automation.AutomationProperties.SetName(item,(string)item.ToolTip);
        item.VerticalAlignment=VerticalAlignment.Stretch;item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        item.Padding=new Thickness(2,2,6,2);
        var line=new DockPanel();
        var avatar=Avatar(p,37);avatar.Margin=new Thickness(0,0,11,0);Put(line,avatar,Dock.Left);
        Put(line,Icon("\uE76C",12,Muted),Dock.Right);
        if(p.Star){
            var star=Icon("\uE735",14,Accent);star.Margin=new Thickness(6,0,12,0);
            star.ToolTip="Избранное";Put(line,star,Dock.Right);
        }
        var detail=running?"Окно Player":sessions.ContainsKey(p.Key)?"Сайт открыт":String.IsNullOrEmpty(p.Group)?"Без группы":p.Group;
        var names=Col(T("@"+p.Name,14,White,true),T(detail,12,running?Mint:Muted));
        ((FrameworkElement)names.Children[1]).Margin=new Thickness(0,1,0,0);
        line.Children.Add(names);item.Content=line;
        return item;
    }
    FrameworkElement OverviewResources(){
        var panel=new DockPanel();
        Put(panel,Split(T("Ресурсы",17,White,true),OverviewLink("Нагрузка  →",()=>Navigate("Нагрузка"))),Dock.Top);
        overviewCPU=T("",21,White,true);overviewFree=T("",21,White,true);overviewPlayers=T("",21,White,true);
        var metrics=new Grid{Margin=new Thickness(0,13,0,13)};
        panel.SizeChanged+=delegate{
            double spacing=panel.ActualHeight<180?6:13;
            metrics.Margin=new Thickness(0,spacing,0,spacing);
        };
        metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(27,GridUnitType.Star)});
        metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45,GridUnitType.Star)});
        metrics.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28,GridUnitType.Star)});
        metrics.Children.Add(Col(T("CPU",12,Muted),overviewCPU));
        var memory=Col(T("Свободно ОЗУ",12,Muted),overviewFree);
        Grid.SetColumn(memory,1);metrics.Children.Add(memory);
        var playersLink=OverviewLink("",()=>Navigate("Клиенты"));
        playersLink.HorizontalContentAlignment=HorizontalAlignment.Left;
        playersLink.Padding=new Thickness(0);playersLink.ToolTip="Перейти к клиентам";
        playersLink.Content=Col(T("Окна Player",12,Muted),overviewPlayers);
        Grid.SetColumn(playersLink,2);metrics.Children.Add(playersLink);
        Put(panel,metrics,Dock.Top);
        overviewChart=new OverviewChart();
        var legend=Split(Row(T("●  CPU ПК",12,Accent),T("●  Player",12,Mint)),overviewChart.Duration);
        legend.Margin=new Thickness(0,10,0,0);Put(panel,legend,Dock.Bottom);
        panel.Children.Add(overviewChart);
        return Framed(panel,PanelBg,16,14,"#2A2D3A");
    }
}
