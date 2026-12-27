using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReinstateOp=GpoFlow.Op;
using ReinstateResult=GpoAccessible.Result;
using ReinstateState=GpoReinvite.State;

partial class Orbit {
    // No OS handles. Route receives only in-memory server observations and controls.
    sealed class ReinviteFixture {
        const string Room="Test-Sea",Sea="First Sea";
        readonly GpoWindow[] slots=new[]{
            new GpoWindow(0,IntPtr.Zero,"","first","SampleLeader"),
            new GpoWindow(0,IntPtr.Zero,"","other","SampleOther"),
            new GpoWindow(0,IntPtr.Zero,"","main","SampleMain")
        };
        readonly LobbyPort port;
        public readonly GpoReinvite Watch;
        public int Visits,Invites,Accepts,OutsideChecks;
        public bool Together,NoOffer,LostReceipt,LostConfirmation;
        public bool ChangeRoom,ChangeAccount;
        public TaskCompletionSource<ReinstateResult> LastCheck;
        public ReinviteFixture(CancellationToken stop=default(CancellationToken)){
            port=new LobbyPort(slots,Sea,stop,()=>true,delegate{throw new InvalidOperationException("Unexpected code request");});
            Watch=new GpoReinvite(2,Room,Visit,stop);
        }
        Task<ReinstateResult> Visit(GpoFlow.Step step,bool execute){
            Visits++;
            if(step.Server!=Room||!((step.Slot==0&&step.Peer==2)||(step.Slot==2&&step.Peer==0)))
                throw new InvalidOperationException("Wrong server or pair");
            if(step.Kind==ReinstateOp.OutsideParty&&++OutsideChecks==2&&LastCheck!=null)return LastCheck.Task;
            var answer=port.Route(step,execute,
                (scope,labels,buttons,secret,send)=>{
                    if(secret!=null)throw new InvalidOperationException("Unexpected secret");
                    if(send){
                        if(step.Kind==ReinstateOp.Invite&&step.Slot==0&&buttons.Contains("Invite @SampleMain")){
                            Invites++;
                            return LostReceipt?ReinstateResult.Unsafe:ReinstateResult.Done;
                        }
                        if(step.Kind==ReinstateOp.Accept&&step.Slot==2&&labels.Contains("From: @SampleLeader")&&
                            buttons.Contains("Accept")&&Invites==Accepts+1){
                            Accepts++;Together=true;
                            return ReinstateResult.Done;
                        }
                        throw new InvalidOperationException("Unexpected invitation action");
                    }
                    if(scope.Contains("Party Members")){
                        if(step.Kind==ReinstateOp.Membership){
                            if(LostConfirmation&&Together&&step.Slot==2)return ReinstateResult.Missing;
                            return Together?ReinstateResult.Ready:ReinstateResult.Missing;
                        }
                        return labels.Contains("Leader: @SampleLeader")?ReinstateResult.Ready:ReinstateResult.Missing;
                    }
                    if(scope.Contains("Party Invitation"))
                        return !NoOffer&&Invites==Accepts+1?ReinstateResult.Ready:ReinstateResult.Missing;
                    if(scope.Contains("Party")&&!Together&&
                        (labels.Contains("Not in a party")&&buttons.Contains("Create Party")||buttons.Contains("Invite @SampleMain")))
                        return ReinstateResult.Ready;
                    if(scope.Contains("Party"))return ReinstateResult.Missing;
                    return ReinstateResult.Unsafe;
                },
                delegate(int index,out string room,string[] required){
                    // The peer changes only after both absence probes and the invitation preview.
                    bool changed=execute&&step.Kind==ReinstateOp.Invite&&index==2;
                    room=changed&&ChangeRoom?"Test-sea":Room;
                    string actual=changed&&ChangeAccount?"SampleOther":slots[index].Nick;
                    return required.Contains(GpoMenu.Player(actual))&&required.Contains(Sea)?
                        ReinstateResult.Ready:ReinstateResult.Unsafe;
                });
            return Task.FromResult(answer.ResultCode);
        }
    }

    async Task GpoReinviteTests(){
        var cycles=new ReinviteFixture{Together=true};
        Check(await cycles.Watch.Check()==ReinstateState.Present&&cycles.Invites==0,
            "An intact party needs no invitation");
        for(int i=1;i<=2;i++){
            cycles.Together=false;
            Check(await cycles.Watch.Check()==ReinstateState.Restored&&cycles.Invites==i&&cycles.Accepts==i&&
                cycles.OutsideChecks==i*2,"One addressed invitation and acceptance for confirmed exit "+i);
            Check(await cycles.Watch.Check()==ReinstateState.Present&&cycles.Invites==i&&cycles.Accepts==i,
                "A confirmed return does not replay the invitation for exit "+i);
        }
        foreach(var failed in new[]{new ReinviteFixture{LostReceipt=true},new ReinviteFixture{NoOffer=true},
                                     new ReinviteFixture{LostConfirmation=true}}){
            Check(await failed.Watch.Check()==ReinstateState.Stopped&&failed.Invites==1&&
                failed.Accepts==(failed.LostConfirmation?1:0),"Unverified delivery or membership stops after one invitation");
            int visits=failed.Visits;
            failed.NoOffer=failed.LostReceipt=failed.LostConfirmation=false;
            failed.Together=false;
            Check(await failed.Watch.Check()==ReinstateState.Stopped&&failed.Visits==visits&&failed.Invites==1,
                "A second check after uncertain delivery cannot revisit the target");
        }
        foreach(var changed in new[]{new ReinviteFixture{ChangeRoom=true},new ReinviteFixture{ChangeAccount=true}}){
            Check(await changed.Watch.Check()==ReinstateState.Stopped&&changed.OutsideChecks==2&&
                changed.Invites==0&&changed.Accepts==0,changed.ChangeRoom?
                "A case-sensitive server change prevents dispatch":"A substituted main account prevents dispatch");
        }
        using(var stop=new CancellationTokenSource()){
            var pending=new ReinviteFixture(stop.Token){LastCheck=new TaskCompletionSource<ReinstateResult>()};
            var first=pending.Watch.Check();
            int visits=pending.Visits;
            Check(!first.IsCompleted&&pending.OutsideChecks==2&&await pending.Watch.Check()==ReinstateState.Stopped&&
                pending.Visits==visits,"Only one membership check may be in flight");
            stop.Cancel();
            pending.LastCheck.SetResult(ReinstateResult.Ready);
            bool cancelled=false;
            try{await first;}catch(OperationCanceledException){cancelled=true;}
            Check(cancelled&&await pending.Watch.Check()==ReinstateState.Stopped&&pending.Visits==visits&&
                pending.Invites==0&&pending.Accepts==0,"Cancellation wins over a late positive absence check");
        }
    }
}
