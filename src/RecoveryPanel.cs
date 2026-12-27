using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Orbit {
    // Confirmation needs two independent monitor samples. UI redraws do not count.
    sealed class RecoveryAbsence {
        long stamp;
        public bool Confirmed {get;private set;}
        public void Observe(bool absent,long now){
            if(!absent||now<=0){stamp=0;Confirmed=false;return;}
            if(stamp==now)return;
            Confirmed=stamp>0&&now>stamp&&now-stamp<=6L*Stopwatch.Frequency;
            stamp=now;
        }
    }
    sealed class RecoverySlot {
        public readonly string Owner,Name,Key;
        public readonly bool Shared;
        public bool Lost;
        readonly RecoveryAbsence missing=new RecoveryAbsence();
        public RecoverySlot(Profile p,string key){Owner=p.Key;Name=p.Name;Key=key;Shared=p.SharedSite;}
        public bool Matches(Profile p){
            return p!=null&&Owner==p.Key&&Name==p.Name&&Shared==p.SharedSite;
        }
        public void Observe(bool reliable,bool present,long stamp){
            missing.Observe(reliable&&!present,stamp);
            if(reliable&&present)Lost=false;
            if(missing.Confirmed)Lost=true;
        }
    }
    // No Journey, invitation, browser session, server code or process handle is retained.
    sealed class RecoveryGroup {
        public readonly List<RecoverySlot> Slots=new List<RecoverySlot>();
        public readonly string Place;
        public readonly PartyRoute Route;
        public readonly RecoveryAbsence Empty=new RecoveryAbsence();
        public RecoveryGroup(string place,PartyRoute route){Place=place;Route=route;}
        public bool Matches(IList<Profile> roster,string place,PartyRoute route){
            if(Place!=place||Route!=route||!ValidRoster(roster)||roster.Count!=Slots.Count)return false;
            for(int i=0;i<Slots.Count;i++)if(!Slots[i].Matches(roster[i]))return false;
            return true;
        }
        public bool SameSelection(IList<string> keys){
            if(keys==null)return true; // Default legacy selection is checked in full at display and confirmation.
            if(keys.Count!=Slots.Count)return false;
            for(int i=0;i<keys.Count;i++)if(keys[i]!=Slots[i].Owner)return false;
            return true;
        }
        public bool Ordinary {get{return Route==PartyRoute.Game&&!String.IsNullOrEmpty(Place)&&
            Place!=GpoPlace&&Storage.Place(Place)==Place;}}
        public void Observe(bool reliable,IDictionary<string,int> windows,int hidden,long stamp){
            foreach(var slot in Slots)slot.Observe(reliable,windows.ContainsKey(slot.Key),stamp);
            Empty.Observe(reliable&&windows.Count==0&&hidden==0,stamp);
        }
        public bool CanRepeat(RecoverySlot slot){
            return Ordinary&&slot!=null&&slot.Lost&&Slots.Contains(slot)&&Empty.Confirmed;
        }
    }
    RecoveryGroup recovery;
    StackPanel recoveryRows;
    string recoveryPaint;
    bool recoveryPrompt;

    void AttachRecovery(Journey run){
        recovery=null;
        if(Isolated||testingMode||closedApp||!goodSnapshot||run==null||!run.GroupRun||
            run.Expected==null||run.Expected.Length!=run.Steps.Count||run.Expected.Length>GroupLimit||
            !ExactWindows(run.Expected,stableKeys)||!ExactWindows(run.Expected,seen.Keys.ToArray()))return;
        var group=new RecoveryGroup(run.Place,run.Route);
        foreach(var step in run.Steps){
            var p=step.Account;
            string key=LinkedKey(p);
            SiteGame site;
            if(key==null||!run.Expected.Contains(key)||!gameLinks.TryGetValue(key,out site)||
                site.NativeIdentity!=key||site.Owner!=p.Key||site.Place!=run.Place||
                !site.Evidence.ConfirmedForStatistics||ConnectionIssue(site)!=""||
                group.Slots.Any(s=>s.Key==key||s.Owner==p.Key))return;
            group.Slots.Add(new RecoverySlot(p,key));
        }
        if(group.Matches(Roster(data),FivePlace,partyRoute))recovery=group;
    }
    bool RecoveryReliable(){
        return goodSnapshot&&!playerDialogOpen&&resources!=null&&resources.Complete&&
            resources.Stamp==meter.SampleStamp&&resources.Game.Complete&&resources.Game.Count==seen.Count&&
            resources.Dialog.Count==0&&resources.Idle.Complete&&meter.SystemFresh&&
            elapsed.Elapsed.TotalSeconds-snapshotAt<=5;
    }
    void UpdateRecovery(){
        var group=recovery;
        if(group==null)return;
        // A new launch, changed group or sign-in invalidates the old offer.
        if(Isolated||testingMode||closedApp||plan!=null||LaunchBusy||
            group.Slots.Any(s=>sessions.ContainsKey(s.Owner))||!group.SameSelection(data.FiveKeys)||
            group.Route!=partyRoute||group.Place!=FivePlace)recovery=null;
        else{
            bool reliable=RecoveryReliable();
            if(reliable&&group.Slots.Any(s=>seen.ContainsKey(s.Key)&&
                (!labels.ContainsKey(s.Key)||labels[s.Key]!=s.Owner)))recovery=null;
            else group.Observe(reliable,seen,reliable?resources.Idle.Count:-1,meter.SampleStamp);
        }
        PaintRecovery();
    }
    string RecoveryHold(RecoveryGroup group){
        if(group==null||group!=recovery||Isolated||testingMode||closedApp||closingPrompt)return "Повтор недоступен.";
        if(!group.Ordinary)return group.Place==GpoPlace||group.Route==PartyRoute.Gpo?
            "Для GPO повтор отключён. Проверьте сервер и пати в игре.":
            "Для входа к лидеру или в приватку выберите новый маршрут вручную.";
        if(!RecoveryReliable())return "Проверяем список окон и фоновых процессов Player.";
        if(seen.Count!=0||resources.Idle.Count!=0)return "Повтор недоступен, пока работает хотя бы один Player, включая трей.";
        if(!group.Empty.Confirmed)return "Ждём повторной проверки отсутствия Player.";
        if(PlayingBusy()||gpoGroup.Active||sessions.Count!=0||webLife.Draining!=0||deletingShared||restorePending)
            return "Завершите текущую операцию и закройте страницы Orbit.";
        return HoldLaunch(0,false);
    }
    bool CanRepeatNow(RecoveryGroup group,RecoverySlot slot){
        if(group==null||group!=recovery||!group.CanRepeat(slot)||RecoveryHold(group)!=""||
            !group.Matches(Roster(data),FivePlace,partyRoute)||
            data.Profiles.Count(p=>p.Key==slot.Owner)!=1||!data.Profiles.Any(slot.Matches))return false;
        // A tray process and an unrelated client are both disqualifying. This
        // check never activates a window or calls the performance controller.
        using(var actual=Players.Capture())return Players.LaunchAllowed(actual.Complete,actual.All.Count);
    }
    void RepeatLost(RecoveryGroup group,RecoverySlot slot){
        if(recoveryPrompt||Isolated||testingMode)return;
        recoveryPrompt=true;
        try{
            if(!CanRepeatNow(group,slot)){notice.Text="Условия изменились. Проверьте состав и окна Player.";return;}
            int epoch=pauseEpoch;
            if(!Confirm("Запустить только карточку @"+slot.Name+" в "+PlaceLabel(data,group.Place)+
                "?\n\nИспользуется текущий вход сайта. Сервер может отличаться. Остальные карточки не запустятся."))return;
            if(epoch!=pauseEpoch||!CanRepeatNow(group,slot)){
                notice.Text="Повтор отменён. Изменились условия запуска.";return;
            }
            var account=data.Profiles.Single(slot.Matches);
            recovery=null;
            PaintRecovery();
            // The same single-client path as Play, using the original place,
            // not the card's possibly different default game.
            StartCard(account,group.Place);
        }finally{recoveryPrompt=false;}
    }
    void RecoveryPanel(StackPanel host,IList<Profile> roster=null){
        if(recovery!=null&&!recovery.Matches(roster??Roster(data),FivePlace,partyRoute))recovery=null;
        var rows=new StackPanel();
        rows.Unloaded+=delegate{if(recoveryRows==rows)recoveryRows=null;};
        host.Children.Add(rows);recoveryRows=rows;recoveryPaint=null;
        PaintRecovery();
    }
    void PaintRecovery(){
        if(tab!=FiveTab||recoveryRows==null||closedApp)return;
        var group=recovery;
        if(group==null||!group.Slots.Any(s=>s.Lost)){
            if(recoveryRows.Children.Count!=0)recoveryRows.Children.Clear();
            recoveryPaint=null;return;
        }
        string hold=RecoveryHold(group);
        var lost=group.Slots.Where(s=>s.Lost).ToArray();
        string paint=hold+"|"+String.Join(",",lost.Select(s=>s.Key));
        if(recoveryPaint==paint)return;
        recoveryPaint=paint;
        recoveryRows.Children.Clear();
        var body=new StackPanel();
        var dismiss=Btn("Скрыть",delegate{if(recovery==group){recovery=null;PaintRecovery();}},"Transparent",Muted);
        body.Children.Add(Split(T("Исчезнувшие окна   ·   "+lost.Length,14,White,true),dismiss));
        Gap(body,Wrapped(hold!=""?hold:"Можно запустить одну карточку в той же игре. Состав и сервер не восстанавливаются.",12,Muted),3);
        foreach(var item in lost){
            var name=T("@"+item.Name,13,White,true);
            if(!group.Ordinary){Gap(body,name,6);continue;}
            var retry=Btn("Повторить запуск",()=>RepeatLost(group,item),"#423669");
            retry.IsEnabled=hold=="";
            AutomationProperties.SetName(retry,"Повторить запуск только @"+item.Name);
            Gap(body,Split(name,retry),6);
        }
        Gap(recoveryRows,Framed(body,"#211E31",13,12,"#403762"),10);
    }
}
