using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Orbit {
    void ClientJournal(){
        var dialog=new Form(this,"Журнал окон","Здесь хранятся последние 80 событий с момента запуска Orbit. Окно может исчезнуть из списка и при обычном закрытии.");
        foreach(string entry in history)Gap(dialog.Body,Wrapped(entry,13,White),12);
        if(history.Count==0)Gap(dialog.Body,Wrapped("Когда вы откроете или закроете окно Player, здесь появится запись."),12);
        var done=PlayButton("Закрыть",dialog.Close);
        done.HorizontalAlignment=HorizontalAlignment.Right;done.IsCancel=true;Gap(dialog.Body,done,16);
        dialog.ShowDialog();
    }

    // Shared first-run hint for the two Player tabs.
    void NoPlayerWindows(bool inGame){
        var art=new Grid{Width=118,Height=88,Margin=new Thickness(10,0,26,0),VerticalAlignment=VerticalAlignment.Center};
        var rear=Framed(null,"#2E2945",0,10,"#5F508A");
        rear.Margin=new Thickness(20,0,0,16);art.Children.Add(rear);
        var symbol=new Image{Source=OrbitMark(false),Width=40,Height=40};
        var front=Framed(symbol,"#201F31",0,10,"#7664AB");
        front.Margin=new Thickness(0,14,18,0);art.Children.Add(front);
        var body=new DockPanel();Put(body,art,Dock.Left);
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        bool adding=busy&&!inGame,first=data.Profiles.Count==0;
        string heading=adding?"Ждём окно Player":inGame?"Запустите игру":"Пока нет открытых окон";
        string text=adding?"Окно появится здесь после запуска.":inGame?
            "Нажмите «Играть» в карточке аккаунта. Здесь появятся нагрузка и состояние каждого окна.":
            "Нажмите «Играть» в карточке аккаунта, чтобы запустить игру с его профилем. Для отдельного запуска используйте «+ Окно Player» вверху.";
        if(first&&!adding)text=inGame?"Добавьте аккаунт, войдите на сайт и нажмите «Играть» в его карточке. Здесь появятся нагрузка и состояние игры.":"Для запуска без привязки нажмите «+ Окно Player» вверху. Чтобы выбрать профиль для входа в игру, сначала добавьте аккаунт.";
        Gap(copy,T(heading,20,White,true),0,7);
        var hint=Wrapped(text,14);hint.LineHeight=20;hint.MaxWidth=550;hint.HorizontalAlignment=HorizontalAlignment.Left;
        copy.Children.Add(hint);
        if(!adding){
            var accounts=first?LabelButton("\uE710","Добавить аккаунт",Add,"#7057EE"):LabelButton(GlyphFor("Все аккаунты"),"К аккаунтам",()=>Navigate("Все аккаунты"),"#7057EE");
            var together=LabelButton(GlyphFor("Вместе"),"Игры и друзья",ShowTogether,Line);
            together.ToolTip="Выбрать игру или открыть страницы друзей";
            Gap(copy,first?Row(accounts):Row(accounts,together),17);
        }
        body.Children.Add(copy);
        var panel=Framed(body,PanelBg,22,14);
        panel.Padding=new Thickness(22,26,22,26);
        cards.Children.Add(panel);
    }

    Border ClientRow(string key,int pid){
        string profileKey;
        var account=labels.TryGetValue(key,out profileKey)?data.Profiles.FirstOrDefault(x=>x.Key==profileKey):null;
        var status=Wrapped(meter.Details.ContainsKey(key)?meter.Details[key]:"Измерение…",12);
        details[key]=status;
        string label=account==null?"Player":"@"+account.Name;
        string identity=label+"  ·  PID "+pid;
        var name=T(label,15,White,true);name.TextWrapping=TextWrapping.Wrap;name.ToolTip=identity;
        var process=T("PID "+pid,12,Muted);process.Margin=new Thickness(10,0,0,0);
        var headline=new DockPanel{HorizontalAlignment=HorizontalAlignment.Left};
        Put(headline,process,Dock.Right);headline.Children.Add(name);

        var assign=PlayButton(account==null?"Подписать":"Подпись",()=>WithPlayer(pid,key,Assign));
        assign.ToolTip=account==null?"Выбрать аккаунт для подписи окна":"Изменить или снять подпись "+label;
        var focus=PlayButton("На экран",()=>WithPlayer(pid,key,FocusGame),"#403562","#ECE7FF");
        focus.ToolTip="Перейти к окну "+identity;
        var main=PlayButton("Главное",()=>WithPlayer(pid,key,delegate(Process proc){if(MayManage(proc,key)){MinimizeExcept(key);FocusGame(proc);}}));
        main.ToolTip="Показать это окно и свернуть остальные окна с разрешённым управлением";
        var close=IconButton("\uE711","Закрыть "+identity,delegate{
            if(Confirm("Закрыть окно "+identity+"? Прогресс может потеряться."))WithPlayer(pid,key,delegate(Process proc){if(MayManage(proc,key))proc.CloseMainWindow();});
        },"Transparent","#F6ADB8",13);
        close.Width=close.Height=32;
        var permit=ControlButton(key,pid,identity);
        var size=IconButton("\uE740","Размер области игры   ·   "+identity,()=>PlayerSizeDialog(key,pid),"Transparent",Muted);
        size.Width=size.Height=30;
        main.IsEnabled=size.IsEnabled=close.IsEnabled=MayManage(key);
        var actions=Row(permit,size,assign,main,focus,close);actions.Margin=new Thickness(12,0,0,0);
        var body=new DockPanel();Put(body,actions,Dock.Right);
        FrameworkElement avatar=account==null?(FrameworkElement)Box(Icon("\uE7F4",18,"#D4C6FF"),"#302944",0,11):Avatar(account,38);
        avatar.Width=avatar.Height=38;avatar.Margin=new Thickness(0,0,12,0);
        Put(body,avatar,Dock.Left);body.Children.Add(Col(headline,status));
        var frame=Framed(body,PanelBg,12,12);
        AutomationProperties.SetName(frame,identity);
        return frame;
    }

    void Clients(){
        var wins=testingMode?new Process[0]:Players.Windows();
        try{
            title.Text="Окна Player";title.ToolTip=title.Text;sub.Text=wins.Length==0?"Запуск игры и управление окнами":"Открыто окон   "+wins.Length+"    ·    Окна с замком защищены";
            var log=LabelButton("\uE81C","Журнал"+(history.Count>0?"  ·  "+history.Count:""),ClientJournal,Line);
            Put(tools,log,Dock.Right);
            var explanation=Wrapped(wins.Length==0?"Для группы откройте «Ферма» → «Мультизапуск».":"Значок замка разрешает управление отдельным окном.",13);
            explanation.Margin=new Thickness(0,0,10,0);tools.Children.Add(explanation);
            if(wins.Length==0){NoPlayerWindows(false);return;}
            foreach(var proc in wins)Gap(cards,ClientRow(WindowKey(proc),proc.Id),0,8);
        }finally{foreach(var proc in wins)proc.Dispose();}
    }
}
