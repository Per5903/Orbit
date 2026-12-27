using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

partial class Orbit {
    sealed class SiteGame {
        public readonly PlayerEvidence Evidence;
        public readonly string Place,Owner;
        public string NativeIdentity="";
        public readonly ConnectionClock Counter=new ConnectionClock();
        public double Checked=-100,Since=-1;
        public LaunchTimes Timing;
        public bool Announced,SoloAccepted;
        public SiteGame(string key,string place,string owner="",PlayerEvidence sample=null){
            Owner=owner;
            Evidence=sample??new PlayerEvidence(key,place);Place=place;
        }
    }
    readonly Dictionary<string,SiteGame> gameLinks=new Dictionary<string,SiteGame>();
    string queuePhase="idle";
    bool ServerConfirmed(string key){
        SiteGame g;
        return key!=null&&seen.ContainsKey(key)&&gameLinks.TryGetValue(key,out g)&&g.Evidence.Connected;
    }
    bool ServerLost(string key){
        SiteGame g;
        return key!=null&&gameLinks.TryGetValue(key,out g)&&(g.Evidence.Lost||g.Evidence.RateLimited);
    }
    string ConnectionIssue(SiteGame g){
        if(g==null)return "Не удалось связать Player с этим запуском.";
        if(g.Evidence.RateLimited)return LimitHint;
        if(g.Evidence.Duplicate)return "Roblox отключил предыдущий вход в этот аккаунт. Проверьте, что профили разные.";
        if(g.Evidence.Lost)return "Player потерял соединение с игрой. Проверьте окно клиента.";
        if(g.Evidence.Uncertain)return "Не удалось однозначно определить подключение. Проверьте игру в Player.";
        return "";
    }
    string PreviousIssue(Journey run){
        if(run==null||!run.Fast||run.Expected==null)return "";
        foreach(string key in run.Expected){
            SiteGame g;
            if(!seen.ContainsKey(key))return "Один из предыдущих Player закрылся.";
            if(!gameLinks.TryGetValue(key,out g))return "Не удалось подтвердить предыдущий Player. Проверьте подключения.";
            string why=ConnectionIssue(g);
            if(why!="")return why;
            if(!g.Evidence.Connected)return "Проверяем предыдущее подключение.";
        }
        return "";
    }
    void UpdateConnections(){
        if(testingMode||closedApp)return;
        double now=elapsed.Elapsed.TotalSeconds;
        if(goodSnapshot)foreach(var key in gameLinks.Keys.Where(k=>!seen.ContainsKey(k)).ToArray())gameLinks.Remove(key);
        if(plan!=null&&plan.Five&&plan.Requested&&plan.Opened!=null&&
           flight.Owner==plan.Current.Account.Key&&LaunchFlight.Strong(flight.Detected)&&
           flight.NativeKey==flight.Detected&&seen.ContainsKey(flight.Detected)&&!gameLinks.ContainsKey(flight.Detected)){
            gameLinks.Add(flight.Detected,new SiteGame(flight.Detected,plan.Place,flight.Owner){
                NativeIdentity=flight.NativeKey,
                Timing=flight.SeenAt>=flight.Started?new LaunchTimes(plan.Current.StartedAt,flight.Started,flight.SeenAt):null
            });
        }
        foreach(var entry in gameLinks){
            var g=entry.Value;
            if(!seen.ContainsKey(entry.Key)){
                g.Counter.Pause();g.Since=-1;continue;
            }
            if(now-g.Checked<1.25)continue;
            g.Checked=now;
            g.Evidence.Poll();
            RecordConnection(g,now);
            if(g.Evidence.Connected){
                if(g.Since<0)g.Since=now;
                if(goodSnapshot&&g.Timing!=null&&g.Timing.Connected<0&&g.Evidence.ConfirmedForStatistics&&ConnectionIssue(g)==""){
                    g.Timing.Observe(now,false);Log(g.Timing.Describe());
                }
            }else{
                g.Since=-1;
                if(!g.Announced&&ConnectionIssue(g)!=""){
                    g.Announced=true;
                    string msg=ConnectionIssue(g);
                    Log(msg);notice.Text=msg;
                    if(sampling!=null&&ServerLost(entry.Key))StopTest("Соединение с игрой прервано. Замер остановлен.");
                    if(g.Evidence.RateLimited&&!pausedByUser)RateLimited();
                }
            }
        }
        CheckpointUsage(now);
    }
    void StopDirect(Journey run,string code,string reason,bool reveal){
        if(closedApp||plan!=run)return;
        queuePhase=code;
        run.Stopped=true;
        if(run.Opened!=null){
            run.Opened.CancelAuto();
            if(reveal)run.Opened.RevealPage();
        }
        if(WindowState==WindowState.Minimized&&run.AutoHidden){run.AutoHidden=false;WindowState=WindowState.Normal;}
        notice.Text=reason;
        if(tab==FiveTab||tab=="Вместе")Draw();else RefreshFive();
    }
    void HideForPlay(Journey run){
        if(testingMode||closedApp||!data.HideDuringPlay||!run.Fast||run.AutoHidden||WindowState==WindowState.Minimized)return;
        run.AutoHidden=true;
        WindowState=WindowState.Minimized;
    }
}
