using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

partial class Orbit {
    const string GpoPlace="1730877806";
    enum PartyRoute { Game, Leader, Invite, Gpo }
    PartyRoute partyRoute;
    string partyLeaderName="",partyLink="";
    bool partyEconomy,spaceGroup;
    double partyLinkTime;
    const int InviteTtl=900;

    static bool GuidedMember(Journey run){
        return run!=null&&run.GroupRun&&(run.Route==PartyRoute.Invite||(run.Route==PartyRoute.Leader&&run.Index>0));
    }
    static bool ValidRoster(IList<Profile> list){
        return list!=null&&list.Count>=2&&list.Count<=GroupLimit&&list.All(p=>p!=null&&Storage.Valid(p.Name)&&!String.IsNullOrEmpty(p.Key))
            &&list.Select(p=>p.Key).Distinct().Count()==list.Count
            &&list.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==list.Count;
    }
    void SetRoster(List<Profile> list){
        if(gpoGroup.Active)throw new ArgumentException("Сначала завершите текущую группу GPO.");
        if(!ValidRoster(list)||list.Any(p=>!data.Profiles.Contains(p)))throw new ArgumentException("Выберите от двух до шести разных профилей.");
        var copy=data.CopyProfiles();
        copy.FiveKeys=list.Select(p=>p.Key).ToList();
        WriteFive(copy);ClearPartySettings();
    }
    void ClearPartySettings(){
        partyBuilds.Clear();partyLink=partyLeaderName="";partyLinkTime=0;
        ForgetLobby();partyRoute=PartyRoute.Game;ResetPartyCode();gpoGroup.Clear();
    }
    static Journey BuildParty(List<Profile> list,string place,PartyRoute route,string leaderNick,string link,bool eco){
        if(!ValidRoster(list))throw new ArgumentException("Выберите от двух до шести разных профилей.");
        if(!Enum.IsDefined(typeof(PartyRoute),route))throw new ArgumentException("Проверьте режим запуска.");
        if(route==PartyRoute.Gpo&&place!=GpoPlace)throw new ArgumentException("Для кода GPO нужна Grand Piece Online.");
        if(route==PartyRoute.Leader&&(!Storage.Valid(leaderNick)||list.Skip(1).Any(x=>String.Equals(x.Name,leaderNick,StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Подтвердите настоящий ник первого игрока на странице Roblox.");
        if(route==PartyRoute.Invite){
            string verified,error;
            if(!PartyInvite.TryParse("https://www.roblox.com/"+link,place,out verified,out error)||verified!=link)
                throw new ArgumentException("Укажите действующее приглашение в приватку для этой игры.");
        }
        var run=BuildJourney(list,"",place,Social.Game,"",false);
        run.Five=run.Fast=true;run.Solo=false;run.Expected=new string[0];run.Route=route;run.GroupEco=eco;
        for(int i=0;i<list.Count;i++){
            var step=run.Steps[i];
            if(route==PartyRoute.Leader&&i>0){
                step.Page=ProfilePage(leaderNick);
                step.Help="На странице @"+leaderNick+" выберите Join. Проверьте ник участника и сервер.";
            }else if(route==PartyRoute.Invite){
                step.Page=link;
                step.Help="Проверьте игру и аккаунт. Присоединитесь к закрытому серверу через приглашение Roblox.";
            }else if(route==PartyRoute.Gpo)
                step.Help="Открывается главное меню GPO. Вход в приватку проверяется отдельно.";
            else step.Help=i==0?"Первым входит лидер.":"Ожидаем подключения к игре.";
        }
        return run;
    }
    bool ReadyForPartyStep(Journey run){
        if(Isolated||testingMode||closedApp||closingPrompt||!goodSnapshot||playerDialogOpen||plan!=run||run==null||!run.GroupRun||
           run.Session==null||run.Requested||!run.Session.CanStart(run.Index,run.Expected,stableKeys)||
           !ExactWindows(run.Expected,seen.Keys.ToArray())||!data.Profiles.Contains(run.Current.Account))return false;
        var owners=new HashSet<string>();
        foreach(string key in run.Expected){
            SiteGame site;string owner;
            if(!gameLinks.TryGetValue(key,out site)||!labels.TryGetValue(key,out owner)||site.NativeIdentity!=key||
                site.Owner!=owner||site.Place!=run.Place||!site.Evidence.ConfirmedForStatistics||!owners.Add(owner))return false;
        }
        return owners.SetEquals(run.Steps.Take(run.Index).Select(s=>s.Account.Key));
    }
    bool PartyConnectionReady(Journey run,string key){
        SiteGame site;
        return run!=null&&run.Session!=null&&run.Requested&&run.Opened!=null&&run.Opened.LaunchNumber==1&&
            run.Opened.DirectResult=="sent"&&run.Opened.WebsiteLaunch&&goodSnapshot&&CanBind(run,flight,key)&&
            flight.NativeKey==key&&gameLinks.TryGetValue(key,out site)&&site.NativeIdentity==key&&site.Place==run.Place&&
            site.Owner==run.Current.Account.Key&&site.Evidence.ConfirmedForStatistics&&ConnectionIssue(site)==""&&
            site.Since>=0&&elapsed.Elapsed.TotalSeconds-site.Since>=10&&key==LaunchFlight.Candidate(run.Expected,stableKeys);
    }
    void ForgetExpiredInvite(){
        if(partyLink!=""&&elapsed.Elapsed.TotalSeconds-partyLinkTime>=InviteTtl){partyLink="";partyLinkTime=0;if(tab==FiveTab&&plan==null)Draw();}
    }
    void StartParty(){
        if(DemoBlocked()||closedApp||PlayingBusy())return;
        ForgetExpiredInvite();
        var list=Roster(data);
        if(!LobbyReady(list))return;
        var original=partyRoute==PartyRoute.Gpo&&lobbyMode!=LobbyMode.Off?preparedNames:new LobbyNames(list);
        var run=BuildParty(list,FivePlace,partyRoute,partyLeaderName,partyLink,partyEconomy);
        UpdatePlayers();
        if(sessions.Count>0||webLife.Draining!=0){notice.Text="Завершите вход и закройте страницы сайта перед стартом.";return;}
        string why=HoldLaunch(0,false);
        if(why!=""){notice.Text=why;return;}
        string selection=String.Join(", ",list.Select(p=>"@"+original.Actual(p.Key)));
        var choice=run.GroupEco?"Экономия разрешена только для новых фоновых окон группы. Лидер защищён.":"Параметры оптимизации останутся прежними.";
        run.Spaced=spaceGroup;
        if(run.Spaced)choice+="\nМежду запусками не менее "+GroupSpacing+" с. При ошибке очередь остановится.";
        var selected=SelectedBuilds(list,partyBuilds);
        foreach(var member in list)if(selected.ContainsKey(member.Key))
            choice+="\n@"+member.Name+"   ·   Player "+selected[member.Key];
        if(run.Route==PartyRoute.Gpo&&lobbyMode!=LobbyMode.Off){
            choice+="\n\n"+LobbyTitle(lobbyMode)+"   ·   "+GpoTargetLabel()+
                ". Orbit передаст код в поля Server Code только выбранных окон и сверит ID сервера."+
                (lobbyMode==LobbyMode.Team?" Автоприём только от лидера в выбранных окнах группы.":"")+
                " При недоступном меню процесс остановится.";
            if(lobbyMode==LobbyMode.Team&&original.Recipients.Length>0){
                choice+="\n\nПриглашения от @"+original.Actual(list[0].Key)+"\n"+
                    String.Join("\n",original.Recipients.Select(e=>"@"+e.Name+"   ·   "+(!e.Enabled?"выкл":e.LocalSlot>0?"с автоприёмом":"принимает сам")))+
                    "\nПо одному приглашению до подтверждения вступления. Повтор возможен только после выхода из пати.";
            }
        }
        if(!Confirm(PlaceLabel(data,run.Place)+"   ·   "+list.Count+"\n"+selection+"\n\n"+choice+"\n\nЗапустить группу?"))return;
        // A modal dialog pumps messages. Re-evaluate the whole precondition after confirmation.
        ForgetExpiredInvite();
        UpdatePlayers();
        if(closedApp||PlayingBusy()||sessions.Count!=0||webLife.Draining!=0||
           !list.SequenceEqual(Roster(data))||!original.Same(Roster(data))||!LobbyReady(list)||
           run.Route==PartyRoute.Gpo&&lobbyMode!=LobbyMode.Off&&original!=preparedNames||run.Place!=FivePlace||run.Route!=partyRoute||
           run.Route==PartyRoute.Invite&&String.IsNullOrEmpty(partyLink)){
            notice.Text="Условия запуска изменились. Проверьте состав и настройки.";return;
        }
        why=HoldLaunch(0,false);
        if(why!=""){notice.Text=why;return;}
        try{
            run.Session=PartySession.Open(list.Count,selected);partyBuilds.Clear();
            plan=run;partyLink="";partyLinkTime=0;
            ClearPreviousMembers();gpoGroup.Start();lobbyStatus="";
            lobbyNames=run.Route==PartyRoute.Gpo?original:null;
            Navigate(FiveTab);ContinueJourney();
        }catch{
            if(plan==run)plan=null;
            ReleaseParty(run);ForgetLobby();
            Draw();throw;
        }
    }
    void ReleaseParty(Journey run){
        if(run==null||!run.GroupRun)return;
        if(run.Opened!=null)run.Opened.CancelAuto();
        if(run.Session!=null){run.Session.Dispose();run.Session=null;}
        foreach(var step in run.Steps)if(run.Route==PartyRoute.Invite)step.Page="";
    }
}
