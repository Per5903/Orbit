using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    Border pauseBar;
    TextBlock pauseInfo;
    int pauseEpoch;
    bool playerDialogOpen;
    string lastDialogs="";
    const string LimitHint="Roblox вернул 429. Дайте сервису время. Повторного запроса не будет.";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd,StringBuilder buffer,int length);
    static bool PlayerDialog(Process p){
        try {
            var name=new StringBuilder(80);
            return GetClassName(p.MainWindowHandle,name,name.Capacity)>0&&name.ToString()=="#32770";
        }catch{return false;}
    }
    void AttachLoginPause(DockPanel main){
        pauseInfo=T("",13,"#FFD6A4",true);
        pauseInfo.TextWrapping=TextWrapping.Wrap;
        pauseBar=Box(Split(pauseInfo,Btn("Снять паузу",PauseLogin,"#614531")), "#3B2C23",9,9);
        pauseBar.Visibility=Visibility.Collapsed;
        pauseBar.Margin=new Thickness(0,8,0,0);
        Put(main,pauseBar,Dock.Top);
    }
    void CheckDialogs(Process[] wins){
        string key=String.Join(",",wins.Where(PlayerDialog).Select(WindowKey));
        playerDialogOpen=key!="";
        bool fresh=playerDialogOpen&&key!=lastDialogs;
        lastDialogs=key;
        if(fresh)SetPause(true,"Player открыл диалог. Проверьте его перед продолжением. При ошибке 429 подождите.");
    }
    void RateLimited(){SetPause(true,LimitHint);}
    void SetPause(bool value,string hint){
        if(!value&&playerDialogOpen){Warn("Сначала закройте сообщение Player. Затем подождите обновления списка окон.");return;}
        pausedByUser=value;if(value)StopLobby();
        if(value&&flight.Active)flight.Ambiguous();
        if(value&&plan!=null&&plan.Fast){
            plan.Stopped=true;
            if(plan.Opened!=null){plan.Opened.CancelAuto();plan.Opened.RevealPage();}
        }
        WakeQueue();
        if(skins!=null)skins.Paused=value;
        pauseEpoch++;
        if(value){
            stopStarts=true;
            if(sampling!=null)StopTest("Замер остановлен. Проверьте окно Player и повторите после входа в игру.");
        }
        notice.Text=hint;Log(hint);
        pauseInfo.Text=hint;
        pauseBar.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        foreach(var b in sessions.Values)b.PauseLabel(value);
        if(tab=="Тест игры"||tab=="Вместе"||tab==FiveTab)Draw();
    }
    void PauseLogin(){
        SetPause(!pausedByUser,pausedByUser?"Пауза снята. Открыть страницу можно вручную.":"Проверка или ошибка 429. Дождитесь окончания ограничения и продолжите вручную.");
    }
    static bool UniqueLaunch(IEnumerable<string> original,IEnumerable<string> now,string candidate){
        var old=new HashSet<string>(original);
        var current=new HashSet<string>(now);
        return !old.Contains(candidate)&&current.Contains(candidate)&&old.IsSubsetOf(current)&&current.Count==old.Count+1;
    }
    static string[] OpenPlayerKeys(out bool modal){
        var wins=Players.Windows();
        try{modal=wins.Any(PlayerDialog);return wins.Select(WindowKey).ToArray();}
        finally{foreach(var p in wins)p.Dispose();}
    }
}
