using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// This model contains neither a server code nor a Windows handle. Commands are
// issued once. Only read-only predicates can wait for an interface transition.
internal sealed class GpoFlow {
    internal enum Op {
        Menu, Open, CheckField, CheckJoin, Fill, Join, Destination, PickServer,
        World, OpenParty, CreateParty, LeaderParty, Invite, Accept, Membership, OutsideParty, Finished,
        NickMembership, NickInvite
    }
    internal sealed class Step {
        public readonly int Slot,Peer;
        public readonly Op Kind;
        public readonly string Server,Recipient;
        public Step(int slot,Op kind,int peer,string server,string recipient=null){
            Slot=slot;Kind=kind;Peer=peer;Server=server;Recipient=recipient;
        }
        public bool Writes {get{
            return Kind==Op.Open||Kind==Op.Fill||Kind==Op.Join||Kind==Op.Destination||
                   Kind==Op.PickServer||Kind==Op.OpenParty||Kind==Op.CreateParty||Kind==Op.Invite||Kind==Op.Accept||
                   Kind==Op.NickInvite;
        }}
    }
    internal sealed class Reply {
        public readonly bool Ok;
        public readonly string Server;
        public Reply(bool ok,string server=null){Ok=ok;Server=server;}
    }
    readonly int count;
    readonly bool party,namesOnly;
    readonly Func<Step,Task<Reply>> attempt;
    readonly Action<int,bool> confirmed;
    readonly CancellationToken cancel;
    readonly HashSet<string> sent=new HashSet<string>();
    internal Step Current {get;private set;}
    internal string Error {get;private set;}
    bool started;
    string server;
    internal GpoFlow(int n,bool withParty,Func<Step,Task<Reply>> action,Action<int,bool> mark,CancellationToken stop,bool selectedNames=false){
        if(n<2||n>Orbit.GroupLimit||action==null||mark==null)throw new ArgumentException();
        count=n;party=withParty;namesOnly=selectedNames;attempt=action;confirmed=mark;cancel=stop;
    }
    async Task<bool> Send(int slot,Op op,int peer=-1){
        cancel.ThrowIfCancellationRequested();
        var action=Current=new Step(slot,op,peer,server);
        if(action.Writes&&!sent.Add(slot+"/"+op+"/"+peer))throw new InvalidOperationException();
        var reply=await attempt(action);
        cancel.ThrowIfCancellationRequested();
        if(reply==null||!reply.Ok)return false;
        if(op==Op.World){
            if(String.IsNullOrWhiteSpace(reply.Server))return false;
            if(server==null&&slot==0)server=reply.Server;
            if(!String.Equals(server,reply.Server,StringComparison.Ordinal)){
                Error="Сервер отличается от сервера лидера. Приглашения остановлены.";return false;
            }
        }
        return true;
    }
    internal async Task<bool> Run(){
        if(started)throw new InvalidOperationException();
        started=true;
        // Don't open any menu until all account names are corroborated. Do
        // not disclose a code until every window has an unambiguous join UI.
        for(int i=0;i<count;i++)if(!await Send(i,Op.Menu))return false;
        for(int i=0;i<count;i++){
            if(!await Send(i,Op.Open)||!await Send(i,Op.CheckField)||!await Send(i,Op.CheckJoin))return false;
        }
        for(int i=0;i<count;i++){
            if(i!=0&&!await Send(0,Op.World))return false;
            if(!await Send(i,Op.Fill)||!await Send(i,Op.Join)||!await Send(i,Op.Destination))return false;
            if(i!=0&&!await Send(i,Op.PickServer))return false;
            if(!await Send(i,Op.World))return false;
            confirmed(i,false);
        }
        for(int i=0;i<count;i++)if(!await Send(i,Op.World))return false;
        if(party){
            if(!await Send(0,Op.OpenParty)||!await Send(0,Op.CreateParty)||!await Send(0,Op.LeaderParty))return false;
            confirmed(0,true);
            for(int i=1;!namesOnly&&i<count;i++){
                if(!await Send(0,Op.World)||!await Send(i,Op.World)||!await Send(0,Op.LeaderParty))return false;
                if(!await Send(0,Op.Invite,i))return false;
                if(!await Send(i,Op.Accept,0))return false;
                if(!await Send(0,Op.Membership,i)||!await Send(i,Op.Membership,0))return false;
                if(!await Send(0,Op.World)||!await Send(i,Op.World))return false;
                confirmed(i,true);
            }
        }
        for(int i=0;i<count;i++){
            if(!await Send(i,Op.World))return false;
            if(party&&(!namesOnly||i==0)&&!await Send(i,i==0?Op.LeaderParty:Op.Membership,i==0?-1:0))return false;
        }
        Current=new Step(0,Op.Finished,-1,server);
        return true;
    }
}
