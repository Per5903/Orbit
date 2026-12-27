using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    sealed class FiveTile {
        public Profile Account;
        public Border Frame,Indicator;
        public TextBlock State,Cpu,Memory;
    }
    readonly List<FiveTile> fiveTiles=new List<FiveTile>();

    static TextBlock FiveCentered(string text,double size,string color,bool bold=true){
        var line=T(text,size,color,bold);
        line.TextAlignment=TextAlignment.Center;
        return line;
    }
    Grid FivePortrait(int slot,Profile account){
        string hue=account==null?"#555873":tileColors[ProfileHue(account.Name.ToLowerInvariant())];
        Grid portrait;
        if(account!=null&&data.ShowSkins)portrait=SkinStage(account,hue);
        else{
            portrait=new Grid{Width=99,Height=106};
            var glass=Box(null,Line,0,11);
            glass.Background=new LinearGradientBrush(Tint(hue,90),Tint(hue,18),65);
            portrait.Children.Add(glass);
            portrait.Children.Add(account==null?(FrameworkElement)Icon("\uE77B",25,"#8487A4"):Avatar(account,50));
        }
        var art=new Viewbox{Stretch=Stretch.Uniform,Child=portrait,MaxHeight=152};
        var space=new Grid();space.Children.Add(art);
        bool leader=slot==0&&account!=null;
        var number=Box(FiveCentered(leader?"Лидер":(slot+1).ToString("00"),11,leader?Mint:White),leader?"#F020393A":"#CB151621",0,7);
        number.Width=leader?53:27;number.Height=22;
        number.Margin=new Thickness(5,5,0,0);
        number.HorizontalAlignment=HorizontalAlignment.Left;number.VerticalAlignment=VerticalAlignment.Top;
        space.Children.Add(number);
        return space;
    }
    // A three-column row has enough room to put the portrait beside the
    // measurements, leaving the full card width for all action buttons.
    static DockPanel FiveSummary(Grid portrait,FrameworkElement details){
        var body=new DockPanel();
        Put(body,portrait,Dock.Top);
        body.Children.Add(details);
        body.SizeChanged+=delegate(object sender,SizeChangedEventArgs e){
            if(!e.WidthChanged)return;
            bool side=e.NewSize.Width>=207;
            if(side==(DockPanel.GetDock(portrait)==Dock.Left))return;
            DockPanel.SetDock(portrait,side?Dock.Left:Dock.Top);
            portrait.Width=side?92:Double.NaN;
            portrait.Height=side?96:Double.NaN;
            portrait.Margin=new Thickness(0,0,side?6:0,0);
            body.MinHeight=side?108:0;
        };
        return body;
    }
    Border FiveEmptySlot(int slot,bool available){
        var body=new StackPanel();
        var addButton=LabelButton("\uE710","Добавить",()=>AddFive(this),"#403361","#E3D8FF");
        addButton.Padding=new Thickness(3,6,3,6);
        addButton.ToolTip="Добавить профиль на место "+(slot+1);
        if(!available)addButton.Visibility=Visibility.Hidden;
        var free=FiveCentered("Свободно",14,"#979BB0");
        free.Margin=new Thickness(0,10,0,10);
        body.Children.Add(FiveSummary(FivePortrait(slot,null),free));
        body.Children.Add(addButton);
        return Framed(body,available?"#1D1B2B":"#14151E",8,15,available?"#4E436B":"#292B38");
    }
    Border FiveProfileCard(int slot,Profile p,Journey run,bool canChange){
        var tile=new FiveTile{Account=p};
        fiveTiles.Add(tile);
        var content=new StackPanel();
        var portrait=FivePortrait(slot,p);
        if(canChange){
            var remove=IconButton("\uE711","Убрать @"+p.Name+" из группы",()=>RemoveFive(p),"#251F36","#E5DCFF",11);
            remove.Width=remove.Height=24;remove.Padding=new Thickness(4);
            remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;
            remove.Margin=new Thickness(0,4,4,0);portrait.Children.Add(remove);
        }
        var details=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        content.Children.Add(FiveSummary(portrait,details));
        var titleLine=FiveCentered("@"+p.Name,15,White);
        titleLine.ToolTip=titleLine.Text;
        Gap(details,titleLine,9,3);
        tile.State=T("",12,Muted,true);
        tile.Indicator=Box(null,Muted,0,4);tile.Indicator.Width=tile.Indicator.Height=6;
        var state=new DockPanel{HorizontalAlignment=HorizontalAlignment.Center};
        Put(state,tile.Indicator,Dock.Left);state.Children.Add(tile.State);
        tile.State.Margin=new Thickness(5,0,0,0);
        details.Children.Add(state);

        var stats=new UniformGrid{Columns=2,Rows=1};
        tile.Cpu=FiveCentered("—",13,White);tile.Memory=FiveCentered("—",13,White);
        stats.Children.Add(Col(FiveCentered("CPU",11,Muted),tile.Cpu));
        stats.Children.Add(Col(FiveCentered("ОЗУ",11,Muted),tile.Memory));
        var line=new Border{Child=stats,BorderThickness=new Thickness(0,1,0,0),BorderBrush=B("#343641"),Padding=new Thickness(0,7,0,0)};
        Gap(details,line,10,9);

        string key=LinkedKey(p);
        Button action=null;
        if(key!=null&&!LobbyBusy&&(!gpoGroup.Active||ConfirmedGpo(p,key))){
            int pid=seen[key];
            action=LabelButton("\uE7F4","На экран",delegate{
                if(!gpoGroup.Active||CanMarkGpo(p,key))WithPlayer(pid,key,FocusGame);
            },"#1D433D",Mint);
            action.ToolTip="Перейти к @"+p.Name+"  ·  PID "+pid;
        }else if(run!=null&&run.Current.Account.Key==p.Key&&(run.Opened!=null||!run.Requested)){
            action=Btn(run.Stopped||run.Opened==null?"Продолжить":"К странице",ContinueJourney,"#4A3E74","#E4DBFF");
            action.IsEnabled=!pausedByUser;
        }else if(canChange){
            action=LabelButton("\uE768","Играть",()=>StartCard(p,FivePlace),"#493878","#F4EFFF");
            action.ToolTip=PlaceLabel(data,FivePlace)+"   ·   @"+p.Name;
            action.IsEnabled=seen.Count==0&&!pausedByUser;
        }
        if(action!=null){
            action.FontSize=13;action.Padding=new Thickness(3,6,3,6);
            content.Children.Add(action);
        }
        GpoMarkButtons(content,p,key);
        tile.Frame=Framed(content,PanelBg,8,15);
        return tile.Frame;
    }

    // Reuse the play monitor sample and update only the visible page.
    void RefreshFiveCards(){
        if(tab!=FiveTab||closedApp)return;
        var run=plan!=null&&plan.Five?plan:null;
        int connected=0,opened=0;
        foreach(var tile in fiveTiles){
            var p=tile.Account;
            bool active=run!=null&&run.Current.Account.Key==p.Key;
            string key=LinkedKey(p);
            if(key==null&&active&&CanBind(run,flight,flight.Detected)&&seen.ContainsKey(flight.Detected))
                key=flight.Detected;
            if(key!=null)opened++;
            var sample=new PlayReading();
            bool reading=key!=null&&playReadings.TryGetValue(key,out sample);
            // A focus change and a regular monitor tick may carry the same
            // values. Avoid setting unchanged WPF properties on all six cards.
            string cpu=reading&&sample.Cpu>=0?sample.Cpu.ToString("0.0")+"%":key==null?"—":"…";
            string memory=reading?GB(sample.PrivateMB??sample.MemoryMB):key==null?"—":"…";
            string hint=reading?sample.MemoryHint:null;
            if(tile.Cpu.Text!=cpu)tile.Cpu.Text=cpu;
            if(tile.Memory.Text!=memory)tile.Memory.Text=memory;
            if(!Object.Equals(tile.Memory.ToolTip,hint))tile.Memory.ToolTip=hint;
            bool lost=key!=null&&ServerLost(key);
            bool online=!lost&&key!=null&&ServerConfirmed(key);
            if(online)connected++;
            bool front=online&&sample.State==PlayWindowState.Foreground;
            bool unavailable=active&&run.Stopped&&key==null&&queuePhase==Browser.GameUnavailable;
            string text=unavailable?(run.Place==GpoPlace?"GPO недоступна":"Игра недоступна"):lost?"Связь потеряна":front?"В фокусе":online?"В игре":
                active&&pausedByUser?"Пауза":key!=null?(active?"Подключение":"Окно открыто"):
                active&&run.Requested?"Запуск Player":active&&run.Opened==null?"Ожидание":
                active?(run.Fast&&run.Opened.Quiet?"Запуск":"На сайте"):
                sessions.ContainsKey(p.Key)?"Сайт открыт":"Не запущен";
            if(partyRoute==PartyRoute.Gpo&&ConfirmedGpo(p,key)){
                text=gpoGroup.InTeam(p.Key)?"Пати отмечено":gpoGroup.OnServer(p.Key)?"Вход отмечен":
                    run!=null?"Меню GPO":"Проверьте вход";
                lost=false;online=gpoGroup.OnServer(p.Key);
            }
            string color=unavailable?"#FFD398":lost?"#FFA7AE":online?Mint:active?"#D1BEFF":key!=null?"#FFD398":Muted;
            var accent=B(color);
            var border=B(lost?"#86434F":active?"#9B7DF4":front?"#54C5AA":online?"#2D615B":"#2D303D");
            var fill=B(lost?"#2A1D29":active?"#29213F":online?"#152625":PanelBg);
            if(tile.State.Text!=text)tile.State.Text=text;
            if(tile.State.Foreground!=accent)tile.State.Foreground=accent;
            if(tile.Indicator.Background!=accent)tile.Indicator.Background=accent;
            if(tile.Frame.BorderBrush!=border)tile.Frame.BorderBrush=border;
            if(tile.Frame.Background!=fill)tile.Frame.Background=fill;
            SiteGame timed;
            string timing=key!=null&&goodSnapshot&&gameLinks.TryGetValue(key,out timed)&&timed.NativeIdentity==key&&timed.Timing!=null?
                "\n"+timed.Timing.Describe():"";
            string stateHint=unavailable?UnavailableNotice(run.Place):key==null?text:text+"  ·  PID "+seen[key]+timing;
            if(!Object.Equals(tile.State.ToolTip,stateHint))tile.State.ToolTip=stateHint;
        }
        string summary="Выбрано   "+fiveTiles.Count+" / "+GroupLimit+"      ·      Открыто окон   "+opened+
            (partyRoute==PartyRoute.Gpo?"      ·      Отметки входа   "+gpoGroup.Arrived+
                (gpoGroup.Target==GpoTarget.TradeHub?"":"      ·      В пати   "+gpoGroup.PartyCount):"      ·      В игре   "+connected);
        if(sub.Text!=summary)sub.Text=summary;
    }
}
