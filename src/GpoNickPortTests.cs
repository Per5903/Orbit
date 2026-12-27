using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NickOp=GpoFlow.Op;
using NickResult=GpoAccessible.Result;

partial class Orbit {
    // Synthetic leader and optionally a local recipient. No OS handles.
    sealed class NickPortFixture {
        readonly LobbyPort port;
        public readonly HashSet<string> Roster=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Leader: @SampleLead"};
        public readonly HashSet<string> Labels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Buttons=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Invite All","Invite @SampleGuest2"};
        public string Room="Test-Sea",Player="SampleLead",PeerRoom="Test-Sea",Guest="SampleGuest",Sent;
        public int Reads,Attempts;
        public bool Stale,SwapRoom,DropLeader,SwapPeerRoom,Refuse;
        public NickPortFixture(bool local=false){
            var group=new[]{new GpoWindow(0,IntPtr.Zero,"","slot0","SampleLead")};
            if(local)group=new[]{group[0],new GpoWindow(0,IntPtr.Zero,"","slot1","SampleGuest")};
            port=new LobbyPort(group,"First Sea",CancellationToken.None,()=>!Stale,
                delegate{throw new InvalidOperationException("Nickname lookup requested a code");});
        }
        NickResult Read(int slot,out string room,string[] required){
            Reads++;
            room=slot==0?Room:PeerRoom;
            if(slot==0&&SwapRoom&&Reads>1||slot==1&&SwapPeerRoom&&Reads>2)room="Test-sea";
            if(slot<0||slot>1||!required.Contains(GpoMenu.Player(slot==0?Player:Guest))||!required.Contains("First Sea")||room==null)
                return NickResult.Missing;
            return NickResult.Ready;
        }
        NickResult Probe(string[] scope,string[] required,string[] targets,Func<string> secret,bool execute){
            if(secret!=null)throw new InvalidOperationException("Unexpected code in party probe");
            if(execute)Attempts++;
            bool members=scope.SequenceEqual(new[]{"Party Members"});
            if(!members&&!scope.SequenceEqual(new[]{"Party"}))return NickResult.Unsafe;
            var labels=members?Roster:Labels;
            if(!required.All(labels.Contains))return NickResult.Missing;
            if(DropLeader&&members)Roster.Clear();
            if(targets.Length==0)return execute?NickResult.Unsafe:NickResult.Ready;
            if(members)return NickResult.Missing;
            var found=targets.Where(Buttons.Contains).ToArray();
            if(found.Length!=1)return found.Length==0?NickResult.Missing:NickResult.Ambiguous;
            if(!execute)return NickResult.Ready;
            if(Refuse)return NickResult.Failed;
            Sent=found[0];return NickResult.Done;
        }
        public NickResult Call(NickOp kind,bool send=false,string recipient="SampleGuest",int slot=0,int peer=-1){
            var step=new GpoFlow.Step(slot,kind,peer,"Test-Sea",recipient);
            return port.Route(step,send,Probe,Read).ResultCode;
        }
        public NickResult LocalInvite(bool send){
            return Call(NickOp.Invite,send,null,0,1);
        }
    }

    // Synthetic UI labels only. Any attempt to dispatch an action or request
    // a secret in these failure cases is a test failure.
    sealed class JoinNoticeFixture {
        readonly LobbyPort port;
        public readonly Dictionary<string,string> Panels=new Dictionary<string,string>();
        public string Room;
        public bool WrongPlayer;
        public JoinNoticeFixture(){
            var group=new[]{new GpoWindow(0,IntPtr.Zero,"","slot0","SampleLead"),
                new GpoWindow(0,IntPtr.Zero,"","slot1","SampleGuest")};
            port=new LobbyPort(group,"First Sea",CancellationToken.None,()=>true,
                delegate{throw new InvalidOperationException("Unexpected code request");});
        }
        NickResult Read(int slot,out string room,string[] labels){
            room=slot==0?"Test-Sea":Room;
            if(room==null)return NickResult.Missing;
            if(labels.Length==0)return NickResult.Ready;
            return !WrongPlayer&&labels.Contains("First Sea")&&labels.Contains(GpoMenu.Player(slot==0?"SampleLead":"SampleGuest"))
                ?NickResult.Ready:NickResult.Missing;
        }
        NickResult Probe(string[] scope,string[] required,string[] targets,Func<string> secret,bool execute){
            if(execute||secret!=null||scope.Length==0)throw new InvalidOperationException("Unexpected failure probe");
            var visible=scope.Where(Panels.ContainsKey).ToArray();
            if(visible.Length>1)return NickResult.Ambiguous;
            if(visible.Length==0||targets.Length!=0)return NickResult.Missing;
            return required.All(label=>String.Equals(label,Panels[visible[0]],StringComparison.OrdinalIgnoreCase))
                ?NickResult.Ready:NickResult.Missing;
        }
        public LobbyPort.Answer Call(NickOp op,bool execute=false){
            var step=op==NickOp.Invite?new GpoFlow.Step(0,op,1,"Test-Sea"):new GpoFlow.Step(1,op,-1,"Test-Sea");
            return port.Route(step,execute,Probe,Read);
        }
    }

    void GpoJoinNoticeTests(){
        var fixture=new JoinNoticeFixture();
        fixture.Panels["Private Servers"]="Invalid Server Code";
        var code=fixture.Call(NickOp.Destination,true);
        Check(code.ResultCode==NickResult.Unsafe&&code.Server==null&&code.FailureHint!=null&&
            code.FailureHint.Contains("код")&&fixture.Call(NickOp.World).FailureHint==code.FailureHint,
            "An exact private panel refusal halts without retrying a join or fetching a code");
        fixture.Panels["Sea Selection"]="First Sea is locked";
        var conflict=fixture.Call(NickOp.Destination,true);
        Check(conflict.ResultCode==NickResult.Unsafe&&conflict.FailureHint==null,
            "Conflicting error panels stop without assigning a cause");
        fixture.Panels.Remove("Private Servers");
        var world=fixture.Call(NickOp.PickServer,true);
        Check(world.ResultCode==NickResult.Unsafe&&world.Server==null&&world.FailureHint!=null&&
            world.FailureHint.Contains("мир")&&fixture.Call(NickOp.Destination).FailureHint==world.FailureHint,
            "An explicit refusal for the selected world prevents any server choice");
        fixture.Panels["Select Destination"]="World unavailable";
        var ambiguous=fixture.Call(NickOp.Destination,true);
        Check(ambiguous.ResultCode==NickResult.Unsafe&&ambiguous.FailureHint==null,
            "Two world selection panels do not establish which message is current");
        fixture.Panels.Clear();
        fixture.Panels["Private Servers"]="Invalid Server Code for SampleGuest";
        fixture.Panels["Party"]="Invalid Server Code";
        fixture.Panels["Sea Selection"]="Second Sea is locked";
        var missing=fixture.Call(NickOp.Destination);
        Check(missing.ResultCode==NickResult.Missing&&missing.FailureHint==null,
            "A substring, wrong panel or unrelated world cannot identify a refusal");
        fixture.Panels.Clear();
        fixture.Room="Test-sea";
        var mismatch=fixture.Call(NickOp.PickServer,true);
        Check(mismatch.ResultCode==NickResult.Unsafe&&mismatch.Server==null&&mismatch.FailureHint!=null&&
            mismatch.FailureHint.Contains("сервер")&&!mismatch.FailureHint.Contains(fixture.Room)&&
            fixture.Call(NickOp.World).FailureHint==mismatch.FailureHint&&
            fixture.Call(NickOp.Invite,true).FailureHint==mismatch.FailureHint,
            "Case-sensitive confirmed room mismatch blocks selection, verification and peer invitations without revealing an ID");
        fixture.WrongPlayer=true;
        var unknown=fixture.Call(NickOp.PickServer,true);
        Check(unknown.ResultCode==NickResult.Unsafe&&unknown.FailureHint==null,
            "Unverified account identity cannot explain a server mismatch");
        fixture.WrongPlayer=false;fixture.Room=null;
        var waiting=fixture.Call(NickOp.World);
        Check(waiting.ResultCode==NickResult.Missing&&waiting.FailureHint==null&&waiting.Server==null,
            "Missing room details do not imply a failed code, wrong world or different room");
        fixture.Room="Test-Sea";
        var same=fixture.Call(NickOp.World);
        Check(same.ResultCode==NickResult.Ready&&same.Server==fixture.Room&&same.FailureHint==null,
            "Confirmed server success preserves the ID for the flow without a failure hint");
    }

    void GpoNickPortTests(){
        GpoJoinNoticeTests();
        var f=new NickPortFixture();
        f.Roster.Add("@SampleGuest2");
        f.Labels.Add("@SampleGuest");
        Check(f.Call(NickOp.NickMembership)==NickResult.Missing&&f.Call(NickOp.NickInvite)==NickResult.Missing&&
            f.Sent==null,"A similar name, a label outside Party Members and Invite All cannot identify a recipient");
        f.Roster.Add("@SampleGuest");f.Buttons.Add("Invite @SampleGuest");
        Check(f.Call(NickOp.NickMembership)==NickResult.Ready&&f.Call(NickOp.NickInvite,true)==NickResult.Unsafe&&
            f.Attempts==0,"A current member is never invited, even with a stale matching button");
        f.Roster.Remove("@SampleGuest");
        Check(f.Call(NickOp.NickInvite)==NickResult.Ready&&f.Attempts==0&&
            f.Call(NickOp.NickInvite,true)==NickResult.Done&&f.Sent=="Invite @SampleGuest"&&f.Attempts==1,
            "One local leader can preview and address exactly one external nickname");
        var other=new NickPortFixture();
        other.Buttons.Add("Invite @SampleGuest to Party");
        Check(other.Call(NickOp.NickInvite,true)==NickResult.Done&&other.Sent=="Invite @SampleGuest to Party",
            "The exact alternate invitation label is accepted");
        other.Buttons.Add("Invite @SampleGuest");
        Check(other.Call(NickOp.NickInvite)==NickResult.Ambiguous&&other.Attempts==1,
            "Two matching invitation actions cannot authorize a preview");

        foreach(string value in new[]{null,"","@SampleGuest","Sample Guest","SampleGuest:example","samplelead"}){
            var bad=new NickPortFixture();
            Check(bad.Call(NickOp.NickMembership,false,value)==NickResult.Unsafe&&
                bad.Call(NickOp.NickInvite,true,value)==NickResult.Unsafe&&bad.Reads==0&&bad.Attempts==0,
                "Leader and malformed recipients are rejected before observation");
        }
        var blocked=new NickPortFixture();
        Check(blocked.Call(NickOp.NickMembership,true)==NickResult.Unsafe&&blocked.Call(NickOp.NickInvite,true,"SampleGuest",1)==NickResult.Unsafe&&
            blocked.Call(NickOp.NickInvite,true,"SampleGuest",0,0)==NickResult.Unsafe&&blocked.Call(NickOp.World)==NickResult.Unsafe&&
            blocked.Reads==0&&blocked.Attempts==0,"Only name-based operations on the leader can carry a recipient");
        foreach(var invalid in new[]{new NickPortFixture{Room=null},new NickPortFixture{Player="SampleOther"},
            new NickPortFixture{DropLeader=true},new NickPortFixture{SwapRoom=true},new NickPortFixture{Stale=true}}){
            Check(invalid.Call(NickOp.NickMembership)==NickResult.Unsafe&&invalid.Attempts==0,
                "Unknown leader, room, account or stale observation never means an absent member");
        }
        foreach(string change in new[]{"role","room","account","member","pending","invited","statusButton","stale"}){
            var changed=new NickPortFixture();
            changed.Buttons.Add("Invite @SampleGuest");
            if(changed.Call(NickOp.NickInvite)!=NickResult.Ready)throw new InvalidOperationException("Unexpected invitation preview");
            switch(change){
                case "role":changed.Roster.Clear();changed.Roster.Add("Leader: @SampleOther");break;
                case "room":changed.Room="Test-sea";break;
                case "account":changed.Player="SampleOther";break;
                case "member":changed.Roster.Add("@SampleGuest");break;
                case "pending":changed.Labels.Add("Pending @SampleGuest");break;
                case "invited":changed.Roster.Add("Invited @SampleGuest");break;
                case "statusButton":changed.Buttons.Add("Invited @SampleGuest");break;
                case "stale":changed.Stale=true;break;
            }
            Check(changed.Call(NickOp.NickInvite,true)==NickResult.Unsafe&&changed.Attempts==0&&changed.Sent==null,
                "A fresh check rejects changed evidence before sending: "+change);
        }
        var moved=new NickPortFixture{SwapRoom=true};
        moved.Buttons.Add("Invite @SampleGuest");
        Check(moved.Call(NickOp.NickInvite,true)==NickResult.Unsafe&&moved.Attempts==0,
            "A server change during invitation discovery cancels the write");

        var local=new NickPortFixture(true);
        local.Buttons.Add("Invite @SampleGuest");
        local.Labels.Add("Pending @SampleGuest2");
        Check(local.LocalInvite(false)==NickResult.Ready&&local.Attempts==0&&
            local.LocalInvite(true)==NickResult.Done&&local.Attempts==1&&local.Sent=="Invite @SampleGuest",
            "The default party flow accepts only the intended local recipient");
        foreach(string change in new[]{"member","pending","invited","statusButton","role","room","peerRoom","lostPeer","otherGuest","stale"}){
            var pair=new NickPortFixture(true);
            pair.Buttons.Add("Invite @SampleGuest");
            if(pair.LocalInvite(false)!=NickResult.Ready)throw new InvalidOperationException("Unexpected local preview");
            pair.Reads=0;
            switch(change){
                case "member":pair.Roster.Add("@SampleGuest");break;
                case "pending":pair.Labels.Add("Pending @SampleGuest");break;
                case "invited":pair.Roster.Add("Invited @SampleGuest");break;
                case "statusButton":pair.Buttons.Add("Pending @SampleGuest");break;
                case "role":pair.DropLeader=true;break;
                case "room":pair.SwapRoom=true;break;
                case "peerRoom":pair.SwapPeerRoom=true;break;
                case "lostPeer":pair.PeerRoom=null;break;
                case "otherGuest":pair.Guest="SampleOther";break;
                case "stale":pair.Stale=true;break;
            }
            Check(pair.LocalInvite(true)==NickResult.Unsafe&&pair.Attempts==0&&pair.Sent==null,
                "A local invite rejects a stale button after a change: "+change);
        }
        var lost=new NickPortFixture(true){PeerRoom=null};
        Check(lost.Call(NickOp.Membership,false,null,0,1)==NickResult.Unsafe&&
            lost.Call(NickOp.Membership,false,null,1,0)==NickResult.Unsafe,
            "A lost local server panel cannot confirm an absent member in either direction");
        var refused=new NickPortFixture(true){Refuse=true};
        refused.Buttons.Add("Invite @SampleGuest");
        Check(refused.LocalInvite(true)==NickResult.Failed&&refused.Attempts==1&&refused.Sent==null,
            "A refused local invitation is reported without a second dispatch");
    }
}
