using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    void SelectGame(){
        var f=new Form(this,"Выбор игры","Вставьте ссылку roblox.com/games/… или выберите сохранённую игру. Запомнится только номер плейса.");
        var field=f.Input("Ссылка или Place ID",quickGame,512);
        GameButtons(f,field);
        if(f.Run(delegate{
            long place;
            if(!long.TryParse(Storage.Place(field.Text),out place)||place<=0){f.Warn("Проверьте ссылку или Place ID.");return false;}
            quickGame=place.ToString();return true;
        },"Выбрать"))Draw();
    }
    void ChooseFriend(){
        var f=new Form(this,"По нику","Orbit откроет профиль на сайте Roblox. Проверьте ник перед отправкой заявки. Ник не сохраняется в каталоге.");
        var nick=f.Input("Ник друга",friendName,21);PreventSecretPaste(f,nick,true);
        if(f.Run(delegate{
            string s=nick.Text.Trim();
            if(s.StartsWith("@"))s=s.Substring(1);
            if(!Storage.Valid(s)||PickedProfiles().Any(p=>String.Equals(p.Name,s,StringComparison.OrdinalIgnoreCase))){
                f.Warn("Укажите другой ник. Допустимы латинские буквы, цифры и _.");return false;
            }
            friendName=s;social=Social.Name;return true;
        },"Выбрать"))Draw();
    }
    void PickAccount(Profile p,bool lead){
        if(!picked.Contains(p.Key)){
            if(picked.Count>=10){Warn("Для просмотра страниц можно выбрать до 10 аккаунтов.");return;}
            picked.Add(p.Key);
        }else if(!lead)picked.Remove(p.Key);
        if(lead)leadKey=p.Key;
        if(!picked.Contains(leadKey))leadKey=PickedProfiles().Select(x=>x.Key).FirstOrDefault()??"";
        Draw();
    }
    static TextBlock Wrapped(string text,int size=13,string color=Muted){
        var b=T(text,size,color);b.TextWrapping=TextWrapping.Wrap;return b;
    }
    void ActiveJourney(){
        var run=plan;
        sub.Text=PlaceLabel(data,run.Place)+"   /   Профиль "+(run.Index+1)+" из "+run.Steps.Count;
        var stop=Btn("Остановить",()=>EndJourney(false));
        var open=Btn(run.Stopped?"Продолжить":run.Opened==null?"Открыть шаг":"К странице",ContinueJourney,"#7057EE");
        open.IsEnabled=!pausedByUser;
        var next=Btn(run.Index+1==run.Steps.Count?"Готово":"Далее  →",()=>AdvanceJourney(run,run.Opened),"#24534D",Mint);
        next.IsEnabled=!pausedByUser&&run.Opened!=null&&run.StepOpened;
        Put(tools,Row(stop,open,next),Dock.Right);
        tools.Children.Add(T(pausedByUser?"Пауза":"По одной странице",14,pausedByUser?"#FFD6A4":Mint,true));
        var now=run.Current;
        if(run.GroupRun){next.Visibility=Visibility.Collapsed;DrawPartyStatus(run);return;}
        if(run.Solo){
            next.Visibility=Visibility.Collapsed;
            bool unavailable=run.Stopped&&queuePhase==Browser.GameUnavailable;
            var line=unavailable?UnavailableNotice(run.Place):run.Stopped?"Открытие приостановлено. Проверьте страницу игры или окно Player.":
                run.Requested?"Проверяем подключение к игре.":"Ожидаем запуск в Roblox Player.";
            Gap(cards,Framed(Col(T("@"+now.Account.Name,19,White,true),Wrapped(line,14),
                Wrapped(unavailable?"Закройте страницу игры, чтобы вернуться к карточкам. Player не запущен.":"При запросе входа или проверке продолжите на странице Roblox. Остановка закроет только свёрнутую страницу запуска.")),"#211E31",18,12,"#403762"),0,12);
            return;
        }
        Gap(cards,Framed(Col(T("@"+now.Account.Name,19,White,true),Wrapped(now.Help,14),
            Wrapped("Проверьте или отправьте заявку на сайте. Кнопка «Далее» закроет страницу и откроет следующий профиль.")),"#211E31",18,12,"#403762"),0,12);
        for(int i=0;i<run.Steps.Count;i++){
            var item=run.Steps[i];bool active=i==run.Index;
            var state=i<run.Index?"Шаг пройден":active?pausedByUser?"Пауза":run.Opened==null?"Ожидание":"Сайт открыт":"В очереди";
            Gap(cards,Framed(Split(Row(Avatar(item.Account,34),T("@"+item.Account.Name,15,White,true)),
                T(state,13,active?Mint:Muted,true)),active?"#232336":PanelBg,12,10),0,8);
        }
    }
    void TogetherPage(){
        if(plan!=null){ActiveJourney();return;}
        sub.Text="Игра и друзья   /   Выбрано "+picked.Count+" из "+data.Profiles.Count;
        if(data.Profiles.Count==0){Empty("Добавьте аккаунт","Все шаги используют сохранённые профили.","Добавить аккаунт",Add);return;}
        var bench=Btn("К замеру",PrepareBenchmark);bench.IsEnabled=picked.Count==1;
        var hold=Btn(pausedByUser?"Снять паузу":"Пауза запуска",PauseLogin);
        hold.ToolTip="Остановить новые запросы при проверке или ошибке 429";
        var start=LabelButton("\uE768","Начать  ·  "+picked.Count,StartJourney,"#7057EE");
        start.IsEnabled=(social==Social.Game?picked.Count==1:picked.Count>0)&&!pausedByUser;
        start.Opacity=start.IsEnabled?1:0.52;
        Put(tools,Row(hold,bench,start),Dock.Right);
        tools.Children.Add(T("По одной странице   ·   Ctrl + J",13,Mint,true));
        var game=Split(Col(T(PlaceLabel(data,quickGame),19,White,true),T("Place ID  "+quickGame,12,"#BBA6FF")),
            Row(Btn("Bee Swarm",delegate{quickGame=Bee;Draw();},"#403455","#E6D8FF"),Btn("Выбрать игру",SelectGame,"#3B3455")));
        Gap(cards,Framed(game,"#221F33",16,12,"#403762"),0,11);
        var modes=Row();
        var names=new[]{"Только игра","Пара","К основному","По нику"};
        for(int i=0;i<names.Length;i++){
            var option=(Social)i;
            var b=Btn(names[i],delegate{if(option==Social.Name)ChooseFriend();else{social=option;Draw();}},
                      social==option?"#44366D":Line,social==option?"#DDCEFF":Muted);
            b.Margin=new Thickness(i==0?0:6,0,0,0);
            modes.Children.Add(b);
        }
        string message=social==Social.Pair?"Выберите два аккаунта. У первого откроется профиль второго, у второго — входящие заявки.":
            social==Social.Lead?"Выберите основной аккаунт. Остальные откроют его профиль по очереди, основной проверит входящие последним.":
            social==Social.Name?"Каждый выбранный аккаунт откроет профиль @"+friendName+". Запрос отправляется на сайте.":
            "Выберите одну карточку, чтобы открыть игру в Player. Для работы с друзьями отметьте нужные профили.";
        var box=Col(Split(T("Перед игрой",16,White,true),modes),Wrapped(message));
        if(social!=Social.Game)Gap(box,Wrapped("Заявки и принятие подтверждаете на Roblox. Если друг уже играет и разрешил присоединение, на его странице доступна кнопка Join.",12,"#BBACED"),6);
        Gap(cards,Framed(box),0,11);
        var list=data.Profiles.OrderByDescending(x=>x.Star).ThenBy(x=>x.Name).ToList();
        var groupChoice=Btn("Выбрать группу",delegate{
            var f=new Form(this,"Выбор группы","Для работы с друзьями можно выбрать до десяти профилей.");
            foreach(var g in list.GroupBy(x=>x.Group,StringComparer.OrdinalIgnoreCase)){
                var group=g.ToList();
                var b=Btn((g.Key==""?"Без группы":g.Key)+"   ·   "+group.Count,delegate{
                    if(group.Count>10){f.Warn("Выберите до десяти аккаунтов через страницу «Аккаунты».");return;}
                    PrepareTogether(group.Select(p=>p.Key));f.Close();Draw();
                });Gap(f.Body,b,7);
            }f.ShowDialog();
        });
        var select=Btn(picked.Count>0?"Снять выбор":"Выбрать все",delegate{
            if(picked.Count>0){picked.Clear();leadKey="";}
            else if(list.Count>10){Warn("Выберите до 10 аккаунтов.");return;}
            else PrepareTogether(list.Select(x=>x.Key));
            Draw();
        });
        Gap(cards,Split(T("Аккаунты  ·  "+picked.Count+" / 10",16,White,true),Row(groupChoice,select)),0,9);
        if(list.Count>pageSize){
            int pages=(list.Count+pageSize-1)/pageSize;
            page=Math.Max(0,Math.Min(page,pages-1));
            Gap(cards,Row(Btn("←",delegate{page=Math.Max(0,page-1);Draw();}),T((page+1)+" / "+pages,13,Muted),
                Btn("→",delegate{page=Math.Min(pages-1,page+1);Draw();}),Btn("Поиск по нику",()=>Navigate("Все аккаунты"))),0,8);
        }else page=0;
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        foreach(var p in list.Skip(page*pageSize).Take(pageSize)){
            bool lead=leadKey==p.Key,chosen=picked.Contains(p.Key);
            var pick=IconButton(chosen?"\uE73D":"\uE739","Выбрать @"+p.Name,()=>PickAccount(p,false),"Transparent",chosen?"#BBA6FF":Muted,17);
            var principal=Btn(lead?"Основной":"Назначить",()=>PickAccount(p,true),lead?"#1B443D":"#302E3F",lead?Mint:Muted);
            principal.FontSize=12;principal.Padding=new Thickness(9,6,9,6);
            principal.ToolTip="Сделать основным для режима «К основному»";
            if(social!=Social.Lead)principal.Visibility=Visibility.Collapsed;
            var who=Col(T("@"+p.Name,14,White,true),T(p.Group==""?"Без группы":p.Group,12,Muted));
            who.ToolTip="@"+p.Name+"   /   "+p.Group;
            var line=Split(who,principal);
            var front=Row(pick,Avatar(p,34));front.Margin=new Thickness(0,0,9,0);
            DockPanel.SetDock(front,Dock.Left);line.Children.Insert(0,front);
            var card=Framed(line,chosen?"#232037":PanelBg,10,10,chosen?"#7561B8":"#2A2B35");
            card.Margin=new Thickness(0,0,8,8);
            card.MouseLeftButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
                if(!e.Handled){e.Handled=true;PickAccount(p,false);}
            };
            grid.Children.Add(card);
        }
        cards.Children.Add(grid);
    }
}
