using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    enum GpoTarget { InGame,FirstSea,SecondSea,TradeHub,UniverseHub }
    static string TargetName(GpoTarget value){
        switch(value){
            case GpoTarget.FirstSea:return "First Sea";
            case GpoTarget.SecondSea:return "Second Sea";
            case GpoTarget.TradeHub:return "Trade Hub";
            case GpoTarget.UniverseHub:return "Universe Hub";
            default:return "Выбрать в игре";
        }
    }

    // Only Windows process identities accepted by the current launch can have
    // manual check marks. No game membership or party state is inferred from a PID.
    sealed partial class GpoGroup {
        readonly Dictionary<string,string> windows=new Dictionary<string,string>();
        readonly HashSet<string> arrived=new HashSet<string>(),team=new HashSet<string>();
        public GpoTarget Target {get;private set;}
        public bool Active {get{return windows.Count>0;}}
        public int Arrived {get{return arrived.Count;}}
        public int PartyCount {get{return team.Count;}}
        public void SetTarget(GpoTarget value){
            if(Target==value)return;
            Target=value;ClearMarks();
        }
        public void Start(){windows.Clear();ClearMarks();}
        public void ClearMarks(){arrived.Clear();team.Clear();ResetWatch();}
        public void Clear(){Start();Target=GpoTarget.InGame;}
        public bool Add(string owner,string key){
            if(String.IsNullOrEmpty(owner)||!LaunchFlight.Strong(key)||windows.ContainsKey(owner)||windows.ContainsValue(key))return false;
            windows.Add(owner,key);return true;
        }
        public bool Bound(string owner,string key){
            string current;
            return owner!=null&&windows.TryGetValue(owner,out current)&&current==key;
        }
        public void Prune(Dictionary<string,int> live,Dictionary<string,string> owners,string leader){
            if(!Active)return;
            foreach(var pair in windows.ToArray()){
                string owner;
                if(live.ContainsKey(pair.Value)&&owners.TryGetValue(pair.Value,out owner)&&owner==pair.Key)continue;
                windows.Remove(pair.Key);
                arrived.Remove(pair.Key);team.Remove(pair.Key);
                ForgetInvitation(pair.Key,leader);
                if(pair.Key==leader)team.Clear();
            }
            if(!Active)ResetWatch();
        }
        public bool OnServer(string owner){return arrived.Contains(owner);}
        public bool InTeam(string owner){return team.Contains(owner);}
        public bool MarkServer(string owner,string key,string leader){
            if(!Bound(owner,key))return false;
            if(!arrived.Add(owner)){
                arrived.Remove(owner);team.Remove(owner);
                ForgetInvitation(owner,leader);
                if(owner==leader)team.Clear();
            }
            return true;
        }
        public bool MarkTeam(string owner,string key,string leader){
            if(!Bound(owner,key)||!OnServer(owner)||!OnServer(leader)||Target==GpoTarget.TradeHub)return false;
            if(owner!=leader&&!InTeam(leader))return false;
            // The first invite may precede the leader's membership mark. Only
            // leaving the party invalidates all of the leader's pending invites.
            if(owner!=leader||InTeam(leader))ForgetInvitation(owner,leader);
            if(!team.Add(owner)){
                if(owner==leader)team.Clear();else team.Remove(owner);
            }
            return true;
        }
    }
    readonly GpoGroup gpoGroup=new GpoGroup();
    string GpoTargetLabel(){return TargetName(gpoGroup.Target);}
    string GpoHint(){
        if(watchingNames)return "Оставьте открытыми окна лидера и включённых участников. Остальные можно свернуть.";
        if(LobbyBusy)return "Можно остановить автовход в любой момент. Уже отправленные действия не отменяются.";
        if(gpoGroup.Watching)return WatchHint(Roster(data),gpoGroup);
        if(lobbyMode!=LobbyMode.Off)return "Для одной группы. Сверьте ники с игрой. Если меню не поддерживает управление через Windows, Orbit остановится.";
        string destination=gpoGroup.Target==GpoTarget.TradeHub||gpoGroup.Target==GpoTarget.UniverseHub?
            "Сверьте "+GpoTargetLabel()+" и сервер во всех окнах.":
            "Для входа в мир выберите «Обычный». Сверьте море и сервер во всех окнах.";
        return "«Частные серверы / Присоединение друзей» → нижнее поле «Код Сервера». "+
            "Введите код и нажмите вне поля. INVALID CODE! означает, что код неверный. "+destination;
    }
    void ChooseGpoTarget(){
        if(PlayingBusy()||partyRoute!=PartyRoute.Gpo)return;
        var f=new Form(this,"Куда заходим в GPO","Общая подсказка для всех окон. В самой игре сверьте сервер и море у всех участников. Смена направления сбросит отметки.");
        foreach(GpoTarget value in Enum.GetValues(typeof(GpoTarget))){
            var selected=value;
            var pick=Btn(TargetName(value),delegate{
                if(plan!=null||closedApp)return;
                if(gpoWorldEconomy&&selected!=gpoGroup.Target)ClearPreviousMembers();
                if(!CanUseLobby(lobbyMode,selected))lobbyMode=LobbyMode.Off;
                if(gpoGroup.Target!=selected)lobbyStatus="";
                gpoGroup.SetTarget(selected);f.Close();Draw();
            },value==gpoGroup.Target?"#54418A":Line);
            Gap(f.Body,pick,8);
        }
        f.ShowDialog();
    }
    void RegisterGpo(Journey run,string key){
        if(run.Route==PartyRoute.Gpo)gpoGroup.Add(run.Current.Account.Key,key);
    }
    void PruneGpo(){
        if(!gpoGroup.Active)return;
        var roster=Roster(data);
        if(lobbyNames==null||!lobbyNames.Same(roster)||roster.Count<2){
            ForgetLobby();gpoGroup.Clear();ClearPreviousMembers();ResetPartyCode();return;
        }
        gpoGroup.Prune(seen,labels,roster[0].Key);
        if(!gpoGroup.Active&&plan==null){ForgetLobby();ResetPartyCode();}
    }
    void MarkGpo(Profile p,string key,bool team){
        if(!CanMarkGpo(p,key))return;
        var roster=Roster(data);
        if(!roster.Any(x=>x.Key==p.Key))return;
        if(lobbyStatus!=""&&gpoGroup.InTeam(p.Key))lobbyStatus="";
        if(team)gpoGroup.MarkTeam(p.Key,key,roster[0].Key);
        else {
            if(gpoWorldEconomy&&gpoGroup.OnServer(p.Key))ClearPreviousMembers();
            gpoGroup.MarkServer(p.Key,key,roster[0].Key);
        }
        Draw();
    }
    bool CanMarkGpo(Profile p,string key){
        return !closedApp&&!LobbyBusy&&plan==null&&partyRoute==PartyRoute.Gpo&&FivePlace==GpoPlace&&
            !pausedByUser&&!playerDialogOpen&&goodSnapshot&&ConfirmedGpo(p,key);
    }
    void GpoMarkButtons(StackPanel body,Profile p,string key){
        if(!CanMarkGpo(p,key))return;
        bool arrived=gpoGroup.OnServer(p.Key),joined=gpoGroup.InTeam(p.Key);
        var leader=Roster(data).First();
        var button=Btn(arrived?"✓ На сервере":"Я на сервере",()=>MarkGpo(p,key,false),arrived?"#1D433D":"#403762",arrived?Mint:White);
        button.FontSize=12;button.Padding=new Thickness(2,5,2,5);
        button.ToolTip="После загрузки мира GPO сверьте сервер с лидером. Нажмите повторно, чтобы снять отметку.";
        Gap(body,button,5);
        if(gpoGroup.Target==GpoTarget.TradeHub)return;
        var party=Btn(joined?"✓ В пати":"Я в пати",()=>MarkGpo(p,key,true),joined?"#1D433D":Line,joined?Mint:White);
        party.FontSize=12;party.Padding=new Thickness(2,5,2,5);
        party.IsEnabled=arrived&&(leader.Key==p.Key||gpoGroup.InTeam(leader.Key));
        party.ToolTip=joined?(leader.Key==p.Key?"Нажатие снимет отметки пати у всей группы.":
            "После выхода нажмите, чтобы снять отметку. Участник снова появится в списке приглашений."):
            "После принятия приглашения сверьте состав в GPO. Отметьте сначала лидера, затем участника.";
        Gap(body,party,5);
    }
}
