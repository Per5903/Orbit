using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.IO;

partial class Ui : Window {
    public const string Bg="#0D0E14", PanelBg="#181A23", Muted="#ADB1C4", White="#F5F5FC", Accent="#A991FF", Mint="#66DFC1", Line="#262932";
    static readonly System.Collections.Generic.Dictionary<string,Brush> palette=new System.Collections.Generic.Dictionary<string,Brush>();
    public static Brush B(string hex){
        Brush brush;
        if(!palette.TryGetValue(hex,out brush)){
            brush=(Brush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();palette.Add(hex,brush);
        }
        return brush;
    }
    internal static readonly FontFamily InterfaceType=new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#Inter");
    internal static readonly FontFamily HeadingType=new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#Inter Display");
    public Ui(){
        InstallFrame();
        Background=B(Bg); Foreground=B(White); FontFamily=InterfaceType; FontSize=14;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; UseLayoutRounding=true;
        if(Orbit.Headless){
            ShowActivated=false;ShowInTaskbar=false;Topmost=false;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Left=-30000;Top=-30000;
            SourceInitialized+=ProtectTestWindow;
        }
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        // App scope also reaches the popup trees created for hints and drop-downs.
        var resources=Application.Current==null?Resources:Application.Current.Resources;
        if(!resources.Contains("OrbitFont"))resources.Add("OrbitFont",InterfaceType);
        if(!resources.MergedDictionaries.Contains(theme))resources.MergedDictionaries.Add(theme);
    }

    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int TestWindowStyle(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
    static extern int SetTestWindowStyle(IntPtr hwnd,int index,int value);
    void ProtectTestWindow(object sender,EventArgs args){
        // ShowActivated only applies to the initial Show. A WebView2 test also
        // minimizes and restores its own window, which can otherwise take focus.
        const int GWL_EXSTYLE=-20,WS_EX_NOACTIVATE=0x08000000;
        var hwnd=new WindowInteropHelper(this).Handle;
        var source=HwndSource.FromHwnd(hwnd);
        if(source==null||hwnd==IntPtr.Zero)throw new InvalidOperationException("Isolated source not initialized.");
        SetTestWindowStyle(hwnd,GWL_EXSTYLE,TestWindowStyle(hwnd,GWL_EXSTYLE)|WS_EX_NOACTIVATE);
        if((TestWindowStyle(hwnd,GWL_EXSTYLE)&WS_EX_NOACTIVATE)==0)
            throw new InvalidOperationException("Failed to isolate the test window.");
        source.AddHook(KeepTestWindowInactive);
    }
    static IntPtr KeepTestWindowInactive(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
        const int WM_WINDOWPOSCHANGING=0x46,SWP_NOACTIVATE=0x10;
        if(message==WM_WINDOWPOSCHANGING&&lp!=IntPtr.Zero){
            // WINDOWPOS.flags follows two HWNDs and four 32-bit coordinates.
            int offset=2*IntPtr.Size+4*sizeof(int);
            Marshal.WriteInt32(lp,offset,Marshal.ReadInt32(lp,offset)|SWP_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    static readonly ResourceDictionary theme=(ResourceDictionary)XamlReader.Parse(@"
    <ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
      <Style TargetType='Button'>
        <Setter Property='Background' Value='#262932'/>
        <Setter Property='Foreground' Value='#F5F5FC'/>
        <Setter Property='HorizontalContentAlignment' Value='Center'/>
        <Setter Property='VerticalContentAlignment' Value='Center'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
          <Grid Name='surface'>
            <Border CornerRadius='8' Background='{TemplateBinding Background}'/>
            <Border Name='edge' CornerRadius='8' BorderThickness='1' Padding='{TemplateBinding Padding}'>
              <ContentPresenter VerticalAlignment='{TemplateBinding VerticalContentAlignment}'
                                HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
            </Border>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='edge' Property='Background' Value='#18C3ADFF'/>
              <Setter TargetName='edge' Property='BorderBrush' Value='#708F7BD8'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='edge' Property='BorderBrush' Value='#D6CAFF'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='surface' Property='Opacity' Value='0.74'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='surface' Property='Opacity' Value='0.48'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
      <Style TargetType='ToolTip'>
        <Setter Property='MaxWidth' Value='360'/>
        <Setter Property='Foreground' Value='#F5F5FC'/>
        <Setter Property='FontFamily' Value='{DynamicResource OrbitFont}'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
          <Border CornerRadius='7' Background='#21232F' BorderBrush='#3B3D51' BorderThickness='1' Padding='11,7'>
            <TextBlock Text='{TemplateBinding Content}' TextWrapping='Wrap'/>
          </Border>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
      <Style TargetType='ScrollBar'>
        <Setter Property='Width' Value='10'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='MinHeight' Value='0'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track Name='PART_Track' Orientation='{TemplateBinding Orientation}' IsDirectionReversed='True'>
              <Track.DecreaseRepeatButton><RepeatButton Name='previous' Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
              <Track.Thumb><Thumb>
                <Thumb.Template><ControlTemplate TargetType='Thumb'>
                  <Grid Background='Transparent'><Border Name='handle' CornerRadius='3' Margin='2' Background='#3B3E50'/></Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='handle' Property='Background' Value='#6C708A'/></Trigger>
                    <Trigger Property='IsDragging' Value='True'><Setter TargetName='handle' Property='Background' Value='#A991FF'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template>
              </Thumb></Track.Thumb>
              <Track.IncreaseRepeatButton><RepeatButton Name='next' Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
            </Track>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='Orientation' Value='Horizontal'>
              <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
              <Setter TargetName='previous' Property='Command' Value='ScrollBar.PageLeftCommand'/>
              <Setter TargetName='next' Property='Command' Value='ScrollBar.PageRightCommand'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
        <Style.Triggers>
          <Trigger Property='Orientation' Value='Horizontal'>
            <Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='10'/>
          </Trigger>
        </Style.Triggers>
      </Style>
      <Style TargetType='TextBox'>
        <Setter Property='SelectionBrush' Value='#A991FF'/>
        <Setter Property='SelectionOpacity' Value='0.45'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
          <Border Name='outline' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'>
            <ScrollViewer Name='PART_ContentHost' Focusable='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='#69667F'/></Trigger>
            <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='#A991FF'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='outline' Property='Opacity' Value='0.6'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
      <Style TargetType='CheckBox'>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Foreground' Value='#F5F5FC'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
          <DockPanel Background='Transparent'>
            <Grid Width='24' Height='24' DockPanel.Dock='Left'>
              <Border Name='edge' Width='17' Height='17' CornerRadius='5' Background='#CC181A23' BorderBrush='#9698B3' BorderThickness='1'/>
              <Path Name='check' Visibility='Collapsed' Data='M 8,12 L 10.7,15 L 16.3,9' Stroke='#181A23'
                    StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
            </Grid>
            <ContentPresenter Name='label' Margin='7,0,0,0' VerticalAlignment='Center'/>
          </DockPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='HasContent' Value='False'><Setter TargetName='label' Property='Visibility' Value='Collapsed'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='edge' Property='Background' Value='#A991FF'/>
              <Setter TargetName='edge' Property='BorderBrush' Value='#BFAFFF'/>
              <Setter TargetName='check' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#FFFFFF'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='edge' Property='BorderBrush' Value='#FFFFFF'/>
              <Setter TargetName='edge' Property='BorderThickness' Value='2'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
      <Style TargetType='ComboBoxItem'>
        <Setter Property='Foreground' Value='#F5F5FC'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
          <Border Name='face' Background='Transparent' Padding='9,6' CornerRadius='5'><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsSelected' Value='True'><Setter TargetName='face' Property='Background' Value='#342D4E'/></Trigger>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='face' Property='Background' Value='#473F6B'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
      <Style TargetType='ComboBox'>
        <Setter Property='Foreground' Value='#F5F5FC'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton Name='opener' Focusable='False' ClickMode='Press' BorderBrush='#393D50'
                          IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
              <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
                <Border Background='#13151E' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>
                  <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0' Data='M0,0 L4,4 L8,0' Stroke='#ADB1C4' StrokeThickness='1.5'/>
                </Border>
              </ControlTemplate></ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter Margin='11,0,30,0' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}' IsHitTestVisible='False'/>
            <Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True'>
              <Border MinWidth='{TemplateBinding ActualWidth}' Background='#181A23' BorderBrush='#393D50' BorderThickness='1' CornerRadius='8' Padding='4'>
                <ScrollViewer MaxHeight='{TemplateBinding MaxDropDownHeight}' VerticalScrollBarVisibility='Auto'>
                  <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='opener' Property='BorderBrush' Value='#69667F'/></Trigger>
            <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='opener' Property='BorderBrush' Value='#A991FF'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style>
    </ResourceDictionary>");
    public static TextBlock T(string s,double size=14,string color=White,bool bold=false){
        bool heading=bold&&size>=20;
        return new TextBlock{Text=s,FontSize=size,FontFamily=heading?HeadingType:InterfaceType,Foreground=B(color),
            FontWeight=heading?FontWeights.Bold:bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis};
    }
    public static Button Btn(string label,Action action,string bg=Line,string fg=White){
        if(bg=="#7057EE")bg="#6952DF";
        var b=new Button{Content=label,Background=B(bg),Foreground=B(fg),Padding=new Thickness(12,8,12,8),Cursor=Cursors.Hand,FontWeight=FontWeights.SemiBold,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        b.Click+=delegate{try{action();}catch(Exception e){Prompt(Window.GetWindow(b),e.Message,false);}};return b;
    }
    public static TextBox Field(string text,int limit=100){
        return new TextBox{Text=text,MaxLength=limit,Padding=new Thickness(10,8,10,8),Foreground=B(White),Background=B("#13151E"),BorderBrush=B("#393D50"),CaretBrush=B(White),VerticalContentAlignment=VerticalAlignment.Center};
    }
    public static Border Box(UIElement child,string bg=PanelBg,int pad=14,int radius=12){
        return new Border{Background=B(bg),Child=child,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius)};
    }
    public static StackPanel Row(params UIElement[] items){
        var r=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var x in items){if(r.Children.Count>0)((FrameworkElement)x).Margin=new Thickness(8,0,0,0);r.Children.Add(x);}return r;
    }
    public static StackPanel Col(params UIElement[] items){
        var r=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        foreach(var x in items){if(r.Children.Count>0)((FrameworkElement)x).Margin=new Thickness(0,5,0,0);r.Children.Add(x);}return r;
    }
    public static DockPanel Split(UIElement left,UIElement right){
        var p=new DockPanel();DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);p.Children.Add(left);return p;
    }
    public static void Put(DockPanel p,UIElement item,Dock dock){DockPanel.SetDock(item,dock);p.Children.Add(item);}
    public static void Gap(Panel p,FrameworkElement item,int before=0,int after=0){
        item.Margin=new Thickness(0,before,0,after);p.Children.Add(item);
    }
    static bool Prompt(Window owner,string message,bool question){
        if(Orbit.Headless){
            // A hidden test never consents to an action or waits for user input.
            if(question)return false;
            throw new InvalidOperationException(message);
        }
        var dialog=new Form(owner!=null&&owner.IsVisible?owner:null,question?"Подтверждение":"Информация",message);
        var dismiss=Btn(question?"Нет":"ОК",dialog.Close,question?Line:"#7057EE");
        dismiss.IsCancel=true;dismiss.IsDefault=true;dismiss.MinWidth=84;
        var actions=Row(dismiss);
        if(question){
            var accept=Btn("Да",delegate{dialog.DialogResult=true;},"#7057EE");
            accept.MinWidth=84;accept.Margin=new Thickness(8,0,0,0);actions.Children.Add(accept);
        }
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        Gap(dialog.Body,actions,22);
        dialog.Loaded+=delegate{dismiss.Focus();};
        return dialog.ShowDialog()==true;
    }
    public bool Confirm(string msg){return Prompt(this,msg,true);}
    public void Warn(string msg){Prompt(this,msg,false);}
    internal static void Alert(string msg){Prompt(null,msg,false);}
    public void Shot(string file){
        UpdateLayout();var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render((Visual)VisualTreeHelper.GetChild(this,0));var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(file))enc.Save(stream);
    }
}
class Form : Ui {
    public StackPanel Body=new StackPanel{Margin=new Thickness(26)};
    internal static Action<Form> InspectTestForm;
    bool accepted;
    // Native ShowDialog activates the window even if ShowActivated is false.
    // Drive only the isolated test surface directly, without a modal message loop.
    public new bool? ShowDialog(){
        if(!Orbit.Headless){
            FitToWorkArea((FrameworkElement)Content,true);
            return base.ShowDialog();
        }
        var inspect=InspectTestForm;
        InspectTestForm=null;
        if(inspect==null)throw new InvalidOperationException("Unexpected dialog in headless mode.");
        Show();
        try{UpdateLayout();inspect(this);return accepted;}
        finally{if(IsVisible)Close();}
    }
    public Form(Window owner,string title,string hint){
        Title="Orbit   /   "+title;Width=480;SizeToContent=SizeToContent.Height;MaxHeight=SystemParameters.WorkArea.Height-20;
        if(!Orbit.Headless){
            Owner=owner;ShowInTaskbar=owner==null;
            WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner;
        }
        ResizeMode=ResizeMode.NoResize;
        Content=new ScrollViewer{Content=Body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Gap(Body,T(title,22,White,true),0,7);
        var desc=T(hint,14,Muted);desc.TextWrapping=TextWrapping.Wrap;desc.LineHeight=20;Body.Children.Add(desc);
    }
    public TextBox Input(string label,string value,int limit,int height=0){
        Gap(Body,T(label,13,Muted),15,5);
        var f=Field(value,limit);
        if(height>0){
            f.Height=height;f.AcceptsReturn=true;f.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            f.TextWrapping=TextWrapping.Wrap;f.VerticalContentAlignment=VerticalAlignment.Top;
        }
        System.Windows.Automation.AutomationProperties.SetName(f,label);
        Body.Children.Add(f);return f;
    }
    public bool Run(Func<bool> save,string label="Сохранить",Button extra=null){
        var ok=Btn(label,delegate{
            if(!save())return;
            if(Orbit.Headless){accepted=true;Close();}
            else DialogResult=true;
        },"#7057EE");ok.IsDefault=true;
        var cancel=Btn("Отмена",Close);cancel.IsCancel=true;
        if(extra!=null){extra.HorizontalAlignment=HorizontalAlignment.Left;extra.Margin=new Thickness(0,0,8,0);}
        Gap(Body,Split((UIElement)extra??T(""),Row(cancel,ok)),22);return ShowDialog()==true;
    }
}
