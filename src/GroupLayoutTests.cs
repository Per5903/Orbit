using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    static string GroupControlLabel(ButtonBase button){
        string name=AutomationProperties.GetName(button);
        return String.IsNullOrEmpty(name)?(button.Content as string??""):name;
    }

    static Rect GroupBounds(FrameworkElement child,FrameworkElement host){
        return child.TransformToAncestor(host).TransformBounds(new Rect(child.RenderSize));
    }

    // Work in the panel's own coordinates. Vertical scrolling is allowed, but
    // all controls must be reachable and labels must fit within their buttons.
    static string GroupClipping(FrameworkElement host,ButtonBase[] controls){
        var area=new Rect(host.RenderSize);
        area.Inflate(1.5,1.5);
        var boxes=controls.Select(b=>GroupBounds(b,host)).ToArray();
        for(int i=0;i<controls.Length;i++){
            var item=controls[i];
            var box=boxes[i];
            string name=GroupControlLabel(item);
            if(box.Width<16||box.Height<16||!area.Contains(box))return "panel bounds: "+name;
            for(int j=0;j<i;j++){
                var common=Rect.Intersect(box,boxes[j]);
                if(common.Width>1.5&&common.Height>1.5)return "overlap: "+name+" / "+GroupControlLabel(controls[j]);
            }
            box.Inflate(1.5,1.5);
            foreach(var text in TestTree<TextBlock>(item).Where(t=>t.IsVisible&&t.Text.Length>1)){
                if(!box.Contains(GroupBounds(text,host))||text.ActualHeight<text.FontSize)return "label bounds: "+name;
                if(text.TextWrapping!=TextWrapping.NoWrap)continue;
                var probe=new TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize,
                    FontStyle=text.FontStyle,FontWeight=text.FontWeight,FontStretch=text.FontStretch};
                TextOptions.SetTextFormattingMode(probe,TextOptions.GetTextFormattingMode(text));
                probe.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                if(probe.DesiredSize.Width>text.ActualWidth+2)return "truncated label: "+name;
            }
        }
        return "";
    }

    async Task GroupLayoutTests(){
        if(!Headless||Demo||!testingMode||!Isolated||!IsTestRoot(Storage.Root)||IsActive||
            plan!=null||sessions.Count!=0||seen.Count!=0||gpoGroup.Active||LobbyBusy)
            throw new InvalidOperationException("Group layout requires the empty isolated WPF test window.");
        var root=(FrameworkElement)Content;
        double oldWidth=root.Width,oldHeight=root.Height;
        var original=data;
        var oldRoute=partyRoute;
        string oldNotice=notice.Text,oldTab=tab;
        try{
            data=new Catalog{ShowSkins=false,FivePlace=GpoPlace};
            for(int i=1;i<=GroupLimit;i++)data.Profiles.Add(new Profile{Name=new string('W',15)+"_Fix"+i});
            data.FiveKeys=data.Profiles.Select(p=>p.Key).ToList();
            notice.Text="";
            partyRoute=PartyRoute.Gpo;
            Navigate(FiveTab);
            // Logical work area of a 2560 x 1440 display, including the 36-DIP
            // Orbit caption. Explicit content sizes avoid native monitor caps.
            // Neither the system DPI nor a visible window is changed.
            foreach(int percent in new[]{100,125,150,175,200}){
                int width=2560*100/percent,height=1440*100/percent;
                string test="Group "+percent+"% ("+width+"x"+height+" DIP)";
                root.Width=width;root.Height=height-36;
                scroll.ScrollToTop();
                await Task.Delay(90);
                UpdateLayout();UpdateLayout();
                var grid=cards.Children[0] as UniformGrid;
                Check(Math.Abs(root.ActualWidth-width)<2&&Math.Abs(root.ActualHeight-(height-36))<2&&
                    grid!=null&&grid.Columns==GroupLimit&&grid.Rows==1&&fiveTiles.Count==GroupLimit&&
                    sub.Text.Contains("6 / 6")&&scroll.ViewportHeight>=120&&scroll.ExtentWidth<=scroll.ViewportWidth+2,
                    test+" has six cards and a usable vertical viewport");
                var top=TestTree<ButtonBase>(tools).Where(b=>b.IsVisible).ToArray();
                var bottom=TestTree<ButtonBase>(cards).Where(b=>b.IsVisible).ToArray();
                var issue=GroupClipping(tools,top);
                if(issue=="")issue=GroupClipping(cards,bottom);
                Check(issue=="",test+" controls fit without clipping or overlap "+issue);
                var enabled=top.Concat(bottom).Where(b=>b.IsEnabled&&b.IsHitTestVisible).Select(GroupControlLabel).ToArray();
                Check(new[]{"Сменить игру","Запустить  ·  6","К лидеру","Приватка","GPO","Сменить лидера",
                    "Ввести код","Сбор пати","Составы","В игре","Скины аккаунтов","Экономия фона","Интервал 90 с","Версии Player"}.All(n=>enabled.Contains(n))&&
                    enabled.Count(n=>n=="Играть")==GroupLimit&&enabled.Count(n=>n.StartsWith("Убрать @"))==GroupLimit&&
                    enabled.Any(n=>n.StartsWith("Свернуть Orbit")),test+" group, game, profile, and footer actions are available");
                Check(fiveTiles.All(t=>TestTree<TextBlock>(t.Frame).Any(label=>label.IsVisible&&
                    label.Text=="@"+t.Account.Name&&label.Text.Length==21&&label.ActualWidth>55&&
                    label.TextTrimming==TextTrimming.CharacterEllipsis&&(label.ToolTip as string)==label.Text)),
                    test+" long account names keep the full tooltip");
                scroll.ScrollToEnd();
                await Task.Delay(35);UpdateLayout();
                Check(scroll.ScrollableHeight-scroll.VerticalOffset<=2&&
                    bottom.Any(b=>GroupControlLabel(b)=="Включить все"&&GroupBounds(b,scroll).Bottom<=scroll.ActualHeight+2&&
                        GroupBounds(b,scroll).Top>=-2),test+" can reach the last action row by scrolling");
            }
            root.Width=980;root.Height=580;
            await Task.Delay(90);UpdateLayout();UpdateLayout();
            var compact=TestTree<ButtonBase>(cards).Where(b=>b.IsVisible).ToArray();
            var footer=compact.Where(b=>new[]{"Экономия фона","Интервал 90 с","Составы","Замер в игре","В игре"}.Contains(GroupControlLabel(b))||
                GroupControlLabel(b).StartsWith("Свернуть Orbit")).ToArray();
            string compactIssue=GroupClipping(cards,footer);
            Check(footer.Length==6&&compactIssue==""&&scroll.ExtentWidth<=scroll.ViewportWidth+2,
                "At 980 DIP the launch interval wraps without covering group actions "+compactIssue);
            Check(plan==null&&sessions.Count==0&&seen.Count==0&&!IsActive,"Layout test never opens or activates a session");
        }finally{
            root.Width=oldWidth;root.Height=oldHeight;
            data=original;partyRoute=oldRoute;notice.Text=oldNotice;
            Navigate(oldTab);UpdateLayout();
        }
    }
}
