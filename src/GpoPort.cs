using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using Op=GpoFlow.Op;
using Result=GpoAccessible.Result;

partial class Orbit {
    // All UIA references stay on a worker. No desktop enumeration, clipboard
    // use, foreground changes, keyboard messages, mouse input or screen scraping.
    sealed class GpoWindow {
        public readonly int Pid;
        public readonly IntPtr Handle;
        public readonly string Native,Owner,Nick;
        public GpoWindow(int pid,IntPtr hwnd,string native,string owner,string nick){
            Pid=pid;Handle=hwnd;Native=native;Owner=owner;Nick=nick;
        }
        public bool Same(bool allowMinimized=false){
            if(Isolated||Handle==IntPtr.Zero||!LaunchFlight.Strong(Native))return false;
            try{
                using(var p=Process.GetProcessById(Pid)){
                    return p.SessionId==Players.Session&&p.ProcessName=="RobloxPlayerBeta"&&
                        LoadMeter.Key(p)==Native&&p.MainWindowHandle==Handle&&
                        (allowMinimized||!LoadMeter.IsIconic(Handle))&&!PlayerDialog(p)&&!p.HasExited;
                }
            }catch{return false;}
        }
    }

    sealed class LobbyPort {
        static readonly string[] none=new string[0],privatePanel={"Private Servers"},field={"Server Code"},
            submit={"Join Server","Join Private Server"},choice={"Select Destination","Sea Selection","Select Sea","Select Server"},
            worlds={"Server Info","Private Server Info"},party={"Party"},members={"Party Members"};
        readonly GpoWindow[] windows;
        readonly string target;
        readonly CancellationToken cancel;
        readonly Func<bool> fresh;
        readonly Func<string> secret;
        public LobbyPort(GpoWindow[] group,string world,CancellationToken stop,Func<bool> recent,Func<string> value){
            windows=group;target=world;cancel=stop;fresh=recent;secret=value;
        }
        internal sealed class Answer {
            internal readonly Result ResultCode;
            internal readonly string Server,FailureHint;
            internal Answer(Result result,string server=null,string failureHint=null){
                ResultCode=result;Server=server;FailureHint=failureHint;
            }
        }
        internal static bool ValidPeer(Op op,int slot,int peer,int total){
            if(op==Op.NickMembership||op==Op.NickInvite)return total>=1&&total<=Orbit.GroupLimit&&slot==0&&peer==-1;
            if(total<2||total>Orbit.GroupLimit||slot<0||slot>=total)return false;
            if(op==Op.Invite)return slot==0&&peer>0&&peer<total;
            if(op==Op.Accept||op==Op.OutsideParty)return slot!=0&&peer==0;
            if(op==Op.Membership)return peer>=0&&peer<total&&peer!=slot&&(peer==0||slot==0);
            return peer==-1;
        }
        bool ValidStep(GpoFlow.Step step,bool execute){
            if(step==null||windows==null||!ValidPeer(step.Kind,step.Slot,step.Peer,windows.Length))return false;
            if(windows[0]==null||windows[step.Slot]==null||step.Peer>=0&&windows[step.Peer]==null)return false;
            bool named=step.Kind==Op.NickMembership||step.Kind==Op.NickInvite;
            if(!named&&step.Recipient!=null)return false;
            if(!named&&step.Kind!=Op.Invite)return true;
            string recipient=named?step.Recipient:windows[step.Peer].Nick;
            return (!execute||step.Writes)&&!String.IsNullOrWhiteSpace(step.Server)&&
                !String.IsNullOrWhiteSpace(target)&&InviteNick(windows[0].Nick)&&
                InviteNick(recipient)&&!String.Equals(recipient,windows[0].Nick,StringComparison.OrdinalIgnoreCase);
        }
        static readonly Answer denied=new Answer(Result.Unsafe);
        static readonly Answer invalidCode=new Answer(Result.Unsafe,null,"Неверный код приватного сервера. Проверьте код в GPO.");
        static readonly Answer unavailableWorld=new Answer(Result.Unsafe,null,"Выбранный мир недоступен. Проверьте выбор мира в GPO.");
        static readonly Answer differentServer=new Answer(Result.Unsafe,null,"ID сервера отличается от подтверждённого. Сверьте сервер с лидером.");
        internal Answer Perform(GpoFlow.Step step,bool execute){
            if(Isolated||cancel.IsCancellationRequested||!ValidStep(step,execute))return denied;
            var w=windows[step.Slot];
            using(var lease=Process.GetProcessById(w.Pid)){
                if(!w.Same()||LoadMeter.Key(lease)!=w.Native)return denied;
                return WithLease(step,execute,w,lease);
            }
        }
        Answer WithLease(GpoFlow.Step step,bool execute,GpoWindow w,Process lease){
            Func<bool> valid=()=>!cancel.IsCancellationRequested&&fresh()&&!lease.HasExited&&
                LoadMeter.ForegroundPid(w.Handle)==w.Pid;
            if(!valid())return denied;
            return Route(step,execute,
                (scope,labels,buttons,value,act)=>GpoAccessible.Try(w.Handle,w.Pid,valid,scope,labels,buttons,value,act),
                delegate(int index,out string room,string[] labels){
                    if(index==step.Slot)return GpoAccessible.ReadServer(w.Handle,w.Pid,valid,out room,labels);
                    room="";
                    if(index!=step.Peer||index<0||!valid())return Result.Unsafe;
                    var peer=windows[index];
                    if(!peer.Same())return Result.Unsafe;
                    return GpoAccessible.ReadServer(peer.Handle,peer.Pid,()=>!cancel.IsCancellationRequested&&fresh()&&peer.Same(),out room,labels);
                });
        }

        internal delegate Result InspectRoom(int slot,out string room,params string[] required);
        // A missing or unreadable ID is never evidence of a different server.
        Answer ServerIssue(string expected,string observed){
            if(String.IsNullOrWhiteSpace(observed)||expected!=null&&String.IsNullOrWhiteSpace(expected)||
                cancel.IsCancellationRequested||!fresh())return denied;
            return expected==null||expected==observed?null:differentServer;
        }
        Answer PeerIssue(GpoFlow.Step step,InspectRoom read){
            if(step.Peer<0)return null;
            string room;
            if(read(step.Peer,out room,GpoMenu.Player(windows[step.Peer].Nick),target)!=Result.Ready)return denied;
            return ServerIssue(step.Server,room);
        }
        // Only look for exact, known text controls in the relevant panel after
        // Join. Missing controls and ambiguous panels cannot establish a cause.
        static Result RefusalLabel(Func<string[],string[],Result> see,string[] scope,params string[] names){
            var result=see(scope,none);
            if(result!=Result.Ready)return result;
            foreach(var name in names){
                result=see(scope,new[]{name});
                if(result!=Result.Missing)return result;
            }
            return Result.Missing;
        }
        Answer JoinIssue(Func<string[],string[],Result> see){
            var code=RefusalLabel(see,privatePanel,"Invalid Server Code","Invalid Private Server Code",
                "Incorrect Server Code","Invalid Code");
            if(code!=Result.Ready&&code!=Result.Missing)return denied;
            var world=RefusalLabel(see,choice,target+" is unavailable",target+" is locked",
                "Destination unavailable","World unavailable");
            if(world!=Result.Ready&&world!=Result.Missing||cancel.IsCancellationRequested||!fresh())return denied;
            if(code==Result.Ready)return world==Result.Ready?denied:invalidCode;
            return world==Result.Ready?unavailableWorld:null;
        }
        // Keep the lookup and decision logic identical in the isolated lab.
        // Only WithLease provides production callbacks to this code.
        internal Answer Route(GpoFlow.Step step,bool execute,
                Func<string[],string[],string[],Func<string>,bool,Result> probe,InspectRoom read){
            if(cancel.IsCancellationRequested||!ValidStep(step,execute)||!fresh())return denied;
            var w=windows[step.Slot];
            string self="@"+w.Nick,player=GpoMenu.Player(w.Nick);
            string leader="Leader: @"+windows[0].Nick;
            string other=step.Peer<0?"":"@"+windows[step.Peer].Nick;
            Func<string[],string[],string[],Result> actOn=(scope,labels,buttons)=>probe(scope,labels,buttons,null,execute);
            Func<string[],string[],Result> see=(scope,labels)=>probe(scope,labels,none,null,false);
            string id;
            Result state;
            Answer issue;
            switch(step.Kind){
                case Op.Menu:
                    return new Answer(probe(GpoMenu.Panels,new[]{player},GpoMenu.Buttons,null,false));
                case Op.Open:
                    return new Answer(actOn(GpoMenu.Panels,new[]{player},GpoMenu.Buttons));
                case Op.CheckField:
                case Op.Fill:
                    // Keep the secret out of the discovery pass. The adapter will
                    // call the supplier only at the final, validated write.
                    if(step.Kind==Op.Fill&&probe(privatePanel,none,submit,null,false)!=Result.Ready)return denied;
                    return new Answer(probe(privatePanel,none,field,secret,step.Kind==Op.Fill&&execute));
                case Op.CheckJoin:
                case Op.Join:
                    if(probe(privatePanel,none,field,secret,false)!=Result.Ready)return denied;
                    return new Answer(probe(privatePanel,none,submit,null,step.Kind==Op.Join&&execute));
                case Op.Destination:
                    state=see(worlds,new[]{player,target});
                    if(state==Result.Ready)return new Answer(Result.Ready);
                    if(state!=Result.Missing)return new Answer(state);
                    return JoinIssue(see)??new Answer(actOn(choice,none,new[]{target}));
                case Op.PickServer:
                    if(String.IsNullOrEmpty(step.Server)||step.Slot==0)return denied;
                    state=read(step.Slot,out id);
                    if(state==Result.Ready){
                        string confirmed;
                        if(read(step.Slot,out confirmed,player,target)!=Result.Ready||confirmed!=id)return denied;
                        return ServerIssue(step.Server,id)??new Answer(Result.Ready);
                    }
                    if(state!=Result.Missing)return new Answer(state);
                    return JoinIssue(see)??new Answer(actOn(new[]{"Select Server","Server Selection"},none,new[]{"Join "+step.Server}));
                case Op.World:
                    state=read(step.Slot,out id,player,target);
                    if(state==Result.Ready)return ServerIssue(step.Server,id)??new Answer(state,id);
                    if(state!=Result.Missing)return new Answer(state);
                    return JoinIssue(see)??new Answer(state);
            }
            // Even when a confirmation arrives late, never operate on a different
            // server. Verify both ends immediately before dispatch.
            if(String.IsNullOrEmpty(step.Server))return denied;
            state=read(step.Slot,out id,player,target);
            // A missing server label must never look like a missing party member.
            if(state!=Result.Ready)return step.Peer>=0||step.Kind==Op.NickMembership||step.Kind==Op.NickInvite
                ?denied:new Answer(state);
            issue=ServerIssue(step.Server,id)??PeerIssue(step,read);
            if(issue!=null)return issue;
            if(step.Kind==Op.NickMembership||step.Kind==Op.NickInvite||step.Kind==Op.Invite){
                string nick=step.Kind==Op.Invite?other:"@"+step.Recipient;
                if(see(members,new[]{leader})!=Result.Ready)return denied;
                state=see(members,step.Kind==Op.NickMembership?new[]{leader,nick}:new[]{nick});
                if(state==Result.Ready)return step.Kind==Op.NickMembership?new Answer(Result.Ready):denied;
                if(state!=Result.Missing||see(members,new[]{leader})!=Result.Ready)return denied;
                if(step.Kind==Op.NickMembership){
                    if(read(step.Slot,out id,player,target)!=Result.Ready)return denied;
                    return ServerIssue(step.Server,id)??new Answer(Result.Missing);
                }

                // Both invitation paths must reject a stale button next to an
                // outgoing status, whether it appears as text or as an action.
                string[] pending={"Invited "+nick,"Pending "+nick};
                foreach(var panel in new[]{party,members}){
                    foreach(var label in pending)if(see(panel,new[]{label})!=Result.Missing)return denied;
                    if(probe(panel,none,pending,null,false)!=Result.Missing)return denied;
                }
                if(execute){
                    if(see(members,new[]{nick})!=Result.Missing||see(members,new[]{leader})!=Result.Ready||
                        read(step.Slot,out id,player,target)!=Result.Ready)return denied;
                    issue=ServerIssue(step.Server,id)??PeerIssue(step,read);
                    if(issue!=null)return issue;
                }
                if(cancel.IsCancellationRequested||!fresh())return denied;
                return new Answer(actOn(party,none,new[]{"Invite "+nick,"Invite "+nick+" to Party"}));
            }
            switch(step.Kind){
                case Op.OpenParty:
                    state=see(party,none);
                    if(state!=Result.Missing)return new Answer(state);
                    return new Answer(actOn(new[]{"HUD","Grand Piece Online"},none,party));
                case Op.CreateParty:
                    state=see(members,new[]{leader});
                    if(state!=Result.Missing)return new Answer(state);
                    if(see(members,none)!=Result.Missing)return denied;
                    return new Answer(actOn(party,none,new[]{"Create Party"}));
                case Op.LeaderParty:
                    return new Answer(see(members,new[]{leader}));
                case Op.OutsideParty:
                    if(execute||see(members,none)!=Result.Missing||
                       see(new[]{"Party Invitation","Party Invite"},none)!=Result.Missing)return denied;
                    return new Answer(probe(party,new[]{"Not in a party"},new[]{"Create Party"},null,false));
                case Op.Accept:
                    return new Answer(actOn(new[]{"Party Invitation","Party Invite"},new[]{"From: "+other},new[]{"Accept","Accept Invitation"}));
                case Op.Membership:
                    return new Answer(see(members,new[]{leader,step.Slot==0?other:self}));
                default:return denied;
            }
        }
    }
    static string ReadGpoCode(SecureString code){
        if(code==null||!ValidPartyCode(code))throw new InvalidOperationException();
        var ptr=Marshal.SecureStringToGlobalAllocUnicode(code);
        try{return Marshal.PtrToStringUni(ptr,code.Length);}
        finally{Marshal.ZeroFreeGlobalAllocUnicode(ptr);}
    }
}
