using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// Per-launch permissions are narrower than the saved "manage own launches" option.
// They disappear on a mismatch, a lost session or an explicit lock.
partial class Orbit {
    // Keep the leader as evidence of membership. Only followers receive a grant.
    // This state has no Windows dependencies and can be exercised with synthetic keys.
    sealed class PartyEconomyState {
        public readonly Dictionary<string,string> Members=new Dictionary<string,string>();
        public readonly HashSet<string> Pending=new HashSet<string>();
        public string Leader {get;private set;}
        public bool Active {get{return Leader!=null&&Members.Count>1;}}
        public bool Add(ManagedPlayers rights,string key,string owner,bool leader,bool menu){
            if(!LaunchFlight.Strong(key)||String.IsNullOrEmpty(owner)||Members.Count>=Orbit.GroupLimit||
                Members.ContainsKey(key)||Members.ContainsValue(owner))return false;
            if(leader){
                if(Members.Count!=0)return false;
                Leader=key;
            }else{
                if(Leader==null||!rights.GrantParty(key))return false;
                if(!menu)Pending.Add(key);
            }
            Members.Add(key,owner);
            return true;
        }
        public bool Background(string key,string pinned,string returning,bool menu){
            return !menu&&!String.IsNullOrEmpty(key)&&key!=Leader&&key!=pinned&&key!=returning;
        }
        public void Protect(Dictionary<string,PlayPolicy.Decision> decisions,bool groupOnly){
            if(Leader==null)return;
            if(decisions.ContainsKey(Leader))decisions[Leader]=new PlayPolicy.Decision("Лидер",true);
            if(groupOnly)foreach(string key in decisions.Keys.ToArray())
                if(!Members.ContainsKey(key))decisions[key]=new PlayPolicy.Decision("Только наблюдение",true);
        }
        public void Remove(ManagedPlayers rights,string key,Action<string> restore){
            if(key==Leader){Clear(rights,restore);return;}
            if(!Members.Remove(key))return;
            Pending.Remove(key);
            rights.EndParty(key);
            restore(key);
        }
        public void Clear(ManagedPlayers rights,Action<string> restore){
            Pending.Clear();
            foreach(var key in Members.Keys.ToArray())if(key!=Leader)Remove(rights,key,restore);
            Members.Clear();Leader=null;
        }
    }
    readonly PartyEconomyState partyState=new PartyEconomyState();
    Dictionary<string,string> partyMembers {get{return partyState.Members;}}
    bool PartySavings {get{return partyState.Active;}}
    bool gpoWorldEconomy;
    bool GpoWorldMember(string key,string owner,SiteGame game){
        return gpoWorldEconomy&&plan==null&&partyRoute==PartyRoute.Gpo&&
            game.Place==GpoPlace&&game.NativeIdentity==key&&game.Owner==owner&&
            !game.Evidence.Duplicate&&!game.Evidence.RateLimited&&
            gpoGroup.Bound(owner,key)&&gpoGroup.OnServer(owner);
    }
    void EnableWorldEconomy(){
        if(Isolated||closedApp||PlayingBusy()||partyRoute!=PartyRoute.Gpo||!gpoGroup.Active)return;
        var list=Roster(data);
        if(!ValidRoster(list)||!gpoGroup.OnServer(list[0].Key)||gpoGroup.Arrived<2){
            notice.Text="Отметьте вход лидера и хотя бы одного участника на сервер.";return;
        }
        var selected=list.Where(p=>gpoGroup.OnServer(p.Key)).ToList();
        string[] keys=selected.Select(LinkedKey).ToArray();
        if(!Confirm("Мягкая экономия для свёрнутых окон GPO после перехода в мир. Проверьте аккаунты и сервер в игре.\n\nЛидер   @"+list[0].Name+
            "\nФон   "+String.Join(", ",selected.Skip(1).Select(p=>"@"+p.Name))+
            "\n\nПрименить к отмеченным участникам? Лидер и активное окно останутся без ограничений группы."))return;
        UpdatePlayers();
        if(closedApp||PlayingBusy()||playerDialogOpen||!goodSnapshot||partyRoute!=PartyRoute.Gpo||
            !list.SequenceEqual(Roster(data))||!keys.SequenceEqual(selected.Select(LinkedKey))||
            selected.Any(p=>!gpoGroup.OnServer(p.Key)||!CanMarkGpo(p,LinkedKey(p)))){
            notice.Text="Состав изменился. Экономия не включена.";return;
        }
        ClearPreviousMembers();
        gpoWorldEconomy=true;
        for(int i=0;i<keys.Length;i++){
            SiteGame site;
            if(!gameLinks.TryGetValue(keys[i],out site)||!GpoWorldMember(keys[i],selected[i].Key,site)||
                !partyState.Add(managed,keys[i],selected[i].Key,i==0,true)){
                ClearPreviousMembers();Draw();
                notice.Text="Не удалось подтвердить окна или доступ к ним. Групповая экономия отключена.";return;
            }
        }
        UpdatePlayers();Draw();
        notice.Text=PartySavings?"Мягкая экономия включена. Сверните фоновые окна, когда закончите настройку.":"Состав изменился. Проверьте окна GPO.";
    }
    bool EligibleBackground(string key,bool minimize){
        SiteGame game;
        // The menu can remain open after the queue ends and across a GPO teleport.
        bool menu=minimize&&gameLinks.TryGetValue(key,out game)&&game.Place==GpoPlace;
        return partyState.Background(key,playMode?primaryKey:null,meter.GraceKey,menu)&&
            (key!=returnKey||elapsed.Elapsed.TotalSeconds>=returnGrace);
    }

    static bool CanParkMember(string key,string leader,int id,int active,bool admitted,bool pending,bool ready,bool dialog){
        return admitted&&pending&&ready&&!dialog&&id>0&&active>0&&active!=id&&
            LaunchFlight.Strong(key)&&LaunchFlight.Strong(leader)&&leader!=key;
    }
    void RegisterMember(Journey run,string key){
        if(!run.GroupEco||Isolated||testingMode||run!=plan||!PartyConnectionReady(run,key))return;
        if(!partyState.Add(managed,key,run.Current.Account.Key,run.Index==0,run.Route==PartyRoute.Gpo||run.Place==GpoPlace))return;
        policy.Reset();last="";
    }
    void ClearPreviousMembers(){
        gpoWorldEconomy=false;
        partyState.Clear(managed,meter.RestoreForeground);
        policy.Reset();relief.Break();last="";
    }
    void StopPartySavings(){
        if(plan!=null&&plan.GroupRun)plan.GroupEco=false;
        ClearPreviousMembers();UpdatePlayers();Draw();
        notice.Text="Разрешения группы сняты. Остались только отдельные настройки окон.";
    }
    bool MemberPresent(string key){
        string owner,label;SiteGame game;
        return partyMembers.TryGetValue(key,out owner)&&seen.ContainsKey(key)&&
            (key==partyState.Leader||managed.CanChange(key,data.ManageOwnLaunch))&&
            labels.TryGetValue(key,out label)&&label==owner&&gameLinks.TryGetValue(key,out game)&&game.Owner==owner&&
            game.NativeIdentity==key&&(gpoWorldEconomy?GpoWorldMember(key,owner,game):
                game.Evidence.ConfirmedForStatistics&&ConnectionIssue(game)=="");
    }
    void CheckPartySavings(Process[] windows,bool reliable){
        if(Isolated||testingMode||closedApp||partyMembers.Count==0||!reliable||playerDialogOpen)return;
        if(!MemberPresent(partyState.Leader)){
            if(plan!=null&&plan.GroupRun)plan.GroupEco=false;
            ClearPreviousMembers();return;
        }
        foreach(var key in partyMembers.Keys.ToArray())if(key!=partyState.Leader&&!MemberPresent(key)){
            partyState.Remove(managed,key,meter.RestoreForeground);last="";
        }
        if(plan==null&&!PartySavings){ClearPreviousMembers();return;}
        if(partyState.Pending.Count==0||pausedByUser||sampling!=null||comparison!=null||restorePending||
            flight.Pending||plan!=null&&plan.Stopped)return;
        // Park only once, when a different member is active. Never fight a manual restore.
        int foreground=LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
        if(!partyMembers.Keys.Any(k=>seen.ContainsKey(k)&&seen[k]==foreground))return;
        foreach(var p in windows){
            try{
                string key=WindowKey(p);
                if(!partyState.Pending.Contains(key))continue;
                if(!EligibleBackground(key,true)||LoadMeter.IsIconic(p.MainWindowHandle)){partyState.Pending.Remove(key);continue;}
                if(CanParkMember(key,partyState.Leader,p.Id,foreground,MayManage(p,key),true,MemberPresent(key),PlayerDialog(p))&&
                    LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow())==foreground&&MayManage(p,key)){
                    partyState.Pending.Remove(key);LoadMeter.Minimize(p);
                }
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
    }
}
