using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    Button HideOrbitSwitch(bool enabled){
        var thumb=Box(null,"#FFFFFF",0,8);
        thumb.Width=thumb.Height=14;
        var track=Box(thumb,Line,3,11);
        track.Width=36;track.Height=20;
        var caption=T("Свернуть Orbit",13,White,true);
        Button toggle=null;
        Action paint=delegate{
            track.Background=B(data.HideDuringPlay?"#24866F":"#494D60");
            thumb.HorizontalAlignment=data.HideDuringPlay?HorizontalAlignment.Right:HorizontalAlignment.Left;
            AutomationProperties.SetName(toggle,caption.Text+(data.HideDuringPlay?", включено":", выключено"));
        };
        toggle=Btn("",delegate{
            var next=data.CopyProfiles();
            next.HideDuringPlay=!data.HideDuringPlay;
            Storage.Save(next);
            data.HideDuringPlay=next.HideDuringPlay;
            paint();
        },"Transparent");
        toggle.Content=Row(track,caption);
        toggle.Padding=new Thickness(5,6,5,6);
        toggle.IsEnabled=enabled;
        toggle.ToolTip="Автоматически сворачивать Orbit при запуске игры";
        paint();
        return toggle;
    }
    void FivePage(){
        var roster=Roster(data);
        var run=plan!=null&&plan.Five?plan:null;
        bool canChange=!LobbyBusy&&plan==null&&sampling==null&&comparison==null;
        var pick=LabelButton(GlyphFor("Игры"),"Сменить игру",FiveGame,"#3B3452","#E6DDFF");
        pick.IsEnabled=canChange&&!gpoGroup.Active;
        var heading=T(PlaceLabel(data,FivePlace),18,White,true);
        heading.TextTrimming=TextTrimming.CharacterEllipsis;
        heading.ToolTip="Place ID   "+FivePlace;
        var detail=Wrapped(PartyCaption(roster,run),12,"#C3BCD9");
        detail.Margin=new Thickness(0,4,8,0);
        var panelTop=new StackPanel();
        panelTop.Children.Add(Split(Col(heading,detail),PartyButtons(roster,run,canChange,pick)));
        if(run==null)PartySelector(panelTop,roster,canChange);
        var bar=Framed(panelTop,"#211E31",14,14,"#403762");
        bar.Background=new LinearGradientBrush(Tint("#2D2547",255),Tint("#1D1D30",255),12);
        tools.Children.Add(bar);
        fiveTiles.Clear();
        var group=new UniformGrid{Margin=new Thickness(-5,-5,-5,-5)};
        // Measure the outer viewport, so a scrollbar appearing between layouts
        // cannot repeatedly flip the grid across its breakpoint.
        Action layout=delegate{
            int columns=scroll.ActualWidth>=GroupLimit*150?GroupLimit:3;
            if(group.Columns==columns)return;
            group.Columns=columns;
            group.Rows=(GroupLimit+columns-1)/columns;
        };
        layout();
        group.SizeChanged+=delegate{layout();};
        for(int i=0;i<GroupLimit;i++){
            var profile=i<roster.Count?roster[i]:null;
            var panel=profile!=null?FiveProfileCard(i,profile,run,canChange&&!gpoGroup.Active):
                FiveEmptySlot(i,i==roster.Count&&canChange&&!gpoGroup.Active);
            panel.Margin=new Thickness(5);group.Children.Add(panel);
        }
        cards.Children.Add(group);

        var skinsButton=IconButton("\uE77B","Скины аккаунтов",SkinOptions,Line,"#C5B3FF",16);
        var bench=LabelButton(GlyphFor("Тест игры"),sampling!=null?"Идёт замер":"Замер в игре",
            sampling!=null?(Action)(()=>Navigate("Тест игры")):MeasureCurrent,Line,"#DDD6FB");
        bench.IsEnabled=sampling!=null||canChange&&FiveBound()>0;
        var windows=LabelButton(GlyphFor("В игре"),"В игре",()=>Navigate("В игре"),Line,"#DDD6FB");
        var switches=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        switches.Children.Add(HideOrbitSwitch(canChange));
        var eco=PartyEcoOption(canChange);
        eco.VerticalAlignment=VerticalAlignment.Center;eco.Margin=new Thickness(8,3,0,3);
        switches.Children.Add(eco);
        if(!gpoGroup.Active&&partyMembers.Count==0){
            var spacing=new CheckBox{Content="Интервал "+GroupSpacing+" с",IsChecked=spaceGroup,Foreground=B(White),
                IsEnabled=canChange&&run==null,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,3,0,3)};
            spacing.ToolTip="Не открывать следующую страницу раньше, чем пройдёт "+GroupSpacing+" с после запуска Player. При ошибке повторов нет.";
            spacing.Click+=delegate{spaceGroup=spacing.IsChecked==true;};
            switches.Children.Add(spacing);
        }
        Gap(cards,Split(switches,Row(RosterLibraryButton(),skinsButton,bench,windows)),10);
        fiveLoad=Wrapped("",12,Muted);
        Gap(cards,Framed(fiveLoad,"#161720",12,11),8);
        PartyFooter(roster,run,canChange);
        RecoveryPanel(cards,roster);
        IdlePanel(cards);
        RefreshFive();
    }
}
