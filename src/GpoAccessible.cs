using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

// A probe is confined to the caller's previously verified window. The caller
// owns the process-start identity and session cancellation, checked by valid.
internal static class GpoAccessible {
    internal enum Result { Missing, Ready, Done, Ambiguous, Unsafe, Failed }
    internal enum MenuCheck { Window, NoControls, NoPanel, NoPlayer, NoButton, Ambiguous, Ready }

    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
    const uint RootWindow=2;
    static readonly string[] NoNames=new string[0];
    static readonly string[] ServerScopes={"Server Info","Private Server Info"};

    internal static Result Try(IntPtr hwnd,int pid,Func<bool> valid,string[] scope,string[] required,
                                string[] targets,Func<string> value,bool execute){
        string ignored;
        return Probe(false,hwnd,pid,valid,scope,required,targets,value,execute,false,out ignored);
    }
    internal static Result TryFixture(IntPtr hwnd,int pid,Func<bool> valid,string[] scope,string[] required,
                                       string[] targets,Func<string> value,bool execute,Action<string,string> fixtureSink=null){
        string ignored;
        return Probe(true,hwnd,pid,valid,scope,required,targets,value,execute,false,out ignored,fixtureSink);
    }
    internal static Result ReadServer(IntPtr hwnd,int pid,Func<bool> valid,out string server,params string[] required){
        return Probe(false,hwnd,pid,valid,ServerScopes,required,NoNames,null,false,true,out server);
    }
    internal static Result ReadServerFixture(IntPtr hwnd,int pid,Func<bool> valid,out string server,params string[] required){
        return Probe(true,hwnd,pid,valid,ServerScopes,required,NoNames,null,false,true,out server);
    }

    internal static MenuCheck InspectMenu(IntPtr hwnd,int pid,Func<bool> valid,string nick){
        return InspectMenu(false,hwnd,pid,valid,nick);
    }
    internal static MenuCheck InspectMenuFixture(IntPtr hwnd,int pid,Func<bool> valid,string nick){
        return InspectMenu(true,hwnd,pid,valid,nick);
    }
    static MenuCheck InspectMenu(bool fixture,IntPtr hwnd,int pid,Func<bool> valid,string nick){
        try{
            if(String.IsNullOrWhiteSpace(nick)||nick.Length>20)return MenuCheck.NoPlayer;
            var scan=OpenWindow(fixture,hwnd,pid,valid);
            return scan==null?MenuCheck.Window:scan.Menu(GpoMenu.Player(nick));
        }catch{return MenuCheck.Window;}
    }

    static string[] Names(string[] source){
        if(source==null||source.Length>16)throw new OperationCanceledException();
        var result=new string[source.Length];
        for(int i=0;i<source.Length;i++){
            string item=source[i];
            if(String.IsNullOrWhiteSpace(item)||item.Length>128)throw new OperationCanceledException();
            result[i]=item.Trim();
        }
        return result;
    }
    static Scan OpenWindow(bool fixture,IntPtr hwnd,int pid,Func<bool> valid){
        // Reject production probes in isolation before touching a handle or caller callback.
        if(Orbit.Isolated!=fixture||Orbit.Headless!=fixture||pid<=0||hwnd==IntPtr.Zero||valid==null||
            Thread.CurrentThread.GetApartmentState()!=ApartmentState.MTA)return null;
        if((pid==GetCurrentProcessId())!=fixture)return null;
        var scan=new Scan(hwnd,pid,valid);
        scan.Guard();
        if(!fixture)using(var player=Process.GetProcessById(pid)){
            if(player.SessionId!=Players.Session||player.ProcessName!="RobloxPlayerBeta"||
                player.MainWindowHandle!=hwnd||player.HasExited)return null;
        }
        scan.Open();
        return scan;
    }
    static Result Probe(bool fixture,IntPtr hwnd,int pid,Func<bool> valid,string[] scope,string[] required,
                        string[] targets,Func<string> value,bool execute,bool readServer,out string server,Action<string,string> fixtureSink=null){
        server="";
        try{
            var scan=OpenWindow(fixture,hwnd,pid,valid);
            if(scan==null)return Result.Unsafe;
            scope=Names(scope);required=Names(required);targets=Names(targets);
            AutomationElement container;
            Result result=scan.Scope(scope,readServer,out container);
            if(result!=Result.Ready)return result;
            if(readServer)return scan.Server(container,required,out server);
            AutomationElement target;
            result=scan.Match(container,required,targets,value!=null,out target);
            if(result!=Result.Ready||!execute||target==null)return result;

            // A preview never obtains a code. Verify uniqueness again after the
            // supplier returns and never retry a write, including on an exception.
            scan.Guard();
            string input=value==null?null:value();
            if(value!=null&&(String.IsNullOrEmpty(input)||input.Length>128))return Result.Unsafe;
            AutomationElement current,confirmed;
            result=scan.Scope(scope,false,out current);
            if(result!=Result.Ready)return result;
            if(!Automation.Compare(container,current))return Result.Unsafe;
            result=scan.Match(current,required,targets,value!=null,out confirmed);
            if(result!=Result.Ready)return result;
            if(confirmed==null||!Automation.Compare(target,confirmed))return Result.Unsafe;
            if(fixture&&fixtureSink==null||!fixture&&fixtureSink!=null)return Result.Unsafe;
            return scan.Write(confirmed,input,fixtureSink);
        }catch(OperationCanceledException){return Result.Unsafe;}
        catch(ElementNotAvailableException){return Result.Missing;}
        catch(ElementNotEnabledException){return Result.Missing;}
        catch{return Result.Failed;}
    }

    sealed class Scan {
        readonly IntPtr hwnd;
        readonly int pid;
        readonly Func<bool> valid;
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly CacheRequest metadata=new CacheRequest();
        AutomationElement root;
        int visited;
        long nextValidation;
        public Scan(IntPtr handle,int process,Func<bool> current){
            hwnd=handle;pid=process;valid=current;
            // Read only control metadata in one call per child, never bulk
            // names, values, text patterns or descendants.
            metadata.TreeScope=TreeScope.Element;
            metadata.Add(AutomationElement.ProcessIdProperty);
            metadata.Add(AutomationElement.NativeWindowHandleProperty);
            metadata.Add(AutomationElement.ControlTypeProperty);
            metadata.Add(AutomationElement.IsEnabledProperty);
            metadata.Add(AutomationElement.IsOffscreenProperty);
            metadata.Add(AutomationElement.IsPasswordProperty);
        }
        // Also bound sibling walks and nested containers. An incomplete traversal
        // cannot establish uniqueness. No desktop search or unbounded FindAll.
        public void Guard(bool traversal=false){
            long now=time.ElapsedMilliseconds;
            if(now>3000)throw new OperationCanceledException();
            if(!traversal||now>=nextValidation){
                if(!valid())throw new OperationCanceledException();
                nextValidation=now+35;
            }
            if(time.ElapsedMilliseconds>3000||LoadMeter.ForegroundPid(hwnd)!=pid||
                GetAncestor(hwnd,RootWindow)!=hwnd||!IsWindowVisible(hwnd)||!IsWindowEnabled(hwnd)||
                IsIconic(hwnd))throw new OperationCanceledException();
        }
        public void Open(){
            Guard();
            root=AutomationElement.FromHandle(hwnd);
            CheckRoot();
        }
        void CheckRoot(){
            Guard();
            if(root==null||root.Current.ProcessId!=pid||
                root.Current.NativeWindowHandle!=unchecked((int)hwnd.ToInt64())||
                !root.Current.IsEnabled||root.Current.IsOffscreen)throw new OperationCanceledException();
        }
        bool Available(AutomationElement element,bool cached=false){
            Guard(cached);
            var info=cached?element.Cached:element.Current;
            if(info.ProcessId!=pid)throw new OperationCanceledException();
            int native=info.NativeWindowHandle;
            if(native!=0){
                IntPtr handle=new IntPtr(native);
                if(LoadMeter.ForegroundPid(handle)!=pid||GetAncestor(handle,RootWindow)!=hwnd)
                    throw new OperationCanceledException();
            }
            return info.IsEnabled&&!info.IsOffscreen&&!info.IsPassword;
        }
        static bool Container(ControlType kind,bool server){
            return kind==ControlType.Group||kind==ControlType.Pane||kind==ControlType.Custom||
                kind==ControlType.TabItem||(!server&&kind==ControlType.Window);
        }
        IEnumerable<AutomationElement> Children(AutomationElement parent,int depth,bool serverInfo){
            Guard(true);
            if(depth>14)throw new OperationCanceledException();
            var walker=TreeWalker.ControlViewWalker;
            var child=walker.GetFirstChild(parent,metadata);
            while(child!=null){
                if(++visited>768)throw new OperationCanceledException();
                if(Available(child,true)){
                    var kind=child.Cached.ControlType;
                    yield return child;
                    // Skip documents, lists, edit contents, password boxes and
                    // nested named panels inside the server information pane.
                    if((Container(kind,false)||kind==ControlType.Tab||kind==ControlType.ToolBar)&&
                        (!serverInfo||String.IsNullOrWhiteSpace(child.Current.Name))){
                        foreach(var nested in Children(child,depth+1,serverInfo))yield return nested;
                    }
                }
                Guard(true);
                child=walker.GetNextSibling(child,metadata);
            }
        }
        static bool Named(AutomationElement item,string[] names){
            var name=(item.Current.Name??"").Trim();
            foreach(var wanted in names){
                // Keep the selected server identifier case-sensitive.
                var mode=wanted.StartsWith("Join ",StringComparison.Ordinal)?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
                if(String.Equals(name,wanted,mode))return true;
            }
            return false;
        }
        public Result Scope(string[] names,bool server,out AutomationElement found){
            CheckRoot();
            found=null;
            if(names.Length==0){found=root;return Result.Ready;}
            foreach(var item in Children(root,0,false)){
                if(!Container(item.Cached.ControlType,server)||!Named(item,names))continue;
                if(found!=null)return Result.Ambiguous;
                found=item;
            }
            CheckRoot();
            return found==null?Result.Missing:Result.Ready;
        }
        // Test a required name in the provider. No unrelated text or field
        // values are fetched from the accessibility tree.
        static bool Label(AutomationElement item,string name){
            var exact=new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase);
            return item.FindFirst(TreeScope.Element,exact)!=null;
        }
        // A separate read-only path. Match whitelisted names in the provider,
        // never fetch free text, retain a UI tree or obtain an input value.
        static bool MenuName(AutomationElement item,string[] names){
            foreach(var name in names)if(Label(item,name))return true;
            return false;
        }
        public MenuCheck Menu(string player){
            AutomationElement panel=null,identity=null,button=null;
            bool hasChildren=false;
            foreach(var item in Children(root,0,false)){
                hasChildren=true;
                if(!Container(item.Cached.ControlType,false)||!MenuName(item,GpoMenu.Panels))continue;
                if(panel!=null)return MenuCheck.Ambiguous;
                panel=item;
            }
            CheckRoot();
            if(!hasChildren)return MenuCheck.NoControls;
            if(panel==null||!Available(panel))return MenuCheck.NoPanel;
            foreach(var item in Children(panel,0,false)){
                var kind=item.Cached.ControlType;
                if(kind==ControlType.Text&&Label(item,player)){
                    if(identity!=null)return MenuCheck.Ambiguous;
                    identity=item;
                }
                if(kind==ControlType.Button&&MenuName(item,GpoMenu.Buttons)&&Pattern(item,false)!=null){
                    if(button!=null)return MenuCheck.Ambiguous;
                    button=item;
                }
            }
            CheckRoot();
            if(!Available(panel)||!MenuName(panel,GpoMenu.Panels))return MenuCheck.NoPanel;
            if(identity==null||!Available(identity)||!Label(identity,player))return MenuCheck.NoPlayer;
            if(button==null||!Available(button)||!MenuName(button,GpoMenu.Buttons)||Pattern(button,false)==null)
                return MenuCheck.NoButton;
            Guard();
            return MenuCheck.Ready;
        }
        static object Pattern(AutomationElement item,bool entry){
            object pattern;
            if(!item.TryGetCurrentPattern(entry?ValuePattern.Pattern:InvokePattern.Pattern,out pattern))return null;
            if(entry&&((ValuePattern)pattern).Current.IsReadOnly)return null;
            return pattern;
        }
        public Result Match(AutomationElement panel,string[] required,string[] targets,bool entry,out AutomationElement found){
            found=null;
            if(!Available(panel))return Result.Missing;
            if(targets.Length==0&&required.Length==0)return Result.Ready;
            var missing=new HashSet<string>(required,StringComparer.OrdinalIgnoreCase);
            var kind=entry?ControlType.Edit:ControlType.Button;
            foreach(var item in Children(panel,0,false)){
                var type=item.Cached.ControlType;
                if(type==ControlType.Text&&missing.Count>0){
                    foreach(var name in required)if(missing.Contains(name)&&Label(item,name))missing.Remove(name);
                }
                if(targets.Length==0||type!=kind||!Named(item,targets)||Pattern(item,entry)==null)continue;
                if(found!=null)return Result.Ambiguous;
                found=item;
            }
            CheckRoot();
            return missing.Count!=0||targets.Length!=0&&found==null?Result.Missing:Result.Ready;
        }
        public Result Write(AutomationElement target,string input,Action<string,string> fixtureSink){
            CheckRoot();
            if(!Available(target))return Result.Missing;
            object pattern=Pattern(target,input!=null);
            if(pattern==null)return Result.Missing;
            Guard();
            // Invoking a real provider can activate the window. An isolated
            // test verifies discovery, policy and the intended write only.
            if(Orbit.Isolated){
                if(fixtureSink==null||!Orbit.Headless)return Result.Unsafe;
                fixtureSink(target.Current.AutomationId,input);
                return Result.Done;
            }
            if(input==null)((InvokePattern)pattern).Invoke();
            else ((ValuePattern)pattern).SetValue(input);
            return Result.Done;
        }
        public Result Server(AutomationElement panel,string[] required,out string server){
            server="";
            if(!Available(panel))return Result.Missing;
            var missing=new HashSet<string>(required,StringComparer.OrdinalIgnoreCase);
            string candidate=null;
            foreach(var item in Children(panel,0,true)){
                if(item.Cached.ControlType!=ControlType.Text)continue;
                string text=(item.Current.Name??"").Trim(' ');
                int offset=text.StartsWith("Server ID: ",StringComparison.OrdinalIgnoreCase)?11:
                    text.StartsWith("Server: ",StringComparison.OrdinalIgnoreCase)?8:0;
                if(offset==0){
                    missing.Remove(text);continue;
                }
                if(candidate!=null)return Result.Ambiguous;
                string id=text.Substring(offset).Trim(' ');
                if(id.Length<1||id.Length>48)return Result.Missing;
                foreach(char ch in id)if(!(ch>='a'&&ch<='z'||ch>='A'&&ch<='Z'||ch>='0'&&ch<='9'||
                    ch==' '||ch=='-'||ch=='_'))return Result.Missing;
                candidate=id;
            }
            CheckRoot();
            if(missing.Count!=0||candidate==null||!Available(panel)||!Named(panel,ServerScopes))return Result.Missing;
            Guard();server=candidate;return Result.Ready;
        }
    }
}
