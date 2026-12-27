using System;
using System.Collections.Generic;
using System.Linq;

partial class Orbit {
    // The local queue has no timer, access to the game, or send operation.
    // A missing membership mark alone never establishes that an invite was declined.
    sealed partial class GpoGroup {
        readonly HashSet<string> invited=new HashSet<string>();
        public bool Watching {get;private set;}
        public string WatchTarget {get;private set;}
        public int WatchGeneration {get;private set;}
        void ResetWatch(){
            Watching=false;WatchTarget=null;invited.Clear();WatchGeneration++;
        }
        void ForgetInvitation(string member,string leader){
            if(member==leader)invited.Clear();else invited.Remove(member);
        }
        public bool SetWatch(List<Profile> roster,bool enabled,string target){
            if(!Active||Target==GpoTarget.TradeHub||!ValidRoster(roster)||
                target!=null&&!roster.Skip(1).Any(p=>p.Key==target))return false;
            Watching=enabled;WatchTarget=target;
            return true;
        }
        public bool Watched(string key){return Watching&&(WatchTarget==null||key==WatchTarget);}
        public bool Invited(string key){return invited.Contains(key);}
        public bool NoteInvite(string leader,string member,string native){
            return member!=leader&&Watched(member)&&Bound(member,native)&&
                InviteStatus(this,leader,member)==InviteStage.Ready&&invited.Add(member);
        }
        public bool EndInvite(string leader,string member,string native){
            return member!=leader&&Watched(member)&&Bound(member,native)&&
                InviteStatus(this,leader,member)==InviteStage.Ready&&invited.Remove(member);
        }
        public IEnumerable<Profile> Missing(List<Profile> roster){
            return roster.Skip(1).Where(p=>Watched(p.Key)&&!InTeam(p.Key));
        }
    }

    static string WatchHint(List<Profile> roster,GpoGroup group){
        if(!group.Watching||!ValidRoster(roster))return "";
        var target=roster.Skip(1).FirstOrDefault(p=>p.Key==group.WatchTarget);
        string title=target==null?"Все участники":"@"+target.Name;
        var missing=group.Missing(roster).ToList();
        if(missing.Count==0)return title+"   ·   Все в пати по отметкам. При выходе снимите отметку «В пати».";
        int sent=missing.Count(p=>group.Invited(p.Key));
        int ready=missing.Count(p=>InviteStatus(group,roster[0].Key,p.Key)==InviteStage.Ready)-sent;
        return title+"   ·   Сверить в игре   "+ready+"   ·   Приглашены   "+sent+
            "   ·   Ждём входа или лидера   "+(missing.Count-sent-ready)+". Откройте «Сбор пати».";
    }
}
