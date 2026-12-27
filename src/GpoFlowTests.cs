using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FlowOp = GpoFlow.Op;

partial class Orbit {
    // The only "interface" seen by GpoFlow here is this list of synthetic replies.
    sealed class GpoFlowProbe {
        internal readonly List<GpoFlow.Step> Steps=new List<GpoFlow.Step>();
        internal readonly List<int> Arrivals=new List<int>(), Members=new List<int>();
        internal readonly List<int> MemberAt=new List<int>();
        internal Func<GpoFlow.Step,Task<GpoFlow.Reply>> Override;
        internal readonly GpoFlow Flow;
        internal GpoFlowProbe(int count=5,bool party=true,CancellationToken cancel=default(CancellationToken),bool named=false){
            Flow=new GpoFlow(count,party,step=>{
                Steps.Add(step);
                if(Override!=null){
                    var task=Override(step);
                    if(task!=null)return task;
                }
                return Task.FromResult(new GpoFlow.Reply(true,step.Kind==FlowOp.World?"Room-A":null));
            },(slot,team)=>{
                if(team){Members.Add(slot);MemberAt.Add(Steps.Count);}
                else Arrivals.Add(slot);
            },cancel,named);
        }
        internal int Writes {get{return Steps.Count(x=>x.Writes);}}
        internal int Count(FlowOp op){return Steps.Count(x=>x.Kind==op);}
        internal bool PairAt(int index,int slot,FlowOp op,int peer=-1){
            var s=Steps[index];return s.Slot==slot&&s.Kind==op&&s.Peer==peer;
        }
    }

    async Task GpoFlowTests(){
        Check(FailsInput(()=>new GpoFlowProbe(1))&&FailsInput(()=>new GpoFlowProbe(Orbit.GroupLimit+1))&&
            FailsInput(()=>new GpoFlow(2,true,null,(slot,team)=>{},CancellationToken.None))&&
            FailsInput(()=>new GpoFlow(2,true,s=>null,null,CancellationToken.None)),
            "GPO rejects invalid party sizes and missing callbacks");
        var six=new GpoFlowProbe(Orbit.GroupLimit);
        var allSlots=Enumerable.Range(0,6).ToArray();
        Check(await six.Flow.Run()&&six.Flow.Current.Kind==FlowOp.Finished&&
            six.Arrivals.SequenceEqual(allSlots)&&six.Members.SequenceEqual(allSlots)&&
            six.Steps.Where(s=>s.Kind==FlowOp.Invite).Select(s=>s.Peer).SequenceEqual(allSlots.Skip(1))&&
            six.Steps.Where(s=>s.Kind==FlowOp.Accept).Select(s=>s.Slot).SequenceEqual(allSlots.Skip(1)),
            "Six players arrive in order with one invitation per follower");
        Check(LobbyPort.ValidPeer(FlowOp.Invite,0,5,6)&&LobbyPort.ValidPeer(FlowOp.Accept,5,0,6)&&
            LobbyPort.ValidPeer(FlowOp.Membership,5,0,6)&&LobbyPort.ValidPeer(FlowOp.NickMembership,0,-1,6)&&
            LobbyPort.ValidPeer(FlowOp.NickInvite,0,-1,1)&&!LobbyPort.ValidPeer(FlowOp.Invite,0,6,6)&&
            !LobbyPort.ValidPeer(FlowOp.Accept,6,0,6)&&!LobbyPort.ValidPeer(FlowOp.Invite,0,1,7)&&
            !LobbyPort.ValidPeer(FlowOp.NickInvite,0,-1,7),
            "GPO permits a sixth slot but rejects out-of-range peers and oversized groups");
        var explicitList=new GpoFlowProbe(6,true,CancellationToken.None,true);
        Check(await explicitList.Flow.Run()&&explicitList.Arrivals.SequenceEqual(allSlots)&&explicitList.Members.SequenceEqual(new[]{0})&&
            explicitList.Count(FlowOp.Invite)==0&&explicitList.Count(FlowOp.Accept)==0,
            "Named invitations and disabled switches never fall through to a full roster invitation");
        var full=new GpoFlowProbe();
        var slots=Enumerable.Range(0,5).ToArray();
        Check(await full.Flow.Run()&&full.Flow.Current.Kind==FlowOp.Finished&&
            full.Arrivals.SequenceEqual(slots)&&full.Members.SequenceEqual(slots)&&
            full.Steps.Count==102&&full.Writes==34&&full.Count(FlowOp.Invite)==4&&full.Count(FlowOp.Accept)==4,
            "GPO five players finish once in leader order with exactly 34 changes");
        Check(slots.All(i=>full.PairAt(i,i,FlowOp.Menu)&&full.PairAt(5+3*i,i,FlowOp.Open)&&
            full.PairAt(6+3*i,i,FlowOp.CheckField)&&full.PairAt(7+3*i,i,FlowOp.CheckJoin))&&
            full.PairAt(20,0,FlowOp.Fill)&&full.PairAt(23,0,FlowOp.World)&&
            full.Steps.Take(24).All(s=>s.Server==null)&&full.Steps.Skip(24).All(s=>s.Server=="Room-A")&&
            full.Steps.Where(s=>s.Kind==FlowOp.PickServer).Select(s=>s.Slot).SequenceEqual(slots.Skip(1)),
            "GPO checks every menu and field before input and only followers select the observed room");
        Check(full.MemberAt[0]==56&&full.PairAt(55,0,FlowOp.LeaderParty)&&slots.Skip(1).All(i=>{
            int end=full.MemberAt[i];
            return end==full.MemberAt[i-1]+9&&full.PairAt(end-9,0,FlowOp.World)&&
                full.PairAt(end-8,i,FlowOp.World)&&full.PairAt(end-7,0,FlowOp.LeaderParty)&&
                full.PairAt(end-6,0,FlowOp.Invite,i)&&full.PairAt(end-5,i,FlowOp.Accept,0)&&
                full.PairAt(end-4,0,FlowOp.Membership,i)&&full.PairAt(end-3,i,FlowOp.Membership,0)&&
                full.PairAt(end-2,0,FlowOp.World)&&full.PairAt(end-1,i,FlowOp.World);
        }),"GPO confirms each follower only after matching peer checks and both world rechecks");
        var duo=new GpoFlowProbe(2,false);
        Check(await duo.Flow.Run()&&duo.Steps.Count==22&&duo.Writes==9&&duo.Arrivals.SequenceEqual(new[]{0,1})&&
            duo.Members.Count==0&&duo.Count(FlowOp.OpenParty)==0&&duo.Count(FlowOp.Invite)==0&&
            duo.PairAt(20,0,FlowOp.World)&&duo.PairAt(21,1,FlowOp.World),
            "GPO two players without a party finish after both world rechecks");

        var refused=Task.FromResult(new GpoFlow.Reply(false));
        var mismatch=Task.FromResult(new GpoFlow.Reply(true,"room-a"));
        foreach(var op in new[]{FlowOp.Menu,FlowOp.CheckField,FlowOp.CheckJoin}){
            var blocked=new GpoFlowProbe();
            blocked.Override=s=>s.Kind==op&&s.Slot==4?refused:null;
            Check(!await blocked.Flow.Run()&&blocked.Flow.Current.Kind==op&&blocked.Writes==(op==FlowOp.Menu?0:5)&&
                blocked.Count(FlowOp.Fill)==0&&blocked.Arrivals.Count==0,
                "GPO final slot failing "+op+" blocks input across the entire group");
        }
        var missing=new GpoFlowProbe();
        missing.Override=s=>s.Kind==FlowOp.World?Task.FromResult(new GpoFlow.Reply(true,"  ")):null;
        Check(!await missing.Flow.Run()&&missing.Arrivals.Count==0&&missing.Count(FlowOp.Fill)==1,
            "GPO cannot select a room from an empty leader observation");
        var wrong=new GpoFlowProbe();
        wrong.Override=s=>s.Kind==FlowOp.World&&s.Slot==1?mismatch:null;
        Check(!await wrong.Flow.Run()&&!String.IsNullOrEmpty(wrong.Flow.Error)&&wrong.Arrivals.SequenceEqual(new[]{0})&&
            wrong.Count(FlowOp.Fill)==2&&wrong.Count(FlowOp.OpenParty)==0,
            "GPO room identity is case sensitive and a mismatch stops later slots");
        var late=new GpoFlowProbe();
        late.Override=s=>s.Kind==FlowOp.Accept?refused:null;
        Check(!await late.Flow.Run()&&late.Count(FlowOp.Invite)==1&&late.Count(FlowOp.Accept)==1&&
            late.Count(FlowOp.Membership)==0&&late.Members.SequenceEqual(new[]{0}),
            "GPO missing or late invite never triggers a retry or a follower mark");
        int previous=late.Steps.Count;
        bool rejected=false;
        try{await late.Flow.Run();}catch(InvalidOperationException){rejected=true;}
        Check(rejected&&late.Steps.Count==previous,"GPO cannot replay a partially delivered run");
        var oneWay=new GpoFlowProbe();
        oneWay.Override=s=>s.Kind==FlowOp.Membership&&s.Slot==2?Task.FromResult<GpoFlow.Reply>(null):null;
        Check(!await oneWay.Flow.Run()&&oneWay.Members.SequenceEqual(new[]{0,1})&&oneWay.Count(FlowOp.Invite)==2,
            "GPO one-sided membership evidence cannot confirm a second follower");
        var drift=new GpoFlowProbe();
        drift.Override=s=>s.Kind==FlowOp.World&&s.Slot==1&&drift.Count(FlowOp.Accept)>0?mismatch:null;
        Check(!await drift.Flow.Run()&&drift.Count(FlowOp.Membership)==2&&drift.Members.SequenceEqual(new[]{0}),
            "GPO changing rooms after acceptance invalidates even reciprocal evidence");
        using(var stop=new CancellationTokenSource()){
            var pending=new TaskCompletionSource<GpoFlow.Reply>();
            var interrupted=new GpoFlowProbe(2,true,stop.Token);
            interrupted.Override=s=>s.Kind==FlowOp.Membership&&s.Slot==1?pending.Task:null;
            var run=interrupted.Flow.Run();
            bool waiting=!run.IsCompleted&&interrupted.Count(FlowOp.Membership)==2;
            int before=interrupted.Steps.Count;
            stop.Cancel();
            pending.SetResult(new GpoFlow.Reply(true));
            bool cancelled=false;
            try{await run;}catch(OperationCanceledException){cancelled=true;}
            Check(waiting&&cancelled&&interrupted.Steps.Count==before&&interrupted.Members.SequenceEqual(new[]{0}),
                "GPO cancellation during a pending check suppresses late replies and further steps");
        }
    }
}
