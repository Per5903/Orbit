using System;
using System.Threading;
using System.Threading.Tasks;
using Op=GpoFlow.Op;
using Result=GpoAccessible.Result;

// Created only after the leader and the server are confirmed.
// A failed or interrupted delivery is terminal, even if Check is called again.
internal sealed class GpoReinvite {
    internal enum State { Present, Restored, Stopped }
    readonly int member;
    readonly string room;
    readonly Func<GpoFlow.Step,bool,Task<Result>> visit;
    readonly CancellationToken cancel;
    int locked;
    internal GpoReinvite(int slot,string server,Func<GpoFlow.Step,bool,Task<Result>> action,CancellationToken stop){
        if(slot<1||slot>=Orbit.GroupLimit||String.IsNullOrWhiteSpace(server)||action==null)throw new ArgumentException();
        member=slot;room=server;visit=action;cancel=stop;
    }
    async Task<Result> ReadOrSend(GpoFlow.Step step,bool send=false){
        cancel.ThrowIfCancellationRequested();
        var result=await visit(step,send);
        cancel.ThrowIfCancellationRequested();
        return result;
    }
    internal async Task<State> Check(){
        if(Interlocked.CompareExchange(ref locked,1,0)!=0)return State.Stopped;
        var leader=new GpoFlow.Step(0,Op.Membership,member,room);
        var guest=new GpoFlow.Step(member,Op.Membership,0,room);
        var left=await ReadOrSend(leader);
        var right=await ReadOrSend(guest);
        if(left==Result.Ready&&right==Result.Ready){
            Interlocked.Exchange(ref locked,0);
            return State.Present;
        }
        // A vanished name is not proof of departure. Check an affirmative
        // out-of-party state, absence of an invitation, and the exact recipient.
        var outside=new GpoFlow.Step(member,Op.OutsideParty,0,room);
        var invite=new GpoFlow.Step(0,Op.Invite,member,room);
        var accept=new GpoFlow.Step(member,Op.Accept,0,room);
        if(left!=Result.Missing||right!=Result.Missing||
           await ReadOrSend(outside)!=Result.Ready||await ReadOrSend(invite)!=Result.Ready||
           await ReadOrSend(outside)!=Result.Ready||await ReadOrSend(invite,true)!=Result.Done||
           await ReadOrSend(accept)!=Result.Ready||await ReadOrSend(accept,true)!=Result.Done||
           await ReadOrSend(leader)!=Result.Ready||await ReadOrSend(guest)!=Result.Ready)return State.Stopped;
        Interlocked.Exchange(ref locked,0);
        return State.Restored;
    }
}

partial class Orbit {
    async Task<string> CheckLocalNick(InviteEntry entry,GpoWindow[] group,string room,int turn,
        Func<GpoFlow.Step,bool,Task<Result>> visit,CancellationToken cancel){
        int slot=entry.LocalSlot;
        var member=group[slot];
        var leader=group[0];
        if(entry.Pending){
            var left=await visit(new GpoFlow.Step(0,Op.Membership,slot,room),false);
            var right=await visit(new GpoFlow.Step(slot,Op.Membership,0,room),false);
            if(!entry.Current(turn))return "Пауза";
            if(left!=Result.Ready||right!=Result.Ready)return "Ожидаем вступления";
        }else{
            var watch=new GpoReinvite(slot,room,async (step,send)=>{
                if(!entry.Current(turn))return Result.Unsafe;
                if(send&&step.Kind==Op.Invite){
                    if(gpoGroup.InTeam(member.Owner)&&!gpoGroup.MarkTeam(member.Owner,member.Native,leader.Owner))
                        return Result.Unsafe;
                    entry.Pending=true;
                }
                bool wait=entry.Pending&&!send&&(step.Kind==Op.Accept||step.Kind==Op.Membership);
                for(int i=0;;i++){
                    if(!entry.Current(turn))return Result.Unsafe;
                    var result=await visit(step,send);
                    if(!wait||result!=Result.Missing||i>=10)return result;
                    await Task.Delay(900,cancel);
                }
            },cancel);
            var state=await watch.Check();
            if(!entry.Current(turn))return "Пауза";
            if(state==GpoReinvite.State.Stopped){
                // If delivery was uncertain, keep observing membership but never resend.
                if(entry.Pending)return "Проверьте приём в игре";
                entry.Blocked=true;return "Сверьте пати вручную";
            }
        }
        if(!gpoGroup.InTeam(member.Owner)&&!gpoGroup.MarkTeam(member.Owner,member.Native,leader.Owner))
            throw new OperationCanceledException();
        entry.Pending=false;
        return "В пати";
    }
}
