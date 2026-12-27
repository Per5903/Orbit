using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Result=GpoAccessible.Result;
using Op=GpoFlow.Op;

partial class Orbit {
    // Five deliberately synthetic windows. These English labels model the
    // experiment's requirements, not observed menus from a live game.
    sealed class SampleLobby {
        public readonly Ui Window;
        public readonly IntPtr Handle;
        public readonly string Name;
        public readonly int Index;
        public int Stage;
        public bool PartyOpen,PartyMade,Sent,Joined;
        public bool Outside,EmptyPanel,Pending;
        readonly StackPanel root=new StackPanel();
        public SampleLobby(int slot){
            Index=slot;Name="Example"+(slot+1);
            Window=GpoFixtureNode(new Ui{Title="Orbit local menu test",Content=root,Height=700,Width=470},"Sample menu");
            Window.Show();
            Handle=new WindowInteropHelper(Window).Handle;
        }
        StackPanel Section(string name){
            var box=new StackPanel();
            root.Children.Add(GpoFixtureNode(new GroupBox{Content=box},name));
            return box;
        }
        static void Label(StackPanel box,string name){
            box.Children.Add(GpoFixtureNode(new TextBlock{Text=name},name));
        }
        static void ActionButton(StackPanel box,string name,string id){
            var b=GpoFixtureNode(new Button{Content=name},name);
            AutomationProperties.SetAutomationId(b,id);
            box.Children.Add(b);
        }
        public void Paint(SampleLobby[] group){
            root.Children.Clear();
            if(Stage==0){
                var menu=Section("Main Menu");
                Label(menu,"Player: @"+Name);
                ActionButton(menu,"Private Servers","open");
            }else if(Stage<=2){
                var panel=Section("Private Servers");
                var f=GpoFixtureNode(new TextBox(),"Server Code");
                AutomationProperties.SetAutomationId(f,"field");panel.Children.Add(f);
                ActionButton(panel,"Join Server","join");
            }else if(Stage==3){
                var menu=Section("Sea Selection");
                ActionButton(menu,"First Sea","first");
                ActionButton(menu,"Second Sea","wrong-sea");
            }else if(Stage==4){
                var menu=Section("Server Selection");
                ActionButton(menu,"Join Sample-A","room");
                ActionButton(menu,"Join Sample-a","wrong-room");
            }else{
                var info=Section("Server Info");
                Label(info,"Player: @"+Name);Label(info,"First Sea");Label(info,"Server ID: Sample-A");
                if(Index==0){
                    if(!PartyOpen)ActionButton(Section("HUD"),"Party","panel");
                    else{
                        var menu=Section("Party");
                        if(!PartyMade)ActionButton(menu,"Create Party","make");
                        else{
                            foreach(var other in group.Skip(1).Where(o=>!o.Sent))
                                ActionButton(menu,"Invite @"+other.Name,"invite-"+other.Index);
                            ActionButton(menu,"Invite All","wrong-recipient");
                        }
                    }
                }else if(!Joined&&(Outside||EmptyPanel)){
                    var menu=Section("Party");
                    if(Outside){
                        Label(menu,"Not in a party");
                        ActionButton(menu,"Create Party","wrong-create");
                    }
                }
                if(Index!=0&&!Joined&&(Sent||Pending)){
                    var invitation=Section("Party Invitation");
                    Label(invitation,"From: @"+group[0].Name);
                    ActionButton(invitation,"Accept","accept");
                }
                if(PartyMade||Joined){
                    var members=Section("Party Members");Label(members,"Leader: @"+group[0].Name);
                    foreach(var other in group.Skip(1).Where(o=>o.Joined))Label(members,"@"+other.Name);
                }
            }
            Window.UpdateLayout();
        }
        public bool Inactive(){
            return !Window.IsActive&&!Window.ShowActivated&&!Window.ShowInTaskbar&&!Window.Topmost&&
                Window.Left<0&&Window.Top<0&&Window.IsVisible&&Handle!=IntPtr.Zero;
        }
        public bool Apply(string id,string input,SampleLobby[] group,int peer){
            if(id=="field"&&Stage==1&&input=="ExampleTestOnly"){Stage=2;return true;}
            if(input!=null)return false;
            if(id=="open"&&Stage==0){Stage=1;return true;}
            if(id=="join"&&Stage==2){Stage=3;return true;}
            if(id=="first"&&Stage==3){Stage=Index==0?5:4;return true;}
            if(id=="room"&&Stage==4&&Index>0&&group[0].Stage==5){Stage=5;return true;}
            if(Stage!=5)return false;
            if(id=="panel"&&Index==0&&!PartyOpen){PartyOpen=true;return true;}
            if(id=="make"&&Index==0&&PartyOpen&&!PartyMade){PartyMade=true;return true;}
            if(peer>0&&peer<group.Length&&id=="invite-"+peer&&Index==0&&PartyMade&&!group[peer].Sent){
                group[peer].Sent=true;return true;
            }
            if(id=="accept"&&Index>0&&Sent&&!Joined&&peer==0){Joined=true;return true;}
            return false;
        }
    }

    async Task ReinviteLab(SampleLobby[] test,LobbyPort port,int pid){
        const int slot=2;
        var target=test[slot];
        int invitations=0,acceptances=0,outsideChecks=0;
        Func<GpoFlow.Step,bool,Task<Result>> inspect=async (step,execute)=>{
            if(!test.All(x=>x.Inactive())||(step.Slot!=0&&step.Slot!=slot)||
                (step.Peer>=0&&step.Peer!=(step.Slot==0?slot:0)))throw new InvalidOperationException("Unexpected watch target");
            if(step.Kind==Op.OutsideParty)outsideChecks++;
            var item=test[step.Slot];
            string intended=null;
            Func<bool> valid=()=>Headless&&Isolated;
            Action<string,string> sink=(id,payload)=>{
                if(!execute||intended!=null||payload!=null)throw new InvalidOperationException("Unexpected fixture write");
                intended=id;
            };
            var answer=await Task.Run(()=>port.Route(step,execute,
                (scope,labels,buttons,secret,act)=>GpoAccessible.TryFixture(item.Handle,pid,valid,scope,labels,buttons,secret,act,sink),
                delegate(int index,out string server,string[] required){
                    return GpoAccessible.ReadServerFixture(test[index].Handle,pid,valid,out server,required);
                }));
            if(intended!=null){
                if(step.Kind==Op.Invite&&step.Slot==0&&step.Peer==slot&&intended=="invite-2")invitations++;
                else if(step.Kind==Op.Accept&&step.Slot==slot&&step.Peer==0&&intended=="accept")acceptances++;
                else throw new InvalidOperationException("Unexpected invitation recipient");
                if(answer.ResultCode!=Result.Done||!item.Apply(intended,null,test,step.Peer))
                    throw new InvalidOperationException("Unconfirmed fixture action");
                target.Outside=false;
                test[0].Paint(test);target.Paint(test);
            }
            return answer.ResultCode;
        };
        Func<GpoReinvite> create=()=>new GpoReinvite(slot,"Sample-A",inspect,CancellationToken.None);
        var watcher=create();
        Check(await watcher.Check()==GpoReinvite.State.Present&&invitations==0&&acceptances==0,
            "Confirmed party membership on both sides causes no new invitation");
        target.Sent=target.Joined=false;target.Outside=true;
        test[0].Paint(test);target.Paint(test);
        Check(await watcher.Check()==GpoReinvite.State.Restored&&outsideChecks>=2&&invitations==1&&acceptances==1&&
            test.Skip(1).All(x=>x.Joined),"One confirmed exit restores the selected follower once through the fixture sink");
        Check(await watcher.Check()==GpoReinvite.State.Present&&invitations==1&&acceptances==1,
            "Membership after restoration does not replay either action");

        // Keep the leader's Invite button available even while the target has a pending offer.
        // A stale outside label alongside that offer must never authorize a second invitation.
        var waiting=create();
        target.Sent=target.Joined=false;target.Outside=target.Pending=true;
        test[0].Paint(test);target.Paint(test);
        Check(await waiting.Check()==GpoReinvite.State.Stopped&&invitations==1&&acceptances==1,
            "An outstanding offer overrides stale outside-party controls without resending or accepting");
        target.Outside=target.Pending=false;target.EmptyPanel=true;
        target.Paint(test);
        var blank=create();
        Check(await blank.Check()==GpoReinvite.State.Stopped&&invitations==1&&acceptances==1,
            "An empty party panel is insufficient evidence of an exit");
    }

    async Task NicknameLab(SampleLobby[] test,LobbyPort port,int pid){
        // Two simulated external players. Only the leader's controls are read.
        var names=new[]{test[0].Name};
        var a=new InviteEntry(test[2].Name,true,names);
        var b=new InviteEntry(test[3].Name,false,names);
        var writes=new List<string>();
        Func<GpoFlow.Step,bool,Task<Result>> visit=async(step,send)=>{
            if(step.Slot!=0||step.Peer!=-1||!test.All(x=>x.Inactive()))throw new InvalidOperationException();
            var hwnd=test[0].Handle;
            Func<bool> valid=()=>Headless&&Isolated;
            string target=null;
            Action<string,string> sink=(id,payload)=>{
                if(!send||payload!=null||target!=null||id!="invite-2"&&id!="invite-3")throw new InvalidOperationException();
                target=id;
            };
            var reply=await Task.Run(()=>port.Route(step,send,
                (scope,labels,buttons,secret,act)=>GpoAccessible.TryFixture(hwnd,pid,valid,scope,labels,buttons,secret,act,sink),
                delegate(int index,out string room,string[] labels){
                    if(index!=0)throw new InvalidOperationException();
                    return GpoAccessible.ReadServerFixture(hwnd,pid,valid,out room,labels);
                }));
            if(target!=null)writes.Add(target);
            return reply.ResultCode;
        };
        Func<InviteEntry,Task<string>> probe=e=>e.Probe("Sample-A",visit,CancellationToken.None);
        test[2].Sent=test[2].Joined=test[3].Sent=test[3].Joined=false;
        test[0].Paint(test);
        await probe(a);await probe(b);
        Check(a.Pending&&!b.Pending&&writes.SequenceEqual(new[]{"invite-2"}),
            "Named party controls address only the enabled user in the leader window");
        a.Enable(false);b.Enable(true);await probe(b);a.Enable(true);await probe(a);
        Check(a.Pending&&b.Pending&&writes.SequenceEqual(new[]{"invite-2","invite-3"}),
            "Switching recipients does not replay a pending invitation through Windows");
        test[2].Joined=true;test[0].Paint(test);await probe(a);
        Check(!a.Pending&&b.Pending&&writes.Count==2,"A visible membership clears only one pending name");
        test[2].Joined=false;test[0].Paint(test);await probe(a);await probe(a);
        Check(a.Pending&&writes.SequenceEqual(new[]{"invite-2","invite-3","invite-2"}),
            "A new confirmed absence re-arms a single addressed invitation through the test sink");
    }

    async Task GpoLab(){
        if(!Headless||Demo||!testingMode||!Isolated||!IsTestRoot(Storage.Root)||sessions.Count!=0||seen.Count!=0)
            throw new InvalidOperationException();
        int pid;using(var own=Process.GetCurrentProcess())pid=own.Id;
        var test=new SampleLobby[5];
        try{
            for(int i=0;i<5;i++)test[i]=new SampleLobby(i);
            foreach(var item in test)item.Paint(test);
            Check(test.All(x=>x.Inactive())&&test.Select(x=>x.Handle).Distinct().Count()==5,
                "Five independent, inactive windows belong only to the fixture");
            var windows=test.Select(x=>new GpoWindow(pid,x.Handle,"","example-"+x.Index,x.Name)).ToArray();
            int requested=0,writes=0,probes=0,arrivals=0,members=0;
            var port=new LobbyPort(windows,"First Sea",CancellationToken.None,()=>true,
                delegate{Interlocked.Increment(ref requested);return "ExampleTestOnly";});
            var flow=new GpoFlow(5,true,async step=>{
                if(!test.All(x=>x.Inactive()))throw new InvalidOperationException("Lost isolation");
                var item=test[step.Slot];
                string intended=null,value=null;
                Func<bool> valid=()=>Headless&&Isolated;
                Action<string,string> sink=(id,payload)=>{
                    if(intended!=null)throw new InvalidOperationException("Repeated action");
                    intended=id;value=payload;
                };
                Func<bool,LobbyPort.Answer> route=send=>port.Route(step,send,
                    (scope,labels,targets,secret,execute)=>GpoAccessible.TryFixture(item.Handle,pid,valid,scope,labels,targets,secret,execute,sink),
                    delegate(int slot,out string server,string[] required){
                        return GpoAccessible.ReadServerFixture(test[slot].Handle,pid,valid,out server,required);
                    });
                int before=requested;
                var preview=await Task.Run(()=>route(false));probes++;
                if(preview.ResultCode!=Result.Ready||intended!=null||requested!=before)
                    throw new InvalidOperationException("Unexpected discovery "+step.Kind+" "+step.Slot+" "+preview.ResultCode);
                if(!step.Writes)return new GpoFlow.Reply(true,preview.Server);
                var result=await Task.Run(()=>route(true));
                if(result.ResultCode!=Result.Done||intended==null||!item.Apply(intended,value,test,step.Peer))
                    throw new InvalidOperationException("Unexpected action "+step.Kind+" "+step.Slot+" "+result.ResultCode);
                writes++;
                item.Paint(test);
                if(step.Peer>=0)test[step.Peer].Paint(test);
                return new GpoFlow.Reply(true);
            },(slot,member)=>{
                if(member)members++;else arrivals++;
            },CancellationToken.None);
            Check(await flow.Run()&&probes==102,"All 102 flow steps resolved against the five local WPF menus");
            Check(requested==5&&writes==34,"Five field assignments and exactly 34 intended actions, no discovery writes");
            Check(arrivals==5&&test.All(x=>x.Stage==5),"All five simulated windows reached one case-sensitive destination");
            Check(members==5&&test[0].PartyMade&&test.Skip(1).All(x=>x.Sent&&x.Joined),
                "Exactly four addressed invitations and four matching acceptances in the fixture");
            await ReinviteLab(test,port,pid);
            await NicknameLab(test,port,pid);
            Check(requested==5,"The party watcher never requests the private server code");
            Check(test.All(x=>x.Inactive())&&sessions.Count==0&&seen.Count==0&&!IsActive,
                "Mock activity left the manager and all windows inactive");
            Check(true,"GPO lab complete");
        }finally{
            foreach(var item in test)if(item!=null)item.Window.Close();
        }
    }
}
