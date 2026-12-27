using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// All layout calculations use WPF units, including the native work area after
// converting it with this window's device transform. Keep the caption unscaled.
internal static class PortableLayout {
    public const double MinScale=.8;
    public static int BrowserBar(double width){return width>=800?0:width>=575?1:2;}
    public static double DialogLimit(double room){return Math.Max(1,Math.Floor(room)-20);}
    public static double Fit(double requested,double minimum,double available){
        double room=Math.Max(1,Math.Floor(available));
        if(requested<=room)return Math.Max(requested,Math.Min(room,minimum));
        // Prefer a small border around a newly opened window. Use all the
        // available space when it would otherwise be below the design minimum.
        return Math.Max(Math.Min(room,minimum),room-16);
    }
    public static double Scale(double width,double height,double minWidth,double minHeight,int caption){
        double fit=1;
        if(width<minWidth)fit=Math.Min(fit,Math.Max(1,width-1)/minWidth);
        if(minHeight>caption&&height<minHeight)fit=Math.Min(fit,Math.Max(1,height-caption-1)/(minHeight-caption));
        return Math.Max(MinScale,fit);
    }
    public static double Position(double value,double origin,double available,double size){
        if(Double.IsNaN(value))value=origin+(available-size)/2;
        return Math.Max(origin,Math.Min(value,origin+available-size));
    }
    // Reserve room for a scroll bar on the other axis. The ordinary layout
    // is still arranged against a finite viewport so its own lists can scroll.
    public static void Overflow(double width,double height,double minWidth,double minHeight,
                                out bool horizontal,out bool vertical){
        const int gutter=16;
        vertical=height<minHeight*MinScale;
        horizontal=width-(vertical?gutter:0)<minWidth*MinScale;
        if(horizontal)vertical=height-gutter<minHeight*MinScale;
    }
}

partial class Ui {
    Rect MonitorWorkArea(HwndSource source){
        var info=new MonitorData{Size=Marshal.SizeOf(typeof(MonitorData))};
        if(source==null||source.CompositionTarget==null||
            !GetMonitorInfo(MonitorFromWindow(source.Handle,2),ref info))return SystemParameters.WorkArea;
        var bounds=info.Work;
        var fromDevice=source.CompositionTarget.TransformFromDevice;
        return new Rect(fromDevice.Transform(new Point(bounds.Left,bounds.Top)),
            fromDevice.Transform(new Point(bounds.Right,bounds.Bottom)));
    }
    protected void FitToWorkArea(FrameworkElement content,bool dialog,bool nativeChild=false){
        if(Orbit.Headless)return;
        double desiredWidth=Width,desiredHeight=Height;
        double designWidth=dialog?desiredWidth:MinWidth,designHeight=dialog?0:MinHeight;
        ScrollViewer viewport=null;
        if(!dialog&&!nativeChild){
            // Install once, before the first focusable control is attached.
            // A later monitor switch must not detach the focused control.
            Content=null;
            viewport=new ScrollViewer{Focusable=false,IsTabStop=false,Content=content,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
            Content=viewport;
        }
        var form=dialog?content as ScrollViewer:null;
        var fields=form==null?null:form.Content as StackPanel;
        if(fields!=null){
            for(int i=1;i<fields.Children.Count;i++){
                var label=fields.Children[i-1] as TextBlock;
                if(label!=null&&fields.Children[i] is TextBox)label.TextWrapping=TextWrapping.Wrap;
            }
        }
        double applied=1;
        bool horizontal=false,vertical=false;
        Action resizeContent=delegate{
            // WebView2 owns a child HWND. Fit the window only; the native
            // control must never inherit a WPF scale or scrolling container.
            if(nativeChild||WindowState==WindowState.Minimized||ActualWidth<=0||ActualHeight<=CaptionSize)return;
            double scale=PortableLayout.Scale(ActualWidth,ActualHeight,designWidth,designHeight,CaptionSize);
            if(viewport!=null){
                bool x,y;
                PortableLayout.Overflow(ActualWidth,ActualHeight-CaptionSize,designWidth,designHeight-CaptionSize,out x,out y);
                if(x!=horizontal||y!=vertical){
                    horizontal=x;vertical=y;
                    content.Width=x?designWidth:Double.NaN;
                    content.Height=y?designHeight-CaptionSize:Double.NaN;
                    viewport.HorizontalScrollBarVisibility=x?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
                    viewport.VerticalScrollBarVisibility=y?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
                    viewport.Focusable=viewport.IsTabStop=x||y;
                }
            }else if(fields!=null&&horizontal!=(ActualWidth<designWidth*PortableLayout.MinScale)){
                horizontal=ActualWidth<designWidth*PortableLayout.MinScale;
                fields.Width=horizontal?Math.Max(1,designWidth-fields.Margin.Left-fields.Margin.Right-16):Double.NaN;
                form.HorizontalScrollBarVisibility=horizontal?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
            }
            if(applied==scale)return;
            applied=scale;
            content.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
        };
        Action<Rect,bool> fit=delegate(Rect area,bool initial){
            if(dialog){
                // SizeToContent measures the height. The form's ScrollViewer
                // handles long content; shrink only if the width won't fit.
                MaxWidth=PortableLayout.DialogLimit(area.Width);
                MaxHeight=PortableLayout.DialogLimit(area.Height);
            }else{
                MinWidth=Math.Min(designWidth,Math.Max(1,Math.Floor(area.Width)));
                MinHeight=Math.Min(designHeight,Math.Max(1,Math.Floor(area.Height)));
                if(WindowState==WindowState.Normal){
                    Width=PortableLayout.Fit(initial?desiredWidth:Width,designWidth,area.Width);
                    Height=PortableLayout.Fit(initial?desiredHeight:Height,designHeight,area.Height);
                }
            }
            resizeContent();
        };
        // Fit before WPF computes the startup position; correct for a different
        // monitor as soon as the real presentation source becomes available.
        fit(SystemParameters.WorkArea,true);
        SizeChanged+=delegate{resizeContent();};
        SourceInitialized+=delegate{
            var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if(source==null)return;
            fit(MonitorWorkArea(source),true);
            bool queued=false;
            Action refresh=delegate{
                if(queued)return;
                queued=true;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                    queued=false;
                    if(!IsVisible||WindowState==WindowState.Minimized)return;
                    var area=MonitorWorkArea(source);
                    fit(area,false);
                    if(WindowState!=WindowState.Normal)return;
                    double left=PortableLayout.Position(Left,area.Left,area.Width,ActualWidth);
                    double top=PortableLayout.Position(Top,area.Top,area.Height,ActualHeight);
                    if(left!=Left)Left=left;
                    if(top!=Top)Top=top;
                }));
            };
            Loaded+=delegate{refresh();};
            StateChanged+=delegate{refresh();};
            if(dialog)SizeChanged+=delegate{if(IsLoaded)refresh();};
            source.AddHook(delegate(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
                const int WM_DISPLAYCHANGE=0x7E,WM_SETTINGCHANGE=0x1A,WM_DPICHANGED=0x2E0,WM_EXITSIZEMOVE=0x232;
                if(message==WM_DISPLAYCHANGE||message==WM_SETTINGCHANGE||message==WM_DPICHANGED||
                   message==WM_EXITSIZEMOVE)refresh();
                return IntPtr.Zero;
            });
        };
    }
}

partial class Orbit {
    void AdaptWorkArea(FrameworkElement main){FitToWorkArea(main,false);}
    static void PortableWindowTests(Action<bool,string> check){
        foreach(var screen in new[]{new[]{1366,768,125},new[]{1280,720,100},new[]{1920,1080,175},new[]{1280,720,150},new[]{1280,720,200}}){
            double dpi=screen[2]/100.0;
            double workWidth=screen[0]/dpi,workHeight=screen[1]/dpi-48;
            double width=PortableLayout.Fit(1210,980,workWidth),height=PortableLayout.Fit(812,610,workHeight);
            double scale=PortableLayout.Scale(width,height,980,610,36);
            bool x,y;
            PortableLayout.Overflow(width,height-36,980,574,out x,out y);
            check(width<=workWidth&&height<=workHeight&&scale>=.8&&scale<=1&&
                (x||width>=980*scale)&&(y||height>=36+(610-36)*scale),
                "Manager and full-size caption fit "+screen[0]+"x"+screen[1]+" at "+screen[2]+"%");
            double browserWidth=PortableLayout.Fit(1100,720,workWidth),browserHeight=PortableLayout.Fit(770,500,workHeight);
            check(browserWidth<=workWidth&&browserHeight<=workHeight&&browserHeight>36+180,
                "Unscaled web window fits at "+screen[2]+"%");
        }
        bool across,down;
        PortableLayout.Overflow(640,312-36,980,574,out across,out down);
        check(across&&down&&PortableLayout.Scale(640,312,980,610,36)==.8,"Scroll both axes at 1280x720 200% without shrinking labels further");
        PortableLayout.Overflow(837,432-36,980,574,out across,out down);
        check(!across&&down,"Only vertical overflow at 1280x720 150%");
        PortableLayout.Overflow(1090,566-36,980,574,out across,out down);
        check(!across&&!down,"Standard notebook keeps the original scroll regions");
        check(PortableLayout.BrowserBar(1082)==0&&PortableLayout.BrowserBar(622)==1&&PortableLayout.BrowserBar(510)==2,
            "Browser uses regular, compact and stacked button bars");
        check(PortableLayout.DialogLimit(432)==412&&PortableLayout.DialogLimit(853)>=480,
            "Settings keeps the original width and leaves room around its scrolling content");
        check(PortableLayout.Fit(1210,980,1920)==1210&&PortableLayout.Fit(812,610,1032)==812&&
            PortableLayout.Scale(980,610,980,610,36)==1,"Normal desktop layout unchanged");
        check(PortableLayout.Fit(860,980,1280)==980&&PortableLayout.Fit(540,610,672)==610,
            "Restore the original minimum when moving to a larger monitor");
        double dialogScale=PortableLayout.Scale(520,340,610,0,32);
        check(dialogScale>=.8&&dialogScale*610<=520&&PortableLayout.Scale(610,340,610,0,32)==1&&
            PortableLayout.Scale(460,340,610,0,32)==.8,
            "Long forms scroll instead of shrinking vertically, with a readable width limit");
        check(PortableLayout.Position(-200,-1280,1280,480)==-480&&
            PortableLayout.Position(-120,48,660,600)==48&&PortableLayout.Position(90,48,660,600)==90,
            "Dialog placement respects negative screen origins and a top taskbar");
    }
}
