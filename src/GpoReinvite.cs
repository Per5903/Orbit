using System;
using System.Threading;
using System.Threading.Tasks;
using Op=GpoFlow.Op;
using Result=GpoAccessible.Result;
using Step=GpoFlow.Step;

// Created only after the initial party has been confirmed in every window.
// A failed or interrupted delivery is terminal, even if Check is called again.
internal sealed class GpoReinvite {
    internal enum State { Present, Restored, Stopped }
    readonly int member;
    readonly string room;
    readonly Func<Step,bool,Task<Result>> visit;
    readonly CancellationToken cancel;
    int locked;
    internal GpoReinvite(int slot,string server,Func<Step,bool,Task<Result>> action,CancellationToken stop){
        if(slot<1||slot>4||String.IsNullOrWhiteSpace(server)||action==null)throw new ArgumentException();
        member=slot;room=server;visit=action;cancel=stop;
    }
    async Task<Result> ReadOrSend(Step step,bool send=false){
        cancel.ThrowIfCancellationRequested();
        var result=await visit(step,send);
        cancel.ThrowIfCancellationRequested();
        return result;
    }
    internal async Task<State> Check(){
        if(Interlocked.CompareExchange(ref locked,1,0)!=0)return State.Stopped;
        var leader=new Step(0,Op.Membership,member,room);
        var guest=new Step(member,Op.Membership,0,room);
        var left=await ReadOrSend(leader);
        var right=await ReadOrSend(guest);
        if(left==Result.Ready&&right==Result.Ready){
            Interlocked.Exchange(ref locked,0);
            return State.Present;
        }
        // A vanished name is not proof of departure. Check an affirmative
        // out-of-party state, absence of an invitation, and the exact recipient.
        var outside=new Step(member,Op.OutsideParty,0,room);
        var invite=new Step(0,Op.Invite,member,room);
        var accept=new Step(member,Op.Accept,0,room);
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
    bool watchingMain;
    async Task WatchMain(GpoWindow[] group,GpoTarget world,LobbyPort port,int slot,string room,CancellationToken cancel){
        var main=group[slot];
        var leader=group[0];
        string pair="@"+leader.Nick+"  →  @"+main.Nick;
        bool pending=false;
        var watch=new GpoReinvite(slot,room,async (step,send)=>{
            if(!CurrentLobby(group,world))throw new OperationCanceledException();
            if(send&&step.Kind==Op.Invite){
                if(!gpoGroup.InTeam(main.Owner)||!gpoGroup.MarkTeam(main.Owner,main.Native,leader.Owner))
                    return Result.Unsafe;
                pending=true;
                ReportLobby("Возврат в пати   ·   "+pair);
            }
            // Only observe while waiting for the addressed invitation or the
            // membership confirmation. Never retry a write, even on timeout.
            bool wait=pending&&!send&&(step.Kind==Op.Accept||step.Kind==Op.Membership);
            for(int i=0;;i++){
                if(!CurrentLobby(group,world))throw new OperationCanceledException();
                var result=await LobbyCall(port,step,send,cancel);
                if(!CurrentLobby(group,world))throw new OperationCanceledException();
                if(!wait||result.ResultCode!=Result.Missing||i>=12)return result.ResultCode;
                await Task.Delay(900,cancel);
            }
        },cancel);
        watchingMain=true;
        ReportLobby("Следим за пати   ·   "+pair);
        Draw();
        while(true){
            await Task.Delay(12000,cancel);
            var state=await watch.Check();
            if(state==GpoReinvite.State.Stopped){
                ReportLobby("Контроль остановлен. Сверьте состав и приглашения в GPO. Автоповторов нет.");return;
            }
            if(state!=GpoReinvite.State.Restored)continue;
            if(!CurrentLobby(group,world)||gpoGroup.InTeam(main.Owner)||
               !gpoGroup.MarkTeam(main.Owner,main.Native,leader.Owner))throw new OperationCanceledException();
            pending=false;
            ReportLobby("Основа вернулась в пати   ·   "+pair+"   ·   Следим дальше");
        }
    }
}
