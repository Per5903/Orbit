using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Orbit {
    // Measure just the two WPF rows. The window never gets a handle or a WebView.
    static void AttachBrowserRow(StackPanel host,FrameworkElement row){
        var parent=row.Parent;
        if(parent is Panel)((Panel)parent).Children.Remove(row);
        else if(parent is Decorator)((Decorator)parent).Child=null;
        else if(parent is ContentControl)((ContentControl)parent).Content=null;
        host.Children.Add(row);
    }

    // IsVisible is always false for an unattached tree, even after Arrange.
    static bool BrowserItemVisible(UIElement item){
        for(DependencyObject node=item;node!=null;node=VisualTreeHelper.GetParent(node)){
            var element=node as UIElement;
            if(element!=null&&(element.Visibility!=Visibility.Visible||element.Opacity==0))return false;
        }
        return true;
    }
    static string BrowserRowText(FrameworkElement row){
        return String.Join(" ",TestTree<TextBlock>(row).Where(BrowserItemVisible).Select(t=>t.Text));
    }
    static bool BrowserAction(Button button,string name){
        var label=AutomationProperties.GetName(button)+" "+BrowserRowText(button)+" "+button.ToolTip;
        return label.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0;
    }
    static bool BrowserButtonsFit(StackPanel host,Button[] buttons){
        var bounds=new Rect(-0.5,-0.5,host.ActualWidth+1,host.ActualHeight+1);
        var boxes=buttons.Select(b=>b.TransformToAncestor(host).TransformBounds(new Rect(b.RenderSize))).ToArray();
        for(int i=0;i<boxes.Length;i++){
            var box=boxes[i];
            if(box.Width<16||box.Height<16||!bounds.Contains(box))return false;
            foreach(var text in TestTree<TextBlock>(buttons[i]).Where(BrowserItemVisible)){
                var label=text.TransformToAncestor(host).TransformBounds(new Rect(text.RenderSize));
                if(text.Text.Length>0&&(label.Width<=0||label.Height<=0||!box.Contains(label)))return false;
            }
            for(int j=0;j<i;j++){
                var overlap=Rect.Intersect(box,boxes[j]);
                if(overlap.Width>0.5&&overlap.Height>0.5)return false;
            }
        }
        return true;
    }
    Button[] LayoutBrowserRows(StackPanel host,int width,string file=null){
        // A responsive row can invalidate its measure from the first SizeChanged.
        for(int i=0;i<2;i++){
            host.Measure(new Size(width,Double.PositiveInfinity));
            host.Arrange(new Rect(0,0,width,Math.Ceiling(host.DesiredSize.Height)));
            host.UpdateLayout();
        }
        int height=(int)Math.Ceiling(host.ActualHeight);
        var buttons=TestTree<Button>(host).Where(BrowserItemVisible).ToArray();
        Check(height>0&&height<500&&Math.Abs(host.ActualWidth-width)<0.5&&buttons.Length>=4&&
            BrowserButtonsFit(host,buttons),"Browser actions fit without overlap at "+width+" DIP");
        if(file!=null){
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(host);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create(file))encoder.Save(output);
        }
        return buttons;
    }

    void BrowserBarTests(){
        if(!Headless||Demo||!Isolated||!IsTestRoot(Storage.Root))throw new InvalidOperationException();
        var preview=Browser.ToolbarPreview(new Profile{Name="OrbitPreview",Place=""});
        try{
            var host=new StackPanel{Background=B(Bg),UseLayoutRounding=true};
            host.SetValue(Control.FontFamilyProperty,preview.FontFamily);
            host.SetValue(Control.FontSizeProperty,preview.FontSize);
            host.SetValue(Control.ForegroundProperty,preview.Foreground);
            TextOptions.SetTextFormattingMode(host,TextFormattingMode.Display);
            AttachBrowserRow(host,preview.BrowserToolbar);
            AttachBrowserRow(host,preview.BrowserGuide);
            preview.Status.Text="www.roblox.com";
            var ordinary=LayoutBrowserRows(host,1100,"browser-bar-1100.png");
            Check(!preview.Guided&&!BrowserItemVisible(preview.BrowserGuide)&&
                !BrowserRowText(host).Contains("429")&&ordinary.Any(b=>BrowserAction(b,"пауз"))&&
                !ordinary.Any(b=>BrowserAction(b,"Играть")),
                "Ordinary profile toolbar has a pause action, no rate-limit warning and no Play without a game");
            preview.SetTestGame(GpoPlace);
            var wide=LayoutBrowserRows(host,2560,"browser-bar-2560.png");
            Check(wide.Any(b=>b.IsEnabled&&BrowserAction(b,"Играть"))&&!BrowserRowText(host).Contains("429"),
                "Selecting a game exposes a usable Play action without a rate-limit warning");
            const string hint="Сверьте имя игрока на странице Roblox перед переходом к следующему профилю.";
            LayoutBrowserRows(host,1280,"browser-bar-1280.png");
            foreach(int width in new[]{600,704,705,879,880,1129,1130,1220})LayoutBrowserRows(host,width);
            Check(Browser.NextZoom(100,1)==110&&Browser.NextZoom(75,-1)==67&&Browser.NextZoom(133,0)==100&&
                Browser.NextZoom(50,-1)==50&&Browser.NextZoom(200,1)==200,"Page zoom uses bounded increments and resets to 100%");
            preview.Guide(hint,"users/profile?username=OrbitExample",false,delegate{});
            var narrow=LayoutBrowserRows(host,720,"browser-bar-720-guide.png");
            var widthProbe=new TextBlock{Text=preview.Status.Text,FontSize=preview.Status.FontSize,FontFamily=preview.Status.FontFamily};
            widthProbe.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            Check(preview.Status.ActualWidth>=widthProbe.DesiredSize.Width,"The full Roblox hostname fits in the narrow toolbar");
            var guide=TestTree<Button>(preview.BrowserGuide).Where(BrowserItemVisible).ToArray();
            var message=TestTree<TextBlock>(preview.BrowserGuide).FirstOrDefault(t=>t.Text==hint&&BrowserItemVisible(t));
            Check(preview.Guided&&BrowserItemVisible(preview.BrowserGuide)&&message!=null&&
                message.ActualWidth>0&&message.ActualHeight>=message.FontSize&&message.TextWrapping!=TextWrapping.NoWrap&&
                guide.Length>=3&&narrow.Length==wide.Length+guide.Length&&!BrowserRowText(host).Contains("429"),
                "Narrow profile keeps game, guide text, friend actions and next step together");
            preview.PauseLabel(true);
            var paused=LayoutBrowserRows(host,720);
            Check(guide.All(b=>!b.IsEnabled)&&paused.Any(b=>!b.IsEnabled&&BrowserAction(b,"Играть"))&&
                paused.Any(b=>b.IsEnabled&&(BrowserAction(b,"снять")||BrowserAction(b,"продолж"))),
                "Pausing disables game and guide actions and keeps resume accessible");
            preview.PauseLabel(false);
            var resumed=LayoutBrowserRows(host,720);
            Check(guide.All(b=>b.IsEnabled)&&resumed.Any(b=>b.IsEnabled&&BrowserAction(b,"Играть"))&&
                !BrowserRowText(host).Contains("429")&&!preview.IsVisible&&preview.NavigationCount==0&&preview.LaunchNumber==0,
                "Resume restores the toolbar without a navigation, launch or visible window");
        }finally{preview.Close();}
    }
}
