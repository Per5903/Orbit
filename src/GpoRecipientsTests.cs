using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RecipientOp=GpoFlow.Op;
using RecipientResult=GpoAccessible.Result;

partial class Orbit {
    // Each recipient gets its own synthetic observations. No windows, polling or timers.
    sealed class RecipientProbe {
        readonly InviteEntry entry;
        public int Reads,Previews,Writes;
        public RecipientResult Membership=RecipientResult.Missing;
        public RecipientResult Preview=RecipientResult.Ready;
        public RecipientResult Delivery=RecipientResult.Done;
        public TaskCompletionSource<RecipientResult> DeferredPreview,DeferredDelivery;
        public RecipientProbe(InviteEntry recipient){entry=recipient;}
        public Task<string> CheckOnce(){
            return entry.Probe("Fixture-Room",Visit,CancellationToken.None);
        }
        Task<RecipientResult> Visit(GpoFlow.Step step,bool send){
            if(step.Recipient!=entry.Name||step.Slot!=0||step.Peer!=-1||step.Server!="Fixture-Room")
                throw new InvalidOperationException("Wrong invitation recipient, leader or room");
            if(step.Kind==RecipientOp.NickMembership&&!send){
                Reads++;
                return Task.FromResult(Membership);
            }
            if(step.Kind!=RecipientOp.NickInvite)throw new InvalidOperationException("Unexpected group action");
            if(!send){
                Previews++;
                return DeferredPreview==null?Task.FromResult(Preview):DeferredPreview.Task;
            }
            if(!entry.Pending||!entry.Enabled||entry.Blocked)
                throw new InvalidOperationException("Delivery attempted before reservation");
            Writes++;
            return DeferredDelivery==null?Task.FromResult(Delivery):DeferredDelivery.Task;
        }
    }

    async Task GpoRecipientsTests(){
        var accounts=new[]{"FixtureLead","FixtureLocal"};
        var list=new List<InviteEntry>();
        Check(AddRecipient(list,"  @Sample_One  ",accounts)&&AddRecipient(list,"SampleTwo",accounts)&&
            AddRecipient(list,"@SampleThree",accounts)&&list.All(e=>e.Enabled&&e.LocalSlot==-1)&&
            list.Select(e=>e.Name).SequenceEqual(new[]{"Sample_One","SampleTwo","SampleThree"}),
            "Recipient input accepts a single optional @ and preserves exact names and order");
        Check(!AddRecipient(list,"@fixtureLEAD",accounts)&&!AddRecipient(list,"FixtureLead",accounts)&&
            !AddRecipient(list,"@SAMPLE_One",accounts)&&!AddRecipient(list,"sampletwo",accounts)&&
            !AddRecipient(list,"ValidName",new string[0])&&list.Count==3,
            "Reject the leader, missing leader context and case-insensitive duplicates");
        var invalid=new[]{null,""," ","@","@@Sample","@ Sample","ab","_Sample","Sample_","Two__Parts",
            "Sample Name","one\ntwo","Demo:placeholder","https://example.invalid",new string('a',21)};
        Check(invalid.All(value=>!AddRecipient(list,value,accounts))&&list.Count==3,
            "Malformed names, links and credential-shaped input cannot change recipients");
        var local=new List<InviteEntry>();
        Check(AddRecipient(local,"@fixtureLOCAL",accounts)&&local[0].LocalSlot==1&&local[0].Name==accounts[1]&&
            !AddRecipient(local,"FixtureLocal",accounts),"A local name maps once to its canonical slot");

        var a=list[0];var b=list[1];var c=list[2];
        var first=new RecipientProbe(a);
        var second=new RecipientProbe(b){Membership=RecipientResult.Ready};
        var third=new RecipientProbe(c){Preview=RecipientResult.Missing};
        int original=a.Revision;
        a.Enable(true);
        Check(a.Current(original),"Enabling an already enabled recipient does not invalidate its turn");
        a.Enable(false);
        await first.CheckOnce();await second.CheckOnce();await third.CheckOnce();
        Check(!a.Current(original)&&!a.MayCheck&&first.Reads==0&&b.MayCheck&&second.Reads==1&&second.Previews==0&&
            c.MayCheck&&third.Previews==1&&!c.Pending&&first.Writes+second.Writes+third.Writes==0,
            "Disabled, present and absent-without-button recipients behave independently");
        third.Preview=RecipientResult.Ready;
        await third.CheckOnce();
        Check(c.Pending&&third.Writes==1&&third.Reads==3&&!a.Enabled&&!b.Pending,
            "A later available button still requires a second membership check before one delivery");
        c.Enable(false);await third.CheckOnce();c.Enable(true);await third.CheckOnce();await third.CheckOnce();
        Check(c.Pending&&third.Reads==5&&third.Previews==2&&third.Writes==1,
            "A pending invitation survives toggling and repeated membership polls");
        a.Enable(true);b.Enable(false);
        await first.CheckOnce();await second.CheckOnce();
        Check(!a.Current(original)&&a.Pending&&first.Writes==1&&second.Reads==1&&third.Writes==1,
            "Changing two switches does not disturb another pending recipient");
        third.Membership=RecipientResult.Ready;
        await third.CheckOnce();
        Check(!c.Pending&&a.Pending&&third.Writes==1,"Only confirmed membership releases that recipient's pending mark");
        third.Membership=RecipientResult.Missing;
        await third.CheckOnce();await third.CheckOnce();
        Check(c.Pending&&third.Writes==2&&first.Writes==1&&second.Writes==0,
            "A new confirmed absence after return permits one fresh invitation");

        foreach(bool reenable in new[]{false,true}){
            var entry=new InviteEntry("SamplePaused",true,accounts);
            var deferred=new RecipientProbe(entry){DeferredPreview=new TaskCompletionSource<RecipientResult>()};
            var observation=deferred.CheckOnce();
            int turn=entry.Revision;
            Check(!observation.IsCompleted&&deferred.Previews==1,"Preview can finish after the recipient switch changes");
            await deferred.CheckOnce();
            Check(deferred.Previews==1,"Overlapping checks cannot schedule another delivery");
            entry.Enable(false);
            if(reenable)entry.Enable(true);
            deferred.DeferredPreview.SetResult(RecipientResult.Ready);
            await observation;
            Check(!entry.Current(turn)&&!entry.Pending&&!entry.Blocked&&deferred.Reads==1&&deferred.Writes==0,
                "A disabled or re-enabled recipient cannot receive a stale preview's invitation");
        }
        var joined=new InviteEntry("SampleJoined",true,accounts);
        var late=new RecipientProbe(joined){DeferredPreview=new TaskCompletionSource<RecipientResult>()};
        var discovery=late.CheckOnce();
        late.Membership=RecipientResult.Ready;
        late.DeferredPreview.SetResult(RecipientResult.Ready);
        await discovery;
        Check(late.Reads==2&&late.Writes==0&&!joined.Pending,"Joining during discovery prevents dispatch");

        var uncertain=new InviteEntry("SampleUnknown",true,accounts);
        var delayed=new RecipientProbe(uncertain){DeferredDelivery=new TaskCompletionSource<RecipientResult>()};
        var delivery=delayed.CheckOnce();
        Check(!delivery.IsCompleted&&uncertain.Pending&&delayed.Writes==1,"Delivery is reserved before its result arrives");
        delayed.DeferredDelivery.SetResult(RecipientResult.Unsafe);
        await delivery;
        uncertain.Enable(false);uncertain.Enable(true);
        await delayed.CheckOnce();await delayed.CheckOnce();
        Check(uncertain.Blocked&&!uncertain.MayCheck&&delayed.Reads==2&&delayed.Writes==1,
            "An indeterminate send cannot be retried by a toggle or another check");
        var unknown=new InviteEntry("SampleUnavailable",true,accounts);
        var missingPanel=new RecipientProbe(unknown){Membership=RecipientResult.Unsafe};
        await missingPanel.CheckOnce();
        Check(unknown.Blocked&&missingPanel.Previews==0&&missingPanel.Writes==0,
            "A missing leader or unavailable roster is not proof of absence");
    }
}
