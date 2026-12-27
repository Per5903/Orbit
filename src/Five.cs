using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    internal const int GroupLimit=6;
    const int LegacyRosterLimit=5;
    const string FiveTab="Мультизапуск";
    TextBlock fiveLoad;
    string FivePlace {get{string id=Storage.Place(data.FivePlace);return id==""?Bee:id;}}
    static List<string> FirstFive(Catalog db){
        return db.Profiles.Where(p=>Storage.Valid(p.Name)).GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase)
            .Select(g=>g.First().Key).Take(LegacyRosterLimit).ToList();
    }
    static List<Profile> Roster(Catalog db){
        // A missing list may inherit the original five slots. Only a saved selection
        // can fill the sixth, and an explicitly cleared list always stays empty.
        var keys=db.FiveKeys??(db.Profiles.Count<=LegacyRosterLimit?db.Profiles.Select(x=>x.Key).ToList():db.QuickKeys);
        int limit=db.FiveKeys==null?LegacyRosterLimit:GroupLimit;
        return ResolveKeys(db,keys).Where(p=>Storage.Valid(p.Name))
            .GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(limit).ToList();
    }
    string LinkedKey(Profile p){
        return labels.Where(x=>x.Value==p.Key&&seen.ContainsKey(x.Key)&&LaunchFlight.Strong(x.Key)).Select(x=>x.Key).FirstOrDefault();
    }
    int ConnectedCount(){return Roster(data).Count(p=>ServerConfirmed(LinkedKey(p)));}
    int FiveBound(){return Roster(data).Count(p=>LinkedKey(p)!=null);}
    void WriteFive(Catalog next){
        Storage.Save(next);
        data.FiveKeys=next.FiveKeys;data.FivePlace=next.FivePlace;data.Profiles=next.Profiles;
    }
    static Catalog WithFive(Catalog db,string name,out Profile selected){
        var roster=Roster(db);
        var nick=Storage.NickOnly(name);
        if(nick==""||Storage.Sensitive(name))throw new ArgumentException("Введите только ник, без пароля и ссылок.");
        if(roster.Count>=GroupLimit)throw new ArgumentException("Все места в группе уже заняты.");
        if(roster.Any(x=>String.Equals(x.Name,nick,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Этот профиль уже выбран.");
        var copy=db.CopyProfiles();
        selected=copy.Profiles.FirstOrDefault(x=>String.Equals(x.Name,nick,StringComparison.OrdinalIgnoreCase));
        if(selected==null){selected=new Profile{Name=nick,SharedSite=db.SharedForNew};copy.Profiles.Add(selected);}
        var chosenKey=selected.Key;
        if(copy.Profiles.Count(x=>x.Key==chosenKey)!=1)throw new ArgumentException("Проверьте карточку в разделе «Аккаунты».");
        roster.Add(selected);copy.FiveKeys=roster.Select(x=>x.Key).ToList();
        return copy;
    }
    void AddFive(Window owner){
        if(Roster(data).Count>=GroupLimit||LobbyBusy||gpoGroup.Active||plan!=null||sampling!=null||comparison!=null)return;
        var f=new Form(owner,"Добавить профиль","Введите ник своего аккаунта или выберите сохранённый. Вход выполняется отдельно на сайте Roblox.");
        var name=f.Input("Ник Roblox","",21);
        PreventSecretPaste(f,name,true);
        var remaining=data.Profiles.Except(Roster(data)).ToList();
        var choices=new StackPanel();f.Body.Children.Add(choices);
        Action refresh=delegate{
            choices.Children.Clear();
            foreach(var p in remaining.Where(x=>x.Name.IndexOf(name.Text.Trim().TrimStart('@'),StringComparison.OrdinalIgnoreCase)>=0).Take(GroupLimit)){
                var button=Btn("@"+p.Name,delegate{name.Text=p.Name;});
                Gap(choices,button,6);
            }
        };
        name.TextChanged+=delegate{refresh();};refresh();
        Profile profile=null;
        if(!f.Run(delegate{
            try{
                var copy=WithFive(data,name.Text,out profile);
                if(sessions.ContainsKey(profile.Key)||LinkedKey(profile)!=null&&plan!=null){f.Warn("У этого профиля уже открыт сайт или Player.");return false;}
                WriteFive(copy);return true;
            }catch(ArgumentException e){f.Warn(e.Message);return false;}
        },"Добавить"))return;
        ClearPartySettings();notice.Text="Карточка добавлена в группу.";
        Draw();RefreshFive();
    }
    void RemoveFive(Profile p){
        if(plan!=null||sampling!=null||comparison!=null)return;
        var next=data.CopyProfiles();
        next.FiveKeys=Roster(data).Where(x=>x!=p).Select(x=>x.Key).ToList();
        WriteFive(next);ClearPartySettings();Draw();notice.Text="Профиль убран из группы. Карточка и вход на сайте сохранены.";
    }
    void FiveGame(){
        if(plan!=null||sampling!=null||comparison!=null)return;
        var f=new Form(this,"Игра для группы","Укажите Place ID или ссылку на игру. Уже открытые окна не перейдут в другую игру.");
        var field=f.Input("Ссылка или Place ID",FivePlace,512);GameButtons(f,field);
        if(f.Run(delegate{
            if(Storage.PrivateRoute(field.Text)){f.Warn("Для приглашения выберите «Приватка», чтобы не потерять код сервера.");return false;}
            string id=Storage.Place(field.Text);
            if(id==""){f.Warn("Проверьте ссылку на игру.");return false;}
            var next=data.CopyProfiles();next.FivePlace=id;WriteFive(next);ClearPartySettings();return true;
        },"Выбрать"))Draw();
    }
    void GuideFive(Journey run,Browser b){
        if(plan!=run||!run.Five||run.Opened!=b)return;
        string help="Проверьте вход @"+run.Current.Account.Name+" на сайте. При необходимости завершите проверку Roblox.";
        if(GuidedMember(run))help=run.Current.Help;
        b.Guide(help,"",true,()=>AdvanceJourney(run,b));
        b.FiveGuide(null);
    }
    static bool CanBind(Journey run,LaunchFlight current,string candidate){
        return run!=null&&run.Five&&run.Requested&&!current.Pending&&LaunchFlight.Strong(candidate)&&
            current.Detected==candidate&&current.Owner==run.Current.Account.Key&&current.Before!=null&&run.Before!=null&&
            new HashSet<string>(current.Before).SetEquals(run.Before);
    }
    bool BindFive(Journey run,string key,bool automatic=false){
        if(!CanBind(run,flight,key)||!seen.ContainsKey(key)||labels.ContainsKey(key)&&labels[key]!=run.Current.Account.Key||
            LinkedKey(run.Current.Account)!=null&&LinkedKey(run.Current.Account)!=key){
            if(!automatic&&run.Opened!=null)run.Opened.Warn("Новый Player для этой карточки пока не подтверждён. Дождитесь карты после Play. Если окно уже было открыто, остановите очередь и подпишите его в разделе «Клиенты».");
            return false;
        }
        labels[key]=run.Current.Account.Key;
        return true;
    }
    static int DefaultFocusBudget(int logical,int count){
        if(logical<8||logical>64||count<3)return 0;
        return Math.Max(2,Math.Min(6,logical/6));
    }
    void RefreshFive(){
        ForgetExpiredInvite();
        RefreshSingleMenu();
        detectedLabels.RemoveWhere(k=>!seen.ContainsKey(k)||!labels.ContainsKey(k));
        if(tab==FiveTab&&fiveLoad!=null&&(WindowState!=WindowState.Minimized||testingMode)){
            RefreshFiveCards();
            fiveLoad.Text="Весь ПК   "+(meter.SystemFresh?meter.Cpu.ToString("0")+"% CPU":"…")+
                "      /      Player   "+(meter.PlayerCpuReady?meter.PlayerCpu.ToString("0.0")+"% CPU":"…")+
                "      /      Частная ОЗУ   "+(resources!=null&&resources.Complete?ShortGB(resources.Game.Private):"…")+
                "      /      Свободно   "+(meter.SystemFresh?GB(meter.FreeMB):"…")+
                (String.IsNullOrEmpty(data.Extras)?"":"\n"+meter.ExtrasText())+CapacityText()+LatestLaunchTimes();
        }
    }
}
