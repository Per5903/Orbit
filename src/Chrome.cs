using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;

partial class Ui {
    // Keep Content available to the views. The non-client hit tests and move/resize
    // loop belong to Windows, while the whole visible surface is painted by WPF.
    static readonly ControlTemplate frame=(ControlTemplate)XamlReader.Parse(@"
    <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Window'>
      <Grid Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>
        <DockPanel>
          <Border Name='Caption' DockPanel.Dock='Top' Background='#12131B'
                  BorderThickness='0,0,0,1' BorderBrush='#262932'/>
          <ContentPresenter ContentSource='Content'/>
        </DockPanel>
        <Border Name='edge' IsHitTestVisible='False' BorderBrush='#343644'/>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='ResizeMode' Value='NoResize'><Setter TargetName='edge' Property='BorderThickness' Value='1'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>");

    static readonly Style captionStyle=(Style)XamlReader.Parse(@"
    <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
      <Setter Property='Width' Value='46'/>
      <Setter Property='FontFamily' Value='Segoe Fluent Icons, Segoe MDL2 Assets'/>
      <Setter Property='FontSize' Value='10'/>
      <Setter Property='Foreground' Value='#D0D2E0'/>
      <Setter Property='Background' Value='#292C38'/>
      <Setter Property='Template'>
        <Setter.Value><ControlTemplate TargetType='Button'>
          <Border Name='face' Background='Transparent' BorderThickness='1' BorderBrush='Transparent'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='face' Property='Background' Value='{Binding Background, RelativeSource={RelativeSource TemplatedParent}}'/>
              <Setter Property='Foreground' Value='White'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='face' Property='BorderBrush' Value='#A991FF'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='face' Property='Opacity' Value='0.7'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value>
      </Setter>
    </Style>");

    void InstallFrame(){
        WindowStyle=WindowStyle.None;
        Template=frame;
        StateChanged+=delegate{UpdateMaximize();};
    }

    protected override void OnSourceInitialized(EventArgs e){
        WindowChrome.SetWindowChrome(this,new WindowChrome{
            CaptionHeight=CaptionSize-ResizeInset, ResizeBorderThickness=new Thickness(ResizeInset),
            GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(0),
            UseAeroCaptionButtons=false
        });
        var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        if(Resizable&&source!=null)source.AddHook(WorkArea);
        base.OnSourceInitialized(e);
    }

    bool Resizable { get {return ResizeMode==ResizeMode.CanResize||ResizeMode==ResizeMode.CanResizeWithGrip;} }
    int ResizeInset { get {return Resizable&&WindowState!=WindowState.Maximized?6:0;} }
    int CaptionSize { get {return ResizeMode==ResizeMode.NoResize?32:36;} }
    Button maximize;
    static Button CaptionButton(string glyph,string label,Action action){
        var button=new Button{Style=captionStyle,Content=glyph,ToolTip=label};
        WindowChrome.SetIsHitTestVisibleInChrome(button,true);
        AutomationProperties.SetName(button,label);
        button.Click+=delegate{action();};
        return button;
    }
    void UpdateMaximize(){
        // The entire caption, up to the screen edge, is draggable when maximized.
        var chrome=WindowChrome.GetWindowChrome(this);
        if(chrome!=null&&WindowState!=WindowState.Minimized){
            chrome.ResizeBorderThickness=new Thickness(ResizeInset);
            chrome.CaptionHeight=CaptionSize-ResizeInset;
        }
        if(maximize==null)return;
        bool full=WindowState==WindowState.Maximized;
        maximize.Content=full?"\uE923":"\uE922";
        string text=full?"Восстановить":"Развернуть";
        maximize.ToolTip=text;AutomationProperties.SetName(maximize,text);
    }
    public override void OnApplyTemplate(){
        base.OnApplyTemplate();
        var caption=(Border)GetTemplateChild("Caption");
        caption.Height=CaptionSize;
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        if(ResizeMode!=ResizeMode.NoResize)
            actions.Children.Add(CaptionButton("\uE921","Свернуть",()=>SystemCommands.MinimizeWindow(this)));
        if(Resizable){
            maximize=CaptionButton("","",delegate{
                if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);
                else SystemCommands.MaximizeWindow(this);
            });
            actions.Children.Add(maximize);
            UpdateMaximize();
        }
        var close=CaptionButton("\uE8BB","Закрыть",()=>SystemCommands.CloseWindow(this));
        close.Background=B("#BE304D");
        actions.Children.Add(close);
        var label=T("",12,Muted);
        if(this is Orbit){label.Text=Orbit.Demo?"Orbit   ·   Демо   ·   Без входа и сохранения":"Orbit   ·   Менеджер профилей";
            if(Orbit.Demo)label.Foreground=B(Mint);
        }
        else if(this is Form)label.Text="Orbit";
        else if(this is Browser)label.Text="Orbit   ·   Сайт Roblox";
        else label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Title"){Source=this});
        label.Margin=new Thickness(8,0,12,0);
        var detail=new DockPanel();
        var mark=new Image{Source=Orbit.OrbitMark(true),Width=16,Height=16,Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        Put(detail,mark,Dock.Left);detail.Children.Add(label);
        caption.Child=Split(detail,actions);
    }

    // Borderless windows otherwise maximize over the taskbar. Both Win32
    // rectangles use the same device units, including on secondary monitors.
    [StructLayout(LayoutKind.Sequential)]
    struct Rect32 {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorData {public int Size;public Rect32 Bounds,Work;public int Flags;}
    [StructLayout(LayoutKind.Sequential)]
    struct MaxInfo {
        public int ReservedX,ReservedY,Width,Height,X,Y,MinWidth,MinHeight,MaxWidth,MaxHeight;
    }
    [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flag);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData info);
    static IntPtr WorkArea(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
        const int WM_GETMINMAXINFO=0x24,MONITOR_DEFAULTTONEAREST=2;
        if(message==WM_GETMINMAXINFO){
            var info=new MonitorData{Size=Marshal.SizeOf(typeof(MonitorData))};
            if(GetMonitorInfo(MonitorFromWindow(hwnd,MONITOR_DEFAULTTONEAREST),ref info)){
                var size=(MaxInfo)Marshal.PtrToStructure(lParam,typeof(MaxInfo));
                size.X=info.Work.Left-info.Bounds.Left;size.Y=info.Work.Top-info.Bounds.Top;
                size.Width=info.Work.Right-info.Work.Left;size.Height=info.Work.Bottom-info.Work.Top;
                Marshal.StructureToPtr(size,lParam,false);
                // Leave WPF's MinWidth and MinHeight processing in place.
            }
        }
        return IntPtr.Zero;
    }
}
