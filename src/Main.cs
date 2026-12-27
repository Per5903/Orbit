using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

partial class Orbit : Ui {
    Catalog data;
    Dictionary<string,Browser> sessions=new Dictionary<string,Browser>();
    HashSet<string> marked=new HashSet<string>();
    StackPanel side=new StackPanel(), cards=new StackPanel();
    TextBox search=Field("");
    TextBlock title=T("",28,White,true),sub=T("",13,Muted),notice=T("",13,Muted),live=T("",13,Mint,true);
    Button add,launch;
    DockPanel tools=new DockPanel();
    readonly Border accountSelection=new Border{Visibility=Visibility.Collapsed,Margin=new Thickness(0,0,0,12)};
    ScrollViewer scroll;
    string tab="Все аккаунты",group=null,last="";
    int filter;
    Border searchFrame;
    TextBlock watermark;
    void AttachSearch(FrameworkElement actions){
        DockPanel.SetDock(actions,Dock.Right);
        tools.Children.Insert(0,actions);
        if(!tools.Children.Contains(searchFrame))tools.Children.Add(searchFrame);
    }
    void InitSearch(){
        var inside=new DockPanel();
        var lens=Icon("\uE721",14,Muted);lens.Margin=new Thickness(9,0,0,0);Put(inside,lens,Dock.Left);
        var fieldArea=new Grid();
        search.BorderThickness=new Thickness(0);search.Background=B("Transparent");
        watermark=T("Найти аккаунт",13,Muted);watermark.Margin=new Thickness(11,0,0,0);watermark.IsHitTestVisible=false;
        search.SizeChanged+=delegate{RefreshWatermark();};
        fieldArea.Children.Add(search);fieldArea.Children.Add(watermark);inside.Children.Add(fieldArea);
        searchFrame=Framed(inside,PanelBg,0,8);
        search.GotKeyboardFocus+=delegate{searchFrame.BorderBrush=B("#8974FF");};
        search.LostKeyboardFocus+=delegate{searchFrame.BorderBrush=B("#2A2B35");};
    }
    DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    bool busy;
    int page;
    const int pageSize=50;
    List<string> history=new List<string>();
    Dictionary<string,int> seen=new Dictionary<string,int>();
    void Log(string message){
        history.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"    "+message);
        if(history.Count>80)history.RemoveAt(80);
    }
    Dictionary<string,string> labels=new Dictionary<string,string>();

    public Orbit(Catalog catalog){
        meter.MayEconomize=MayManage;
        data=catalog;Title="Orbit   •   Roblox Account Manager"; Width=1210;Height=812;MinWidth=980;MinHeight=610;
        if(testingMode&&!Demo){ShowActivated=false;ShowInTaskbar=false;}
        if(Demo){ShowActivated=false;Title="Orbit   ·   Демо без входа";LoadArtSamples();}
        var root=new DockPanel{Background=B(Bg)};Content=root;AdaptWorkArea(root);
        Put(root,BuildSidebar(),Dock.Left);
        var main=new DockPanel{Margin=new Thickness(25,17,21,14)};root.Children.Add(main);
        launch=LabelButton("\uE710","Окно Player",Launch,"#322949","#D4C9FF");
        launch.ToolTip="Открыть Player отдельно от профилей Orbit";
        windowActions=Row(IconButton("\uE80A","Расположить окна",LayoutDialog,Line,White),launch);
        AttachWarning(main);AttachLoginPause(main);AttachFlight(main);
        webLife.Changed+=WakeQueue;
        add=Btn("＋  Аккаунт",Add,"#7057EE");
        views=Row();

        var head=Split(Col(title,sub),Row(views,windowActions,add));head.Margin=new Thickness(0,0,0,14);Put(main,head,Dock.Top);
        Put(main,tabsFrame,Dock.Top);
        tools.Margin=new Thickness(0,0,0,16);Put(main,tools,Dock.Top);
        Put(main,accountSelection,Dock.Top);
        InitSearch();search.TextChanged+=delegate{watermark.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;page=0;scroll.ScrollToTop();Draw();};search.ToolTip="Поиск по нику, группе или заметке   •   Ctrl + F";
        notice.Margin=new Thickness(0,9,0,0);notice.Visibility=Visibility.Collapsed;
        notice.TextWrapping=TextWrapping.Wrap;notice.MaxHeight=60;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(notice,System.Windows.Automation.AutomationLiveSetting.Polite);
        notice.SetBinding(ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=notice});
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock)).AddValueChanged(notice,delegate{notice.Visibility=String.IsNullOrEmpty(notice.Text)?Visibility.Collapsed:Visibility.Visible;
            if(notice.IsVisible&&System.Windows.Automation.Peers.AutomationPeer.ListenerExists(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged)){
                var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(notice);
                if(peer!=null)peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
            }
        });
        Put(main,notice,Dock.Bottom);
        scroll=new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};main.Children.Add(scroll);scroll.SizeChanged+=delegate{ResizeTiles();ResizePlayView();};
        StateChanged+=delegate{ViewStateChanged();};
        BeginPlayWatch();timer.Tick+=delegate{UpdatePlayers();};timer.Start();
        Closing+=(s,e)=>{
            if(testingMode)return;
            if(deletingShared){e.Cancel=true;notice.Text="Завершается операция с профилем.";return;}
            if(closingPrompt){e.Cancel=true;return;}
            closingPrompt=true;StopLobby();
            if(plan!=null&&plan.Fast){
                plan.Stopped=true;
                if(plan.Opened!=null)plan.Opened.CancelAuto();
                WakeQueue();
            }
            try{
            if((LobbyBusy||sampling!=null||queueRunning||busy||plan!=null||sessions.Count>0)&&!Confirm("Закрыть Orbit и страницы сайта? Замер и очереди остановятся. Окна Player останутся открыты.")){e.Cancel=true;return;}
            try{if(usageChanged){Save();usageChanged=false;}Storage.FlushUsage();}catch{try{Save();}catch{if(!Confirm("Не удалось сохранить статистику профилей. Выйти?")){e.Cancel=true;return;}}}
            if(comparison!=null)StopComparison("Сравнение остановлено перед выходом.");
            if(!RestorePlayerSizes()&&!Confirm("Не удалось вернуть размер Player. Выйти? Чтобы повторить, выберите «Нет», верните Player в обычное окно и закройте Orbit снова.")){e.Cancel=true;return;}
            timer.Stop();focusWatch.Stop();
            for(int attempt=0;attempt<3&&!meter.Restore();attempt++)Thread.Sleep(60);
            if(meter.HasAdjustments&&!Confirm("Windows пока не восстановила часть параметров Player. Выйти с оставшимися ограничениями до перезапуска клиента? При выборе «Нет» Orbit повторит попытку.")){
                e.Cancel=true;playMode=false;primaryKey="";playBudget=0;policy.Reset();restorePending=true;
                timer.Start();Draw();notice.Text="Повторяем восстановление параметров Player.";
            }
            }finally{
                if(e.Cancel){
                    closingPrompt=false;
                    if(plan!=null&&plan.Fast){Draw();notice.Text="Запуск приостановлен. Для повторной проверки нажмите «Продолжить».";}
                }
            }
        };
        Closed+=delegate{timer.Stop();ReleaseParty(plan);StopPlayWatch();if(skins!=null)skins.Dispose();if(mini!=null)mini.Close();meter.Restore();foreach(var b in sessions.Values.ToArray())b.Close();webLife.Dispose();WakeQueue();};
        PreviewKeyDown+=(s,e)=>{if(Headless||Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.F){if(!tools.Children.Contains(searchFrame))Navigate("Все аккаунты");if(tools.Children.Contains(searchFrame)){search.Focus();search.SelectAll();}e.Handled=true;}
            if(e.Key==Key.M){MiniMonitor();e.Handled=true;}
            if(e.Key==Key.J){ShowTogether();e.Handled=true;}
            if(e.Key==Key.Z&&tab==FarmTab&&!search.IsKeyboardFocusWithin&&lastFarmChange!=null){try{UndoFarm();}catch(Exception ex){Warn(ex.Message);}e.Handled=true;}
            if(e.Key==Key.D1||e.Key==Key.D2||e.Key==Key.D3||e.Key==Key.D4){Navigate(new[]{"Все аккаунты","В игре","Нагрузка","История"}[(int)e.Key-(int)Key.D1]);e.Handled=true;}};
        UpdatePlayers();Navigate(tab);
    }
    void Save(){Storage.Save(data);}
    void UpdatePlayers(){
        using(var batch=Players.Capture(testingMode)){
        var wins=batch.Windows;
        if(restorePending&&meter.Restore()){restorePending=false;notice.Text="Все изменения Orbit сняты.";}
        CheckDialogs(wins);
        seen=wins.ToDictionary(WindowKey,p=>p.Id);
        UpdateFlight(batch);
        bool reliable=goodSnapshot;
        live.Text=reliable?"●   Окон Player   "+wins.Length:"Обновляем список окон Player";
        // Keep only current observations in seen. A prior complete sample can
        // supply event deltas, never a launch candidate or a control grant.
        windowHistory.Observe(reliable,seen,labels,delegate(int pid,string owner){
            var account=owner==null?null:data.Profiles.FirstOrDefault(x=>x.Key==owner);
            string msg="Окно исчезло   /   PID "+pid+(account==null?"":"   /   @"+account.Name);
            Log(msg);notice.Text=msg;
        },pid=>Log("Обнаружено окно   /   PID "+pid));
        if(reliable)PruneGpo();
        if(LobbyBusy&&(!reliable||batch.WithoutWindow.Length!=0))StopLobby();
        meter.SharedCpu=data.SharedCpu;
        UpdateConnections();UpdateReminders();CheckLobbyState();RefreshManagedPlayers();CheckPartySavings(wins,reliable);
        if(reliable)AutoFocusPlayer(wins);
        var choices=Decisions(wins,reliable);
        TrialPolicy(batch,ref choices);
        ApplyPlayerProtection(choices);
        bool softTrial=comparison!=null&&comparison.Phase==2;
        bool canTune=(comparison==null||softTrial)&&reliable&&!restorePending&&!testingMode;
        meter.UseQuietTimers=data.QuietBackgroundTimers&&canTune;
        meter.PreferEfficient=AllowEfficient(choices,data.EfficientBackground&&canTune&&
            (softTrial||(!playMode?PartySavings||data.Eco&&data.SharedCpu==0:playBudget==0)));
        meter.Update(wins,false,data.Extras,choices,testingMode,batch.Complete);
        UpdateLaunchMeasurements();UpdateResources(batch);UpdateRecovery();RecordTrial(batch);Pulse();ServiceRelief(wins,choices);
        if(WindowState!=WindowState.Minimized){
        RefreshMeter();
        if(tab=="В игре"||tab==FiveTab||tab==FarmTab)RefreshPlayView(wins);else playReadings.Clear();
        RefreshPlayText();
        RefreshSidebarMeter();RefreshFarm();
        RefreshOverview();
        }
        TickGame(wins);
        if(sampling==null||testMeter==null)RefreshGameGpu();
        string now=(reliable?"":"?")+String.Join(",",seen.Keys);
        if(now!=last&&IsLoaded)Draw();last=now;
        RefreshFive();CheckHiddenView();
        }
    }
    void Navigate(string name,string category=null){
        if(name=="Вместе"&&category==null)PrepareTogether(marked);
        page=0;filter=0;farmFilter=0;group=category;tab=group==null?name:"Группа";marked.Clear();scroll.ScrollToTop();
        if(search.Text.Length>0)search.Clear();else Draw();
    }
    IEnumerable<Profile> VisibleProfiles(){
        string q=search.Text.Trim();
        var items=data.Profiles.Where(p=>filter==0||filter==1&&sessions.ContainsKey(p.Key)||filter==2&&labels.ContainsValue(p.Key)||filter==3&&p.Used==default(DateTime)).Where(p=>(group==null||String.Equals(group,p.Group,StringComparison.OrdinalIgnoreCase))&&(tab!="Избранное"||p.Star)&&(p.Name+" "+p.Group+" "+p.Note).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
        if(data.SortNames)return items.OrderBy(p=>p.Name,StringComparer.OrdinalIgnoreCase);
        return items.OrderByDescending(p=>p.Star).ThenByDescending(p=>p.Used).ThenBy(p=>p.Name);
    }
    void Empty(string text,string hint,string label,Action action){
        var box=Col(T(text,21,White,true),T(hint,14,Muted),Btn(label,action,"#7057EE"));
        foreach(FrameworkElement el in box.Children)el.HorizontalAlignment=HorizontalAlignment.Center;
        box.Children[2].SetValue(MarginProperty,new Thickness(0,18,0,0));
        Gap(cards,Box(box,PanelBg,42),10);
    }
    bool deferredView;
    void Draw(){
        idleRepaint=null;
        if(WindowState==WindowState.Minimized&&IsLoaded){deferredView=true;return;}
        BeginSkinView();
        bool reuseSearch=tools.Children.Contains(searchFrame)&&(tab=="Все аккаунты"||tab=="Избранное"||tab=="Группа"||tab==FarmTab);
        accountSelection.Child=null;accountSelection.Visibility=Visibility.Collapsed;sub.Visibility=Visibility.Visible;
        Sidebar();ClearPage(reuseSearch);SectionTabs();RefreshWatermark();
        title.Text=group==null?tab:GroupLabel(group);title.ToolTip=title.Text;
        tileGrid=null;views.Visibility=Visibility.Collapsed;add.Visibility=Visibility.Collapsed;
        if(tab=="Обзор"){Overview();return;}
        if(tab==FarmTab){FarmPage();return;}
        if(tab=="Группы"){GroupsPage();return;}
        if(tab==FiveTab){FivePage();return;}
        if(tab=="Вместе"){TogetherPage();return;}
        if(tab=="В игре"){PlayView();return;}
        if(tab=="История"){HistoryPage();return;}
        if(tab=="Тест игры"){TestPage();return;}
        if(tab=="Нагрузка"){ShowStats();return;}
        if(tab=="Клиенты"){Clients();return;}
        add.Content=tab=="Игры"?"＋  Игра":"＋  Аккаунт";add.Visibility=Visibility.Visible;
        if(tab=="Игры"){Games();return;}
        if(tab=="Все аккаунты")title.Text="Аккаунты";
        if(tab=="Все аккаунты"&&data.Profiles.Count==0&&search.Text.Length==0){Welcome();return;}
        views.Visibility=Visibility.Visible;BuildViews();
        var rows=VisibleProfiles().ToList();
        marked.IntersectWith(rows.Select(p=>p.Key));
        sub.Text=rows.Count==data.Profiles.Count?"":"Показано "+rows.Count+" из "+data.Profiles.Count;
        if(sessions.Count>0)sub.Text+=(sub.Text==""?"":"    ·    ")+"Открыто на сайте "+sessions.Count;
        if(sub.Text=="")sub.Visibility=Visibility.Collapsed;
        var statusFilter=Btn(new[]{"Все статусы","Сайт открыт","С окном","Новые"}[filter]+"  ⌄",delegate{
            var f=new Form(this,"Фильтр аккаунтов","Выберите состояние профиля");
            var list=new[]{"Все статусы","Сайт открыт","Привязано окно Player","Ещё не открывали"};
            for(int i=0;i<list.Length;i++){
                int k=i;Gap(f.Body,Btn(list[i],delegate{filter=k;page=0;f.Close();scroll.ScrollToTop();Draw();},k==filter?"#483A70":Line),7);
            }f.ShowDialog();
        });
        var sort=IconButton("\uE8CB",data.SortNames?"По алфавиту. Нажмите для сортировки по активности.":"По активности. Нажмите для сортировки по алфавиту.",delegate{data.SortNames=!data.SortNames;Save();Draw();},Line,data.SortNames?Mint:White);
        var choose=Btn(marked.Count==rows.Count&&rows.Count>0?"Снять выбор":"Выбрать все",delegate{
            if(marked.Count==rows.Count)marked.Clear();else foreach(var p in rows)marked.Add(p.Key);Draw();
        });
        choose.IsEnabled=rows.Count>0;
        var actions=Row(statusFilter,sort,choose);
        if(marked.Count>0){
            var cancel=IconButton("\uE8BB","Снять выбор",()=>{marked.Clear();Draw();},"Transparent","#DDD6F2",13);
            var info=Row(cancel,T("Выбрано   "+marked.Count,13,"#ECE7FF",true));
            var together=LabelButton("\uE902","Вместе",ShowTogether,"Transparent","#DBD1FF");
            together.ToolTip="Игра и друзья   ·   Ctrl + J";
            var batch=Btn("Действия",Batch,"#4A4072");
            var commands=Row(together,batch);
            if(marked.Count>=2&&marked.Count<=GroupLimit){
                var multi=LabelButton("\uE8B1","Мультизапуск",delegate{
                    if(PlayingBusy()){notice.Text="Завершите текущую операцию.";return;}
                    var list=data.Profiles.Where(p=>marked.Contains(p.Key)).ToList();
                    if(!ValidRoster(list))return;
                    SetRoster(list);Navigate(FiveTab);
                },"#6952DF");
                multi.IsEnabled=!gpoGroup.Active;
                multi.ToolTip="Перейти к составу группы. Запуск после подтверждения.";
                multi.Margin=new Thickness(8,0,0,0);commands.Children.Add(multi);
            }
            accountSelection.Child=Framed(Split(info,commands),"#211E32",6,10,"#3E3658");
            accountSelection.Visibility=Visibility.Visible;
        }
        actions.Margin=new Thickness(10,0,0,0);AttachSearch(actions);
        if(rows.Count==0){
            if(data.Profiles.Count==0)Empty("Добавьте первый аккаунт","Введите ник и войдите на сайте Roblox в отдельном окне.","＋  Добавить аккаунт",Add);
            else Empty("Нет подходящих аккаунтов","Сбросьте фильтр или выберите другую группу.","Все аккаунты",()=>Navigate("Все аккаунты"));return;
        }
        int pages=(rows.Count+pageSize-1)/pageSize;
        page=Math.Max(0,Math.Min(page,pages-1));
        if(pages>1){
            var pager=Row(Btn("←",delegate{page=Math.Max(0,page-1);scroll.ScrollToTop();Draw();}),T((page+1)+" / "+pages,13,Muted),Btn("→",delegate{page=Math.Min(pages-1,page+1);scroll.ScrollToTop();Draw();}));
            Gap(cards,pager,0,10);
        }
        if(data.ViewMode==0){
            tileGrid=new System.Windows.Controls.Primitives.UniformGrid{Margin=new Thickness(-6,-6,-6,0)};
            foreach(var p in rows.Skip(page*pageSize).Take(pageSize))tileGrid.Children.Add(AccountCard(p));
            ResizeTiles();
            cards.Children.Add(tileGrid);
        }else foreach(var p in rows.Skip(page*pageSize).Take(pageSize))ProfileRow(p);
    }
    void ProfileRow(Profile p){
        bool compact=data.ViewMode==2;
        var check=Mark(p,marked.Contains(p.Key));
        var avatar=Avatar(p,compact?30:44);
        var left=Row(check,avatar);
        left.Margin=new Thickness(0,0,14,0);
        string linked=goodSnapshot?LinkedKey(p):null;
        bool hasPlayer=linked!=null;
        var star=AccountStar(p);
        var open=LabelButton("\uE774",sessions.ContainsKey(p.Key)?"К сайту":p.Used==default(DateTime)?"Войти":"Сайт",()=>Open(p,p.Used==default(DateTime)?"login":"home"),Line);
        var action=hasPlayer?LabelButton("\uE7F4","На экран",()=>FocusProfile(p,linked),"#1D433D",Mint):
            LabelButton("\uE768","Играть",()=>Play(p),"#483978",White);
        action.IsEnabled=goodSnapshot;
        action.ToolTip=hasPlayer?"Развернуть привязанный Player":"Открыть в Player   ·   "+PlaceLabel(data,DefaultCardPlace(data,p));
        var edit=IconButton("\uE712","Настройки @"+p.Name,()=>Edit(p),"Transparent",Muted,15);
        var right=hasPlayer||!goodSnapshot?Row(star,open,action,edit):Row(star,open,action,ChooseCardPlace(p),edit);
        string desc=(p.Group==""?"Без группы":p.Group)+(p.Note==""?"":"   /   "+p.Note.Replace("\r"," ").Replace("\n"," "));
        var name=T("@"+p.Name,15,sessions.ContainsKey(p.Key)||hasPlayer?Mint:White,true);name.ToolTip=name.Text;
        var info=compact?Col(name):Col(name,T(desc,13,Muted));
        info.ToolTip=desc+"\n"+(p.Used==default(DateTime)?"Сайт ещё не открывали":"Последнее открытие сайта   "+p.Used.ToLocalTime().ToString("g"));
        var row=Split(info,right);DockPanel.SetDock(left,Dock.Left);row.Children.Insert(0,left);
        Gap(cards,Box(row,marked.Contains(p.Key)?"#28253F":PanelBg,compact?6:14),0,compact?4:9);
    }
    static string WindowKey(Process p){
        return LoadMeter.Key(p);
    }
    void Assign(Process p){
        string key=WindowKey(p);
        if(LobbyBusy||gpoGroup.Active){notice.Text="Завершите группу GPO перед изменением подписей.";return;}
        var f=new Form(this,"Подпись окна "+p.Id,"Выберите ник вручную для быстрого переключения. Привязка не меняет вход в Roblox и действует до закрытия окна.");
        var filter=f.Input("Поиск по нику","",20);
        var choices=new StackPanel();f.Body.Children.Add(choices);
        Action refresh=delegate{
            choices.Children.Clear();
            foreach(var a in data.Profiles.Where(x=>x.Name.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0).Take(20))
                Gap(choices,Btn("@"+a.Name,delegate{
                    if(p.HasExited){f.Warn("Окно закрыто.");f.Close();return;}
                    foreach(var id in labels.Where(x=>x.Value==a.Key).Select(x=>x.Key).ToArray())labels.Remove(id);
                    labels[key]=a.Key;detectedLabels.Remove(key);f.Close();Draw();
                }),5);
        };
        filter.TextChanged+=delegate{refresh();};refresh();
        Gap(f.Body,Btn("Снять подпись",delegate{labels.Remove(key);f.Close();Draw();}),10);
        f.ShowDialog();
    }
    void Add(){
        if(tab!="Игры"){Edit(null);return;}
        var f=new Form(this,"Добавить игру","Сохранится только числовой Place ID. Ссылки на приватные серверы не поддерживаются.");
        var titleField=f.Input("Название","",60);var id=f.Input("Ссылка или Place ID","",512);
        if(f.Run(delegate{
            string value=Storage.Place(id.Text);
            if(value==""||titleField.Text.Trim()==""){f.Warn("Укажите название и правильный Place ID.");return false;}
            if(data.Games.Any(g=>g.Id==value)){f.Warn("Эта игра уже добавлена.");return false;}
            if(Storage.Sensitive(titleField.Text)){f.Warn("Не сохраняйте пароли и данные для входа.");return false;}
            var next=data.CopyProfiles();next.Games=new List<Game>(data.Games){new Game{Title=titleField.Text.Trim(),Id=value}};
            Storage.Save(next);data.Games=next.Games;return true;
        }))Draw();
    }
    void Edit(Profile current){
        var p=current??new Profile{Group=group??"",Star=tab=="Избранное",SharedSite=data.SharedForNew};
        var f=new Form(this,current==null?"Добавить аккаунт":"Настройки аккаунта","Ник служит подписью. Вход выполняется вручную на roblox.com. Не вводите здесь пароли или cookie.");
        var name=f.Input("Ник Roblox",p.Name,20);
        var category=f.Input("Группа",p.Group,40);
        var place=f.Input("Игра по умолчанию  ·  ссылка или Place ID",p.Place,512);
        var note=f.Input("Заметка",p.Note,400,72);
        PreventSecretPaste(f,name,true);PreventSecretPaste(f,category,false);PreventSecretPaste(f,note,false);
        Button remove=current==null?null:Btn("Удалить",delegate{
            if(sessions.ContainsKey(p.Key)){f.Warn("Сначала закройте окно сайта этого аккаунта.");return;}
            if(!f.Confirm("Удалить карточку @"+p.Name+" и её локальные данные сайта? Аккаунт Roblox сохранится."))return;
            if(IsInPlan(p.Key)||LobbyCard(p.Key)){f.Warn("Сначала завершите группу или запуск.");return;}
            if(webLife.Occupied(p.Key)){f.Warn("Дождитесь завершения процессов этого сайта.");return;}
            if(p.SharedSite){DeleteSharedProfile(f,p);return;}
            CatalogTransactions.DeleteProfile(data,p);
            ForgetCard(p,f);
        },"#492A39","#FFADBB");
        if(f.Run(delegate{
            if(Storage.Sensitive(category.Text)||Storage.Sensitive(note.Text)){f.Warn("Уберите данные входа из полей карточки.");return false;}
            string nick=name.Text.Trim().TrimStart('@'),id=Storage.Place(place.Text);
            if(!Storage.Valid(nick)||data.Profiles.Any(x=>x!=current&&x.Name.Equals(nick,StringComparison.OrdinalIgnoreCase))){f.Warn("Укажите уникальный ник до 20 символов. Допустимы латинские буквы, цифры и _.");return false;}
            if(place.Text.Trim()!=""&&id==""){f.Warn("Проверьте ссылку или Place ID.");return false;}
            if(current!=null&&p.Name!=nick&&!f.Confirm("Изменить подпись? Сеанс сайта останется прежним."))return false;
            if((IsInPlan(p.Key)||LobbyCard(p.Key))&&p.Name!=nick){f.Warn("Завершите запуск на странице «Вместе» перед сменой ника.");return false;}
            CatalogTransactions.SaveProfile(data,p,nick,category.Text.Trim(),id,note.Text.Trim());return true;
        },current==null?"Добавить":"Сохранить",remove)){
            if(current==null){
                Navigate(tab=="Избранное"&&p.Star?"Избранное":"Все аккаунты",group!=null?p.Group:null);
                notice.Text="Профиль создан. Нажмите «Войти» и проверьте ник на сайте.";
            }else Draw();
        }
    }
    static void PreventSecretPaste(Form f,TextBox field,bool strict){
        field.AllowDrop=false;
        DataObject.AddPastingHandler(field,delegate(object sender,DataObjectPastingEventArgs args){
            var value=args.DataObject.GetData(DataFormats.UnicodeText) as string;
            if(value==null||Storage.Sensitive(value)||(strict&&value.IndexOfAny(new[]{(char)58,(char)65306})>=0)){
                args.CancelCommand();
                f.Warn("Вставка отменена. Уберите из текста данные входа и cookie.");
            }
        });
    }
    bool queueRunning {get{return plan!=null&&!plan.Solo&&plan.Opened==null;}}
    void Batch(){
        var list=data.Profiles.Where(p=>marked.Contains(p.Key)).ToList();
        if(list.Count==0){Warn("Отметьте аккаунты слева от аватара.");return;}
        var f=new Form(this,"Выбрано аккаунтов   "+list.Count,"Выберите, что сделать с отмеченными карточками.");
        Gap(f.Body,Btn("Открыть в разделе «Ферма»",delegate{f.Close();FarmSelection(list);},"#383052","#D9D0FF"),12);
        if(list.Count>=2&&list.Count<=GroupLimit){
            var groupPick=Btn("Мультизапуск   ·   "+list.Count,delegate{
                if(PlayingBusy()){f.Warn("Завершите текущую операцию.");return;}
                SetRoster(list);f.Close();Navigate(FiveTab);
            },"#43376E","#F1ECFF");
            Gap(f.Body,groupPick,8);
        }
        var cat=f.Input("Новая группа  ·  пустое поле убирает группу","",40);
        PreventSecretPaste(f,cat,false);
        Gap(f.Body,Btn("Применить группу",delegate{
            string next=cat.Text.Trim();
            if(Storage.Sensitive(next)){f.Warn("Уберите из текста данные входа.");return;}
            if(ChangeFarm(list,p=>p.Group=next,"Изменена группа")){f.Close();Navigate("Все аккаунты");}
        }),10);
        var place=f.Input("Игра для выбранных карточек  ·  ссылка или Place ID",data.QuickPlace,512);
        GameButtons(f,place);
        if(f.Run(delegate{
            string location=Storage.Place(place.Text);
            if(location==""){f.Warn("Укажите игру.");return false;}
            SetCardPlaces(list,location);return true;
        },"Сохранить игру")){notice.Text="Игра сохранена в карточках   ·   "+list.Count;Draw();}
    }
    void SetCardPlaces(List<Profile> list,string place){
        if(Storage.Place(place)!=place||String.IsNullOrEmpty(place)||list==null||list.Count==0||list.Distinct().Count()!=list.Count||
           list.Any(x=>x==null||!data.Profiles.Contains(x)||IsInPlan(x.Key)))throw new ArgumentException("Проверьте карточки и игру.");
        var copy=data.CopyProfiles();
        foreach(var p in list){int slot=copy.Profiles.IndexOf(p);var updated=p.Copy();updated.Place=place;copy.Profiles[slot]=updated;}
        Storage.Save(copy);
        foreach(var p in list)p.Place=place;
    }
    void GameButtons(Form f,TextBox place){
        Gap(f.Body,Btn("Bee Swarm Simulator",()=>place.Text=Bee,"#393553"),6);
        Gap(f.Body,Btn("Grand Piece Online",()=>place.Text=GpoPlace,"#393553"),6);
        foreach(var game in data.Games.Where(x=>x.Id!=Bee&&x.Id!=GpoPlace))Gap(f.Body,Btn(game.Title,()=>place.Text=game.Id),6);
    }
    static Journey CardJourney(Profile p,string place){
        var run=BuildJourney(new List<Profile>{p},"",place,Social.Game,"",false);
        run.Five=run.Fast=run.Solo=true;
        run.Expected=new string[0];
        return run;
    }
    static string DefaultCardPlace(Catalog catalog,Profile p){
        string place=Storage.Place(p.Place);
        if(place=="")place=Storage.Place(catalog.QuickPlace);
        return place==""?Bee:place;
    }
    void Play(Profile p,bool choose=false){
        if(!data.Profiles.Contains(p))return;
        if(PlayingBusy()){notice.Text="Завершите текущую операцию или снимите паузу.";return;}
        string id=DefaultCardPlace(data,p);
        if(choose){
            var f=new Form(this,"Игра для @"+p.Name,"Выберите игру. Orbit откроет Player с уже выполненным входом этой карточки. Игру по умолчанию можно сохранить при редактировании профиля.");
            var field=f.Input("Ссылка или Place ID",id,512);
            GameButtons(f,field);
            if(!f.Run(delegate{if(Storage.Place(field.Text)!="")return true;f.Warn("Укажите игру.");return false;},"В Player"))return;
            id=Storage.Place(field.Text);
        }
        StartCard(p,id);
    }
    void StartCard(Profile p,string id){
        if(DemoBlocked())return;
        if(closedApp||testingMode||PlayingBusy()||!data.Profiles.Contains(p))return;
        UpdatePlayers();
        if(seen.Count!=0||resources!=null&&resources.Idle.Count>0){
            notice.Text="Player уже работает. Для смены аккаунта сначала закройте текущую игру и Roblox в трее.";return;
        }
        if(sessions.Count>0||webLife.Draining!=0){
            notice.Text="Для запуска из карточки закройте открытые окна сайта. Сохранённый вход останется.";return;
        }
        string why=HoldLaunch(0,false);
        if(why!=""){notice.Text=why;return;}
        plan=CardJourney(p,id);
        Navigate("Вместе");
        ContinueJourney();
        if(plan!=null&&plan.Opened==null)Draw();
    }
    bool Open(Profile p,string page,bool approved=false,bool planned=false){
        if(DemoBlocked())return false;
        if(LobbyBusy){notice.Text=watchingNames?"Сначала остановите контроль пати GPO.":"Идёт автовход GPO.";return false;}
        if(!planned&&plan!=null&&(page!="home"||plan.GroupRun)){Warn("Закончите текущий запуск в разделе «Вместе».");return false;}
        if(sampling!=null||comparison!=null){Warn("Завершите замер перед открытием страницы.");return false;}
        if(pausedByUser&&(!sessions.ContainsKey(p.Key)||page!="home")){Warn("Открытие приостановлено. Продолжите проверку в уже открытом окне.");return false;}
        if(!testingMode&&!sessions.ContainsKey(p.Key)){
            string reason=HoldLaunch(sessions.Count,true);
            if(reason!=""){Warn(reason+". Изменить пороги можно в разделе «Нагрузка».");return false;}
        }
        Browser b;
        if(!sessions.TryGetValue(p.Key,out b)){
            if(webLife.Occupied(p.Key)){Warn("Дождитесь, пока WebView2 закроет предыдущую страницу.");return false;}
            if(!testingMode&&!webRuntimeReady){
                var issue=WebViewReadiness.Check(()=>Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(null));
                if(issue!=""){Warn(issue);return false;}
                webRuntimeReady=true;
            }
            var lease=webLife.Reserve(p.Key);
            try{b=new Browser(p,page,lease);}catch{lease.Finish();throw;}
            sessions.Add(p.Key,b);
            b.AuthorizePlayer=()=>AuthorizeWebsite(b,p.Key);
            b.DispatchFailure+=definite=>AbortDispatch(b,p.Key,definite);
            b.Paused+=PauseLogin;b.PauseLabel(pausedByUser);
            b.RateLimited+=RateLimited;
            b.OnPlayerRequest+=delegate{WatchLaunch(b,p.Key);};
            b.Closed+=delegate{sessions.Remove(p.Key);WakeQueue();if(IsVisible&&plan==null)Draw();};
            if(planned&&plan!=null&&plan.Fast){
                if(plan.GroupRun){
                    b.Party=plan.Session;
                    if(b.Party!=null)b.RequestedBuild=b.Party.BuildFor(p.Key);
                }
                if(!GuidedMember(plan))b.PrepareNative(plan.Place);
                b.Dispatched+=(id,key)=>{
                    if(plan!=null&&plan.GroupRun&&plan.Opened==b)plan.LastGroupLaunch=elapsed.Elapsed.TotalSeconds;
                    if(flight.Active&&flight.Owner==p.Key){
                        flight.NativeId=id;flight.NativeKey=key;flight.WindowTimeout=55;
                    }
                };
            }
            try{b.Show();}catch{sessions.Remove(p.Key);lease.Finish();throw;}
        }else{
            if(b.WindowState==WindowState.Minimized)b.WindowState=WindowState.Normal;b.Activate();
            if(page!="home")b.Go(page);
        }
        if(page.StartsWith("games/")&&Storage.Place(page.Substring(6))!="")b.SetTestGame(Storage.Place(page.Substring(6)));
        p.Used=DateTime.UtcNow;SaveUsage();if(!planned)Draw();notice.Text="Открыт профиль @"+p.Name+". Проверьте имя аккаунта на сайте.";return true;
    }
    bool webRuntimeReady;
    static bool testingMode;
    [STAThread] public static void Main(string[] args){
        Demo=args.Contains("--demo");
        bool checkDemo=Demo&&args.Contains("--check-demo");
        if(Demo)args=new string[0]; // never combine a preview with web, game or quick start switches
        bool testing=testingMode=Isolated=Demo||args.Contains("--test");
        Headless=testing&&(!Demo||checkDemo);
        bool created;
        using(var mutex=new Mutex(true,Demo?"OrbitLocalDemoWindow":testing?"OrbitTestWindow":"OrbitRobloxWindow",out created)){
            if(!created){if(Headless){Environment.ExitCode=3;return;}Ui.Alert(Demo?"Демонстрация Orbit уже открыта.":"Orbit уже открыт. Перейдите к открытому окну или закройте его перед запуском другой версии.");return;}
            // Keep screenshots and failure reports out of the user's working files.
            if(Headless&&!SetTestOutput()){Environment.ExitCode=4;return;}
            #if QUICK
            var startWatch=Stopwatch.StartNew();
            #endif
            try{
                if(testing)Storage.Root=Path.Combine(Path.GetTempPath(),"OrbitTests"+Guid.NewGuid().ToString("N"));
                #if QUICK
                var quickMeter=new LoadMeter();
                quickMeter.SystemLoad();
                #endif
                var catalog=Demo?DemoCatalog():CatalogRecovery.Load();
                if(catalog==null)return;
                string quickStatus="";
                #if QUICK
                int quickPid=0;string quickKey="";string[] quickBefore=null;double quickAge=0;
                if((!testing&&!args.Contains("--bee-player"))||args.Contains("--check-start")){
                    try{
                        bool existing;
                        using(var prior=Players.Capture(testing)){
                            quickBefore=prior.Windows.Select(LoadMeter.Key).ToArray();
                            existing=!prior.Complete||prior.All.Count>0;
                        }
                        Thread.Sleep(Math.Max(0,180-(int)startWatch.ElapsedMilliseconds));quickMeter.SystemLoad();
                        string reason=quickMeter.Hold(catalog,0,quickBefore.Length,false);
                        if(testing){
                            // The isolated dispatch check does not query any real installation.
                            File.WriteAllText("quick-check.txt","Time to dispatch point (no Player launched): "+startWatch.ElapsedMilliseconds+" ms");
                        }else if(existing){quickStatus="Быстрый запуск пропущен. Уже есть открытый Player.";}
                        else if(reason==""){
                            quickAge=startWatch.Elapsed.TotalSeconds;
                            using(var proc=Players.Start()){
                                quickPid=proc.Id;quickKey=LoadMeter.Key(proc);
                                quickStatus="Команда запуска Player отправлена за "+startWatch.ElapsedMilliseconds+" мс   ·   PID "+proc.Id;
                            }
                        }else quickStatus="Быстрый запуск пропущен. "+reason;
                    }catch(Exception err){quickStatus="Быстрый запуск недоступен. "+err.Message;}
                }
                #endif
                // This flag applies only to Orbit's own WPF surfaces, not WebView2 or the game.
                if(!args.Contains("--gpu-ui"))RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var window=new Orbit(catalog);
                #if QUICK
                if(!testing&&quickPid>0){
                    window.flight.Begin(quickBefore,"",window.elapsed.Elapsed.TotalSeconds-(startWatch.Elapsed.TotalSeconds-quickAge),quickPid,quickKey);
                    window.MarkStart();window.UpdatePlayers();
                }
                #endif
                if(args.Contains("--crossroads"))window.Navigate("Тест игры");
                if(args.Contains("--together"))window.Navigate("Вместе");
                if(args.Contains("--play-mode")||args.Contains("--one-active")){
                    if(!testing){window.singleFocus=args.Contains("--one-active");window.SetPlayMode(true,0);}
                    window.Navigate("В игре");
                }
                if(args.Contains("--farm"))window.Navigate(FarmTab);
                if(args.Contains("--shortlist"))window.Navigate(FiveTab);
                if(!testing&&args.Contains("--bee-player")){
                    window.Navigate("Игры");
                    window.Loaded+=async delegate{
                        await Task.Delay(2600);
                        if(window.IsVisible&&!window.closedApp&&window.tab=="Игры")window.OpenNative(Bee);
                    };
                }
                if(quickStatus!=""){window.notice.Text=quickStatus;window.Log(quickStatus);}
                if(Demo){
                    window.notice.Text="Демо   ·   Вымышленные профили. Вход и запуск игр отключены. Изменения исчезнут после закрытия.";
                    if(checkDemo)window.Loaded+=delegate{window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(window.DemoCheck));};
                }else if(testing)window.Loaded+=async delegate{await window.Tests();};
                try{app.Run(window);}finally{window.meter.Restore();}
            }catch(Exception e){
                if(testing&&!Demo){File.WriteAllText("failure.txt",e.ToString());Environment.ExitCode=1;}else if(checkDemo){File.WriteAllText("demo-check.txt",e.ToString());Environment.ExitCode=1;}else Ui.Alert(e.Message);
            }
        }
    }
}
