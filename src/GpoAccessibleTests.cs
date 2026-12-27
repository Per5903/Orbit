using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using MenuCheck=GpoAccessible.MenuCheck;

partial class Orbit {
    // Only the synthetic automation peers report "onscreen". The HWND remains off
    // the desktop and inherits Ui's WS_EX_NOACTIVATE and SWP_NOACTIVATE protections.
    static T GpoFixtureNode<T>(T node,string name) where T:FrameworkElement {
        AutomationProperties.SetName(node,name);
        AutomationProperties.SetIsOffscreenBehavior(node,IsOffscreenBehavior.Onscreen);
        return node;
    }

    Action<string,string> testSink;
    static async Task CheckMenuFixture(Ui window,StackPanel layout,int pid,Action<bool,string> check){
        if(!Headless||!Isolated||!testingMode||Demo||window.IsActive||!window.IsVisible||
            window.ShowActivated||window.ShowInTaskbar||window.Topmost||window.Left>=0||window.Top>=0)
            throw new InvalidOperationException("Menu checks require a non-activating fixture.");
        var hwnd=new WindowInteropHelper(window).Handle;
        const string nick="SampleGuide";
        int clicks=0,unexpected=0;
        Func<bool> allow=()=>true;
        Func<bool> forbidden=()=>{Interlocked.Increment(ref unexpected);return false;};
        check(await Task.Run(()=>GpoAccessible.InspectMenu(hwnd,pid,forbidden,nick))==MenuCheck.Window&&
              await Task.Run(()=>GpoAccessible.InspectMenuFixture(hwnd,pid+1,forbidden,nick))==MenuCheck.Window&&
              unexpected==0,"Isolation rejects production and foreign PID probes before callbacks");
        check(await Task.Run(()=>GpoAccessible.InspectMenuFixture(hwnd,pid,()=>false,nick))==MenuCheck.Window,
              "Revoked window access cannot discover a menu");
        Func<Task<MenuCheck>> read=delegate{
            window.UpdateLayout();
            return Task.Run(()=>GpoAccessible.InspectMenuFixture(hwnd,pid,allow,nick));
        };
        layout.Children.Clear();
        var caption=window.Template.FindName("Caption",window) as FrameworkElement;
        if(caption!=null)caption.Visibility=Visibility.Collapsed;
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var result=await read();
        check(result==MenuCheck.NoControls,"Empty fixture exposes no visible child controls: "+result);
        string role=GpoMenu.Player(nick);
        layout.Children.Add(GpoFixtureNode(new TextBlock{Text=role},role));
        check(await read()==MenuCheck.NoPanel,"A visible label alone does not establish a main menu");
        var body=new StackPanel();
        layout.Children.Add(GpoFixtureNode(new GroupBox{Content=body},"Main Menu"));
        body.Children.Add(GpoFixtureNode(new TextBlock{Text="@SampleGuide"},"@SampleGuide"));
        var button=GpoFixtureNode(new Button{Content="Private Servers",Height=34,IsEnabled=false},"Private Servers");
        button.Click+=delegate{clicks++;};
        body.Children.Add(button);
        check(await read()==MenuCheck.NoPlayer,"A nickname elsewhere or without a player role cannot identify an account");
        body.Children.Add(GpoFixtureNode(new TextBlock{Text=role},role));
        check(await read()==MenuCheck.NoButton,"Disabled server button is unavailable");
        button.IsEnabled=true;
        check(await read()==MenuCheck.Ready,"Expected player and available server button share one panel");
        body.Children.Add(GpoFixtureNode(new Button{Content="Private Servers / Friends Join",Height=34},"Private Servers / Friends Join"));
        check(await read()==MenuCheck.Ambiguous,"Two available alternatives cannot authorize a menu");
        body.Children.RemoveAt(body.Children.Count-1);
        layout.Children.Add(GpoFixtureNode(new GroupBox{Height=36},"Grand Piece Online"));
        check(await read()==MenuCheck.Ambiguous,"Two candidate menu panels are ambiguous");
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        check(clicks==0&&!window.IsActive,"Menu diagnosis never invokes a control or activates the fixture");
    }
    async Task<GpoAccessible.Result> ProbeGpoFixture(Ui window,int pid,Func<bool> valid,
        string[] scope,string[] required,string[] targets,Func<string> value,bool execute){
        if(!Headless||!Isolated||Demo||window.IsActive||window.Left>=0||window.Top>=0||
            !window.IsVisible||window.ShowActivated||window.ShowInTaskbar||window.Topmost)
            throw new InvalidOperationException("Expected a non-activating local fixture.");
        window.UpdateLayout();
        IntPtr hwnd=new WindowInteropHelper(window).Handle;
        if(hwnd==IntPtr.Zero)throw new InvalidOperationException("Missing local fixture handle.");
        var result=await Task.Run(delegate{
            if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.MTA)
                throw new InvalidOperationException("Automation client requires MTA.");
            return GpoAccessible.TryFixture(hwnd,pid,valid,scope,required,targets,value,execute,testSink);
        });
        // Let the test window process any delayed layout or focus events.
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return result;
    }

    async Task GpoAccessibleTests(){
        if(!Headless||!testingMode||!Isolated||Demo||!IsTestRoot(Storage.Root))
            throw new InvalidOperationException("Accessible UI tests require an isolated test root.");
        int pid;
        using(var own=Process.GetCurrentProcess())pid=own.Id;
        var none=new string[0];
        var scope=new[]{"Fixture panel"};
        var labels=new[]{"@SampleGuide","Fixture lobby"};
        var actions=new[]{"Test action","Other action"};
        var fields=new[]{"Test entry"};
        int clicks=0,reads=0;
        Func<bool> allow=()=>true;
        Func<string> sample=delegate{Interlocked.Increment(ref reads);return "Test42";};
        var layout=new StackPanel();
        var panel=new StackPanel();
        var group=GpoFixtureNode(new GroupBox{Content=panel},"Fixture panel");
        layout.Children.Add(group);
        // These siblings deliberately cannot satisfy a requirement within "Fixture panel".
        layout.Children.Add(GpoFixtureNode(new TextBlock{Text="@OutsideGuide"},"@OutsideGuide"));
        layout.Children.Add(GpoFixtureNode(new TextBox{Text="outside"},"Test entry"));
        foreach(var name in labels)panel.Children.Add(GpoFixtureNode(new TextBlock{Text=name},name));
        var button=GpoFixtureNode(new Button{Content="Test action",Height=34},"Test action");
        AutomationProperties.SetAutomationId(button,"mock-invite");
        panel.Children.Add(button);
        var field=GpoFixtureNode(new TextBox{Text="initial",Height=34},"Test entry");
        AutomationProperties.SetAutomationId(field,"mock-code");
        string recorded="";
        testSink=(id,input)=>{
            if(id=="mock-invite"&&input==null)Interlocked.Increment(ref clicks);
            else if(id=="mock-code"&&input!=null)recorded=input;
            else throw new InvalidOperationException();
        };
        panel.Children.Add(field);
        panel.Children.Add(GpoFixtureNode(new PasswordBox{Height=34},"Protected fixture"));
        panel.Children.Add(GpoFixtureNode(new TextBox{Height=34,IsReadOnly=true},"Read only"));
        var window=GpoFixtureNode(new Ui{Title="Orbit fixture",Width=440,Height=440,Content=layout},"Orbit fixture");
        try{
            window.Show();
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Check(!window.IsActive&&!window.ShowActivated&&!window.ShowInTaskbar&&window.Left<0&&window.Top<0,
                "Local automation fixture is off the desktop and cannot activate");
            var result=await ProbeGpoFixture(window,pid,allow,none,new[]{"@OutsideGuide"},none,null,false);
            Check(result==GpoAccessible.Result.Ready,"Root text-only fixture probe "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,none,null,false);
            Check(result==GpoAccessible.Result.Ready,"Scoped fixture has both required labels "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,new[]{"@OutsideGuide"},actions,null,true);
            Check(result==GpoAccessible.Result.Missing&&clicks==0,"A different name outside the group cannot authorize a click "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,new[]{"@Sample"},actions,null,true);
            Check(result==GpoAccessible.Result.Missing&&clicks==0,"Partial names cannot authorize controls "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,actions,null,false);
            Check(result==GpoAccessible.Result.Ready&&clicks==0,"Action preview never invokes the fixture button "+result);
            result=await ProbeGpoFixture(window,pid,allow,new[]{"fixture PANEL"},labels,new[]{"TEST ACTION"},null,true);
            Check(result==GpoAccessible.Result.Done&&clicks==1,"Exact case-independent fixture action targets the sink once "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,fields,sample,false);
            Check(result==GpoAccessible.Result.Ready&&reads==0&&field.Text=="initial","Field preview does not request the value "+result);
            result=await ProbeGpoFixture(window,pid,()=>false,scope,labels,fields,sample,true);
            Check(result==GpoAccessible.Result.Unsafe&&reads==0&&field.Text=="initial","Cancelled fixture never requests the value "+result);
            result=await ProbeGpoFixture(window,-1,allow,scope,labels,fields,sample,true);
            Check(result==GpoAccessible.Result.Unsafe&&reads==0,"Invalid PID rejected for our own fixture handle "+result);
            foreach(var name in new[]{"Protected fixture","Read only"}){
                result=await ProbeGpoFixture(window,pid,allow,scope,labels,new[]{name},sample,true);
                Check(result==GpoAccessible.Result.Missing&&reads==0,"Password and read-only input refused "+name+" "+result);
            }
            result=await ProbeGpoFixture(window,pid,allow,none,labels,fields,sample,true);
            Check(result==GpoAccessible.Result.Ambiguous&&reads==0,"Duplicate fixture fields refused before value access "+result);
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,fields,sample,true);
            Check(result==GpoAccessible.Result.Done&&reads==1&&recorded=="Test42"&&field.Text=="initial"&&
                ((TextBox)layout.Children[2]).Text=="outside","Only the unique scoped field is sent to the test sink "+result);
            var alternate=GpoFixtureNode(new Button{Content="Other action",Height=34},"Other action");
            alternate.Click+=delegate{clicks++;};
            panel.Children.Add(alternate);
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,actions,null,true);
            Check(result==GpoAccessible.Result.Ambiguous&&clicks==1,"Conflicting alternative actions are ambiguous "+result);
            layout.Children.Add(GpoFixtureNode(new GroupBox{Height=36},"Fixture panel"));
            result=await ProbeGpoFixture(window,pid,allow,scope,labels,none,null,false);
            Check(result==GpoAccessible.Result.Ambiguous,"Two candidate fixture scopes are ambiguous "+result);
            var info=new StackPanel();
            info.Children.Add(GpoFixtureNode(new TextBlock{Text="Server ID: Sample_42"},"Server ID: Sample_42"));
            layout.Children.Add(GpoFixtureNode(new GroupBox{Content=info,Header="Server Info"},"Server Info"));
            window.UpdateLayout();
            var ownHandle=new WindowInteropHelper(window).Handle;
            string server="";
            result=await Task.Run(()=>GpoAccessible.ReadServerFixture(ownHandle,pid,allow,out server));
            Check(result==GpoAccessible.Result.Ready&&server=="Sample_42","Isolated server label read from the named group "+result);
            info.Children.Add(GpoFixtureNode(new TextBlock{Text="Player: @SampleGuide"},"Player: @SampleGuide"));
            info.Children.Add(GpoFixtureNode(new TextBlock{Text="First Sea"},"First Sea"));
            window.UpdateLayout();
            result=await Task.Run(()=>GpoAccessible.ReadServerFixture(ownHandle,pid,allow,out server,"Player: @SampleGuide","First Sea"));
            Check(result==GpoAccessible.Result.Ready&&server=="Sample_42","The player, sea and server must share the same scope");
            result=await Task.Run(()=>GpoAccessible.ReadServerFixture(ownHandle,pid,allow,out server,"Player: @SampleGuide","Second Sea"));
            Check(result==GpoAccessible.Result.Missing&&server=="","Wrong sea cannot match a room with the same ID");
            info.Children.Add(GpoFixtureNode(new TextBlock{Text="Server: Other_7"},"Server: Other_7"));
            window.UpdateLayout();
            result=await Task.Run(()=>GpoAccessible.ReadServerFixture(ownHandle,pid,allow,out server));
            Check(result!=GpoAccessible.Result.Ready&&String.IsNullOrEmpty(server),"Conflicting server labels yield no server value "+result);
            // Replace the previous content so all mock controls fit inside the isolated HWND.
            layout.Children.Clear();
            var invitation=new StackPanel();
            var lobby=new StackPanel();
            layout.Children.Add(GpoFixtureNode(new GroupBox{Content=invitation},"Party Invitation"));
            layout.Children.Add(GpoFixtureNode(new GroupBox{Content=lobby},"Fixture servers"));
            invitation.Children.Add(GpoFixtureNode(new TextBlock{Text="From: @Leader"},"From: @Leader"));
            lobby.Children.Add(GpoFixtureNode(new TextBlock{Text="From: @Another"},"From: @Another"));
            var accept=GpoFixtureNode(new Button{Content="Accept",Height=34},"Accept");
            AutomationProperties.SetAutomationId(accept,"fixture-accept");
            invitation.Children.Add(accept);
            var room=GpoFixtureNode(new Button{Content="Join Room-A",Height=34},"Join Room-A");
            AutomationProperties.SetAutomationId(room,"fixture-room-a");
            lobby.Children.Add(room);
            int invitations=0,joins=0;
            testSink=(id,input)=>{
                if(input!=null)throw new InvalidOperationException("Unexpected test value");
                if(id=="fixture-accept")Interlocked.Increment(ref invitations);
                else if(id=="fixture-room-a")Interlocked.Increment(ref joins);
                else throw new InvalidOperationException("Unexpected fixture control");
            };
            var inviteScope=new[]{"Party Invitation"};
            var accepted=new[]{"Accept"};
            foreach(var wrong in new[]{"From: @Another","From: @Lead","From: @Leader2"}){
                result=await ProbeGpoFixture(window,pid,allow,inviteScope,new[]{wrong},accepted,null,true);
                Check(result==GpoAccessible.Result.Missing&&invitations==0,"Invite sender must match exactly in the same group "+wrong+" "+result);
            }
            result=await ProbeGpoFixture(window,pid,allow,inviteScope,new[]{"From: @Leader"},accepted,null,true);
            Check(result==GpoAccessible.Result.Done&&invitations==1,"Matching mock invitation selects its accept sink once "+result);
            var rooms=new[]{"Fixture servers"};
            result=await ProbeGpoFixture(window,pid,allow,rooms,new[]{"From: @Leader"},new[]{"Join Room-A"},null,true);
            Check(result==GpoAccessible.Result.Missing&&joins==0,"Sender from a sibling invitation cannot authorize a room "+result);
            result=await ProbeGpoFixture(window,pid,allow,rooms,none,new[]{"Join room-a"},null,true);
            Check(result==GpoAccessible.Result.Missing&&joins==0,"Room identifier comparison is case-sensitive "+result);
            result=await ProbeGpoFixture(window,pid,allow,rooms,none,new[]{"Join Room-A"},null,true);
            Check(result==GpoAccessible.Result.Done&&joins==1&&invitations==1,"Exact mock room name selects only its join sink "+result);
            Check(!window.IsActive&&clicks==1&&reads==1,"Local automation kept the fixture inactive");
            await CheckMenuFixture(window,layout,pid,Check);
        }finally{
            testSink=null;window.Close();
        }
    }
}
