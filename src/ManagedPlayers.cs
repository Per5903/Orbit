using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

internal sealed class ManagedPlayers {
    // All grants are in memory. An account label, PID or HWND alone never grants access.
    readonly long managerStarted;
    readonly HashSet<string> allowed=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> blocked=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> automatic=new HashSet<string>(StringComparer.Ordinal);
    bool ownLaunch;
    readonly HashSet<string> party=new HashSet<string>();
    public bool GrantParty(string key){
        if(!LaunchFlight.Strong(key)||blocked.Contains(key)||managerStarted<=0)return false;
        long born;
        if(!Int64.TryParse(key.Split('-')[1],out born)||born<=managerStarted||born>DateTime.MaxValue.Ticks)return false;
        party.Add(key);return true;
    }
    public void EndParty(string key){party.Remove(key);}
    public ManagedPlayers(long born){managerStarted=born;}
    public bool CanChange(string key,bool permitAutomatic=true){
        return !String.IsNullOrEmpty(key)&&(party.Contains(key)||allowed.Contains(key)&&(permitAutomatic||!automatic.Contains(key)));
    }
    // Apply this before checking snapshot quality. Even a failed poll must respect revocation.
    public bool SetOwnLaunch(bool enabled){
        ownLaunch=enabled;
        if(enabled||automatic.Count==0)return false;
        allowed.ExceptWith(automatic);
        automatic.Clear();
        return true;
    }
    public bool Set(string key,bool value){
        if(!LaunchFlight.Strong(key))return false;
        automatic.Remove(key);
        if(!value){blocked.Add(key);bool wasParty=party.Remove(key);return allowed.Remove(key)||wasParty;}
        blocked.Remove(key);return allowed.Add(key);
    }
    public bool Admit(string key,string actualNativeKey,string owner,string matched,bool confirmed,bool reliable){
        if(!ownLaunch||!reliable||!confirmed||!LaunchFlight.Strong(key)||key!=actualNativeKey||String.IsNullOrEmpty(owner)||owner!=matched||
            blocked.Contains(key)||allowed.Contains(key)||managerStarted<=0)return false;
        long born;
        if(!Int64.TryParse(key.Split('-')[1],out born)||born<=managerStarted||born>DateTime.MaxValue.Ticks)return false;
        allowed.Add(key);automatic.Add(key);return true;
    }
    public bool Reconcile(IEnumerable<string> active,Func<string,bool> verified){
        if(allowed.Count==0)return false;
        var available=new HashSet<string>(active);
        int before=allowed.Count;
        foreach(var key in automatic.ToArray())if(!available.Contains(key)||!verified(key)){automatic.Remove(key);allowed.Remove(key);}
        allowed.RemoveWhere(k=>!available.Contains(k));
        return allowed.Count!=before;
    }
    internal void Filter(Dictionary<string,PlayPolicy.Decision> decisions){
        if(decisions==null)return;
        foreach(var key in decisions.Keys.ToArray())
            if(!CanChange(key))decisions[key]=new PlayPolicy.Decision("Только наблюдение",true);
    }
    internal static void SelfTest(Action<bool,string> check){
        var s=new ManagedPlayers(101);
        check(!s.Admit("35-102","35-102","x","x",true,true)&&!s.CanChange("35-102"),
            "A confirmed launch alone never grants control");
        s.SetOwnLaunch(true);
        check(!s.CanChange("35-20")&&!s.Admit("35-20","35-20","x","x",true,true)&&
            !s.Admit("35-101","35-101","x","x",true,true),"Existing process including a late window stays read-only");
        check(!s.Admit("35-102","35-111","x","x",true,true)&&!s.Admit("35-102","35-102","","",true,true)&&
            !s.Admit("35-102","35-102","x","y",true,true)&&!s.Admit("35-102","35-102","x","x",false,true)&&
            !s.Admit("35-102","35-102","x","x",true,false),"Require confirmed launch, matching identity and complete evidence");
        check(s.Admit("35-102","35-102","x","x",true,true)&&s.CanChange("35-102")&&!s.CanChange("35-103")&&!s.Set("35",true),
            "Automatic grant covers only the exact new process");
        check(s.Reconcile(new[]{"35-102"},k=>false)&&!s.CanChange("35-102"),"Lost launch proof revokes automatic grant");
        check(s.Set("36-103",true)&&s.Admit("35-102","35-102","x","x",true,true)&&
            !s.CanChange("35-102",false)&&s.CanChange("36-103",false)&&s.SetOwnLaunch(false)&&
            !s.CanChange("35-102")&&s.CanChange("36-103")&&!s.Admit("35-102","35-102","x","x",true,true),
            "Disabling automatic control revokes only automatic grants, even without a new snapshot");
        s.SetOwnLaunch(true);
        check(s.Set("35-102",true)&&s.Set("35-102",false)&&!s.Admit("35-102","35-102","x","x",true,true),"Manual protection survives repeated connection checks");
        s.Set("35-104",true);
        var plan=new Dictionary<string,PlayPolicy.Decision>();
        foreach(var k in new[]{"35-102","35-104"})plan[k]=new PlayPolicy.Decision("test",false,true,true,2);
        s.Filter(plan);
        check(plan["35-102"].Protected&&!plan["35-102"].Economize&&plan["35-104"].Economize,
            "Protection is the last filter even on an experimental plan");
        check(s.Reconcile(new[]{"35-105"},k=>true)&&!s.CanChange("35-104")&&!s.CanChange("35-105"),"Grant expires when its process leaves");
    }
}
partial class Orbit {
    static long OwnStart(){
        try{using(var p=Process.GetCurrentProcess())return p.StartTime.ToUniversalTime().Ticks;}catch{return 0;}
    }
    readonly ManagedPlayers managed=new ManagedPlayers(OwnStart());
    bool MayManage(string key){return !Isolated&&!testingMode&&goodSnapshot&&managed.CanChange(key,data.ManageOwnLaunch)&&seen.ContainsKey(key);}
    bool MayManage(Process p,string key){
        if(!MayManage(key)||p==null)return false;
        try{
            return !p.HasExited&&p.Id==seen[key]&&p.SessionId==Players.Session&&p.ProcessName=="RobloxPlayerBeta"&&
                WindowKey(p)==key&&p.MainWindowHandle!=IntPtr.Zero&&LoadMeter.ForegroundPid(p.MainWindowHandle)==p.Id;
        }catch{return false;}
    }
    void ApplyPlayerProtection(Dictionary<string,PlayPolicy.Decision> decisions){
        if(decisions!=null)managed.Filter(decisions);
    }
    void RefreshManagedPlayers(){
        if(Isolated||testingMode)return;
        bool change=managed.SetOwnLaunch(data.ManageOwnLaunch);
        if(goodSnapshot)change|=managed.Reconcile(seen.Keys,delegate(string key){
            SiteGame link;string label;
            return gameLinks.TryGetValue(key,out link)&&link.NativeIdentity==key&&link.Evidence.ConfirmedForStatistics&&
                labels.TryGetValue(key,out label)&&label==link.Owner;
        });
        if(data.ManageOwnLaunch&&goodSnapshot)foreach(var pair in gameLinks){
            string label;
            if(!seen.ContainsKey(pair.Key)||!labels.TryGetValue(pair.Key,out label))continue;
            var g=pair.Value;
            if(managed.Admit(pair.Key,g.NativeIdentity,g.Owner,label,g.Evidence.ConfirmedForStatistics,goodSnapshot)){
                change=true;Log("Подтверждена игра из Orbit   ·   PID "+seen[pair.Key]);
            }
        }
        if(change){
            if(!managed.CanChange(primaryKey))primaryKey="";
            foreach(var key in playerSizes.Keys)if(seen.ContainsKey(key)&&!managed.CanChange(key)){
                notice.Text="Управление отключено. Проверьте размер окна Player   ·   PID "+seen[key];
                Log(notice.Text);break;
            }
            policy.Reset();last="";
        }
    }
    void ToggleControl(string key,int pid){
        if(Isolated||testingMode||!LaunchFlight.Strong(key))return;
        if(managed.CanChange(key)){
            if(comparison!=null)StopComparison("Сравнение остановлено перед отключением управления.");
            // Return only our own exact frame while permission still exists. Do
            // not wait for an asynchronous resize or condition revocation on it.
            bool restored=false;
            try{restored=RestoreOneSize(key,false);}
            finally{managed.Set(key,false);}
            if(key==primaryKey)primaryKey="";
            meter.RestoreForeground(key);
            policy.Reset();UpdatePlayers();Draw();
            notice.Text="Только наблюдение   ·   PID "+pid+
                (restored?"":"   ·   Возврат размера не подтверждён. Проверьте окно Player.");
            Log(notice.Text);return;
        }
        if(!CanChangePlayView())return;
        if(!seen.ContainsKey(key)||seen[key]!=pid||!goodSnapshot){notice.Text="Не удалось проверить окно. Обновите список.";return;}
        WithPlayer(pid,key,delegate(Process p){
            if(LoadMeter.ForegroundPid(p.MainWindowHandle)!=pid||PlayerDialog(p)){notice.Text="Проверьте окно Player.";return;}
            managed.Set(key,true);
            policy.Reset();UpdatePlayers();Draw();
            notice.Text="Разрешено управление окном до выхода из Orbit   ·   PID "+pid;
            Log(notice.Text);
        });
    }
    Button ControlButton(string key,int pid,string identity){
        bool active=MayManage(key)||playDemoProfiles!=null&&playDemoProfiles.ContainsKey(key);
        var status=active?"Отключить управление":"Разрешить управление";
        var b=IconButton(active?"\uE785":"\uE72E",status+"   ·   "+identity,()=>ToggleControl(key,pid),
            active?"#243931":"#302944",active?Mint:"#C9B9FF");
        b.ToolTip=active?"Управление включено. Нажмите, чтобы снять ограничения и оставить только наблюдение.":
            "Только наблюдение. Разрешить оптимизацию, сворачивание и управление этим окном до выхода из Orbit.";
        b.Width=b.Height=30;b.Padding=new Thickness(3);
        b.IsEnabled=playDemoProfiles!=null||!Isolated&&LaunchFlight.Strong(key);
        return b;
    }
}
