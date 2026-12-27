using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    const string Bee="1537690962", RequestsPage="users/friends#!/friend-requests";
    enum Social { Game, Pair, Lead, Name }
    class Step {
        public Profile Account;
        public string Page,Friend,Help;
        public double StartedAt=-1;
    }
    class Journey {
        public List<Step> Steps;
        public int Index;
        public string Place;
        public Browser Opened;
        public string[] Before;
        public bool StepOpened,Five,Requested,Fast,Stopped,AutoHidden,Solo;
        public int LobbyChecks;
        public PartySession Session;
        public PartyRoute Route;
        public bool GroupRun {get{return Five&&!Solo&&Steps!=null&&Steps.Count>=2;}}
        public bool GroupEco,Spaced;
        public double LastGroupLaunch;
        public string[] Expected;
        public Step Current {get{return Steps[Index];}}
    }
    Journey plan;
    readonly HashSet<string> picked=new HashSet<string>();
    string leadKey="",quickGame="",friendName="";
    bool prepared;
    Social social;
    static string ProfilePage(string name){
        if(!Storage.Valid(name))throw new ArgumentException("Укажите ник без пароля и ссылки.");
        return "users/profile?username="+Uri.EscapeDataString(name);
    }
    static string PlaceLabel(Catalog db,string place){
        if(place==Bee)return "Bee Swarm Simulator";
        if(place==GpoPlace)return "Grand Piece Online";
        if(place=="1818")return "Crossroads";
        var g=db.Games.FirstOrDefault(x=>x.Id==place);
        return g==null?"Place "+place:g.Title;
    }
    static List<Profile> ResolveKeys(Catalog db,IEnumerable<string> keys){
        var index=db.Profiles.GroupBy(x=>x.Key).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
        return (keys??new string[0]).Distinct().Where(k=>k!=null&&index.ContainsKey(k)).Select(k=>index[k]).ToList();
    }
    static Journey BuildJourney(List<Profile> list,string lead,string place,Social mode,string nick,bool launch){
        long placeNumber;
        if(!long.TryParse(Storage.Place(place),out placeNumber)||placeNumber<=0||placeNumber.ToString()!=place)
            throw new ArgumentException("Выберите игру или вставьте ссылку на неё.");
        if(list.Count==0||list.Count>10||list.Select(x=>x.Key).Distinct().Count()!=list.Count)
            throw new ArgumentException("Выберите от одного до десяти разных аккаунтов.");
        var main=list.FirstOrDefault(x=>x.Key==lead);
        if(mode==Social.Pair&&list.Count!=2)throw new ArgumentException("Для пары отметьте ровно два аккаунта.");
        if(mode==Social.Lead&&(list.Count<2||main==null))throw new ArgumentException("Отметьте основной аккаунт и хотя бы один другой.");
        nick=(nick??"").Trim();
        if(nick.StartsWith("@"))nick=nick.Substring(1);
        if(mode==Social.Name&&(!Storage.Valid(nick)||list.Any(p=>p.Name.Equals(nick,StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Введите ник друга. Нельзя выбрать себя.");
        var journey=new Journey{Place=place,Steps=new List<Step>()};
        string game=launch?"games/start?placeId="+place:"games/"+place;
        string message="Проверьте ник и карту в Player перед продолжением.";
        foreach(var p in list.OrderBy(x=>mode==Social.Lead&&x==main?1:0)){
            var s=new Step{Account=p,Page=game,Friend="",Help=message};
            if(mode==Social.Pair||mode==Social.Lead||mode==Social.Name){
                bool receiving=mode==Social.Pair?p==list[1]:mode==Social.Lead&&p==main;
                string other=mode==Social.Pair?list.First(x=>x!=p).Name:mode==Social.Name?nick:main.Name;
                if(receiving){
                    s.Page=RequestsPage;
                    s.Friend=mode==Social.Pair?ProfilePage(other):"users/friends";
                    s.Help=mode==Social.Pair?"Проверьте заявку от @"+other+".":"Проверьте входящие заявки.";
                }else{
                    s.Friend=s.Page=ProfilePage(other);
                    s.Help="Проверьте @"+other+" и нажмите Add Friend на сайте.";
                }
            }
            journey.Steps.Add(s);
        }
        return journey;
    }
    void ShowTogether(){Navigate("Вместе");}
    void PrepareTogether(IEnumerable<string> keys){
        if(plan!=null)return;
        var chosen=ResolveKeys(data,keys);
        if(!prepared){
            quickGame=Storage.Place(data.QuickPlace??"");
            if(quickGame=="")quickGame=Bee;
            leadKey=data.MainKey??"";
            if(chosen.Count==0){
                chosen=ResolveKeys(data,data.QuickKeys);
                if(chosen.Count==0&&(data.QuickKeys==null||data.QuickKeys.Count==0)&&data.Profiles.Count<=2)chosen=data.Profiles.ToList();
            }
            prepared=true;
        }
        if(chosen.Count!=0){
            picked.Clear();
            if(chosen.Count<=10)foreach(var p in chosen)picked.Add(p.Key);
            else notice.Text="Можно отметить до 10 аккаунтов для просмотра страниц.";
        }
        picked.IntersectWith(data.Profiles.Select(x=>x.Key));
        if(!picked.Contains(leadKey))leadKey=data.Profiles.Where(p=>picked.Contains(p.Key)).Select(p=>p.Key).FirstOrDefault()??"";
    }
    List<Profile> PickedProfiles(){return data.Profiles.Where(p=>picked.Contains(p.Key)).ToList();}
    bool IsInPlan(string key){return plan!=null&&plan.Steps.Any(x=>x.Account.Key==key);}
    void RememberTogether(List<Profile> chosen,bool benchmark){
        if(chosen.Count<1||chosen.Count>10){Warn("Выберите от одного до десяти аккаунтов.");return;}
        var copy=data.CopyProfiles();
        copy.QuickPlace=quickGame;copy.QuickKeys=chosen.Select(x=>x.Key).ToList();copy.MainKey=leadKey;
        if(benchmark){copy.BenchCount=chosen.Count;copy.BenchPlace=quickGame;}
        Storage.Save(copy);
        data.QuickPlace=copy.QuickPlace;data.QuickKeys=copy.QuickKeys;data.MainKey=copy.MainKey;
        if(benchmark){data.BenchCount=chosen.Count;data.BenchPlace=quickGame;baselineMode=false;}
    }
    void PrepareBenchmark(){
        if(sampling!=null||plan!=null){Warn("Сначала завершите текущую операцию.");return;}
        var chosen=PickedProfiles();
        if(chosen.Count!=1){Warn("Для нового замера выберите один аккаунт.");return;}
        RememberTogether(chosen,true);
        testResult="Выбран сохранённый профиль. Дождитесь загрузки игры.";
        Navigate("Тест игры");
    }
    static bool SafeToPark(int playerId,int currentForegroundPid){
        return currentForegroundPid>0&&currentForegroundPid!=playerId;
    }
    void StartJourney(){
        if(DemoBlocked())return;
        if(PlayingBusy()){Warn("Завершите замер, очередь или паузу.");return;}
        var chosen=PickedProfiles();
        if(social==Social.Game){
            if(chosen.Count!=1){Warn("Для игры выберите одну карточку.");return;}
            RememberTogether(chosen,true);StartCard(chosen[0],quickGame);return;
        }
        var next=BuildJourney(chosen,leadKey,quickGame,social,friendName,false);
        if(chosen.Any(p=>sessions.ContainsKey(p.Key))){
            Warn("У одного из выбранных аккаунтов уже открыт сайт. Закройте его страницу перед запуском. Окно Player оставьте открытым.");return;
        }
        RememberTogether(chosen,false);
        plan=next;
        ContinueJourney();
        if(plan!=null&&plan.Opened==null)Draw();
    }
    bool PlayingBusy(){return LobbyBusy||sampling!=null||comparison!=null||busy||queueRunning||pausedByUser||plan!=null||LaunchBusy;}
    bool ResumeStep(Journey run){
        if(!run.Fast||!run.Stopped)return true;
        if(closingPrompt||closedApp||pausedByUser||plan!=run||LaunchBusy||playerDialogOpen)return false;
        UpdatePlayers();
        if(plan!=run||!goodSnapshot||LaunchBusy||pausedByUser||playerDialogOpen||!data.Profiles.Contains(run.Current.Account)||
            PreviousIssue(run)!=""){notice.Text="Проверьте подключения перед продолжением.";return false;}
        if(run.Requested){
            string current=LaunchFlight.Candidate(run.Before,stableKeys);
            if(run.Opened==null||!CanBind(run,flight,current)||!ServerConfirmed(current)||
                run.GroupRun&&!PartyConnectionReady(run,current)){
                notice.Text="Подключение не подтверждено. Повторный запуск заблокирован.";return false;
            }
            run.Stopped=false;
            AdvanceJourney(run,run.Opened,true);
            if(plan==run&&run.Requested)run.Stopped=true;
            return false;
        }
        if(!ExactWindows(run.Expected,stableKeys)||run.GroupRun&&!ReadyForPartyStep(run)){
            notice.Text="Состав окон изменился. Остановите очередь и проверьте Player.";return false;
        }
        // Never re-arm a WebView with a cancelled or late Play callback.
        var old=run.Opened;
        if(old!=null){
            run.Opened=null;run.StepOpened=false;
            old.CancelAuto();old.Guide("","",false,null);old.Close();
        }
        run.Stopped=false;Draw();ContinueWhenReady(run);return false;
    }
    void ContinueJourney(){
        var run=plan;
        if(run==null||closedApp||closingPrompt||pausedByUser||!ResumeStep(run))return;
        if(run.Opened!=null&&run.Opened.IsVisible){
            run.Opened.WindowState=WindowState.Normal;run.Opened.Activate();return;
        }
        if(NeedsLobbyCheck(run)||GroupDelay(run)>0){ContinueWhenReady(run);return;}
        var s=run.Current;
        if(!data.Profiles.Contains(s.Account)){EndJourney(false);Warn("Профиль недоступен. Выберите аккаунты заново.");return;}
        UpdatePlayers();
        if(plan!=run||pausedByUser||LaunchBusy)return;
        if(run.Fast&&run.Requested){
            notice.Text="Play уже отправлен. Проверьте текущее окно или остановите очередь.";return;
        }
        if(run.Fast&&run.Expected!=null&&!ExactWindows(run.Expected,stableKeys)){
            notice.Text="Изменился состав окон. Остановите очередь и проверьте Player.";return;
        }
        if(run.Fast){
            string problem=PreviousIssue(run);
            if(problem!=""){StopDirect(run,"previous",problem,false);return;}
            run.Stopped=false;queuePhase="site";
            if(!GuidedMember(run))s.Page="games/"+run.Place;
        }
        var before=goodSnapshot?stableKeys.ToArray():null;
        s.StartedAt=elapsed.Elapsed.TotalSeconds;
        if(!Open(s.Account,s.Page,run.Solo,true)){
            if(run.Fast)StopDirect(run,"open","Не удалось открыть карточку. Проверьте состояние сайта.",false);
            return;
        }
        if(!run.Five||!run.Requested)run.Before=before;
        if(run.Five&&!GuidedMember(run))s.Page="games/"+run.Place;
        run.StepOpened=true;
        var b=sessions[s.Account.Key];
        run.Opened=b;
        b.SetTestGame(run.Place);
        string prefix=(run.Index+1)+" / "+run.Steps.Count+"    ";
        if(run.Fast){FollowDirect(run,b);if(!GuidedMember(run))HideForPlay(run);}
        if(run.Five)GuideFive(run,b);else b.Guide(prefix+s.Help,s.Friend,run.Index==run.Steps.Count-1,()=>AdvanceJourney(run,b));
        b.Closed+=delegate{
            if(plan!=run||run.Opened!=b)return;
            run.Opened=null;
            if(run.Fast&&!run.Requested&&b.DirectResult==Browser.GameUnavailable){
                if(run.Solo){
                    EndJourney(false);
                    if(tab=="Вместе")Navigate("Все аккаунты");
                    notice.Text=UnavailableNotice(run.Place);
                }else StopDirect(run,Browser.GameUnavailable,UnavailableNotice(run.Place),false);
                return;
            }
            if(run.Fast)StopDirect(run,"closed","Страница закрыта. Очередь остановлена.",false);
            else notice.Text="Страница закрыта. В разделе «Вместе» можно вернуться к шагу или завершить его.";
            if(tab=="Вместе"||tab==FiveTab)Draw();
        };
        if(tab=="Вместе"||tab==FiveTab)Draw();
    }
    void AdvanceJourney(Journey run,Browser b,bool automatic=false){
        if(closingPrompt||closedApp||plan!=run||run.Stopped||run.Opened!=b||pausedByUser||b==null||!run.StepOpened||!b.IsVisible)return;
        UpdatePlayers();
        if(pausedByUser||plan!=run||run.Stopped||closingPrompt||closedApp||run.Opened!=b)return;
        if(LaunchBusy){notice.Text="Завершите проверку нового окна Player.";return;}
        string candidate=goodSnapshot?LaunchFlight.Candidate(run.Before,stableKeys):null;
        if(run.Five){
            if(run.Fast&&(PreviousIssue(run)!=""||ServerLost(candidate)||automatic&&(!ServerConfirmed(candidate)||run.Stopped))){
                StopDirect(run,"connection","Проверьте подключения. Очередь остановлена.",false);return;
            }
            if(run.GroupRun&&!PartyConnectionReady(run,candidate)){
                notice.Text="Ждём подтверждения текущего подключения. Не запускайте Player повторно.";
                return;
            }
            if(!BindFive(run,candidate,automatic))return;
            if(run.GroupRun){
                try{run.Session.Accept(candidate,stableKeys);}
                catch(InvalidOperationException failure){StopDirect(run,"changed",failure.Message,false);return;}
                RegisterGpo(run,candidate);
                RegisterMember(run,candidate);
            }
            if(automatic)detectedLabels.Add(candidate);
            if(run.Fast)run.Expected=stableKeys.ToArray();
        }
        if(pausedByUser||playerDialogOpen||plan!=run||run.Opened!=b)return;
        run.Before=null;run.StepOpened=false;run.Requested=false;run.Stopped=false;
        run.Opened=null;
        if(b!=null){b.Guide("","",false,null);b.Close();}
        if(run.Index+1==run.Steps.Count){EndJourney(true);return;}
        run.Index++;
        ContinueWhenReady(run);
        if((tab=="Вместе"||tab==FiveTab)&&run.Opened==null)Draw();
    }
    void EndJourney(bool complete){
        var run=plan;
        plan=null;WakeQueue();
        if(run!=null&&run.GroupRun&&!complete){ClearPreviousMembers();gpoGroup.Start();ForgetLobby();}
        if(complete&&run!=null&&run.GroupRun){AttachReminders(run);AttachRecovery(run);}
        ReleaseParty(run);
        if(run!=null&&run.Fast)queuePhase=complete?"complete":"cancel";
        if(run!=null&&run.Opened!=null){
            run.Opened.Guide("","",false,null);
            if(run.Fast&&run.Opened.Quiet)run.Opened.Close();
            else {if(run.Fast)run.Opened.CancelAuto();run.Opened.RevealPage();}
        }
        if(run!=null&&run.GroupRun){
            if(tab=="Вместе")Navigate(FiveTab);
            notice.Text=!complete?"Мультизапуск остановлен. Открытые игры сохранены.":run.Route==PartyRoute.Gpo?
                "Меню GPO открыты. Заполните нижнее поле «Код Сервера», нажмите вне поля и для игры выберите «Обычный».":
                "Подключено к игре   "+run.Steps.Count+". Сверьте сервер в игре.";
            if(run.AutoHidden&&WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        }else if(run!=null&&run.Solo&&complete){
            SiteGame site;
            string key=LinkedKey(run.Current.Account);
            if(run.Place==GpoPlace&&key!=null&&key==flight.Detected&&key==flight.NativeKey&&
                gameLinks.TryGetValue(key,out site)&&site.NativeIdentity==key&&site.Owner==run.Current.Account.Key&&site.Place==run.Place)
                site.SoloAccepted=true;
            if(tab=="Вместе")Navigate("Все аккаунты");
            notice.Text=ServerConfirmed(key)?(run.Place==GpoPlace?"Проверка меню доступна в разделе «Мультизапуск» → GPO.":"Player подключён к игре. Страница запуска закрыта."):"Player открыт. Проверьте загрузку игры.";
        }else if(complete){
            notice.Text="Просмотр страниц завершён. Статус заявок можно проверить на сайте Roblox.";
        }else notice.Text="Последовательный запуск остановлен. Открытые окна сохранены.";
        Draw();
        if(complete&&run!=null&&run.GroupRun&&run.Route==PartyRoute.Gpo&&lobbyMode!=LobbyMode.Off)BeginLobby();
    }
}
