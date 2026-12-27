using System;
using System.Diagnostics;
using System.Windows;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

partial class Orbit {
    DateTime lastRelease=DateTime.MinValue;
    async void WatchLaunch(Browser browser,string profile){
        if(!data.LowRam||testingMode||pausedByUser||browser.Guided)return;
        try{
            int page=browser.NavigationCount,request=browser.LaunchNumber,epoch=pauseEpoch;
            // The request is already reserved. Never enumerate processes inside the WebView2 callback.
            var old=flight.Before;
            double started=flight.Started;
            for(int i=0;i<80;i++){
                await Task.Delay(500);
                if(!IsVisible||!data.LowRam||pausedByUser||epoch!=pauseEpoch||browser.Guided||!browser.IsVisible||page!=browser.NavigationCount||request!=browser.LaunchNumber||!browser.GamePage||
                    !sessions.ContainsKey(profile)||sessions[profile]!=browser)return;
                if(flight.Started!=started||flight.Owner!=profile||flight.Unclear||playerDialogOpen||!goodSnapshot)return;
                if(flight.Active)continue;
                if(flight.Detected==""||LaunchFlight.Candidate(old,stableKeys)!=flight.Detected)return;
                browser.Close();
                notice.Text="Закрыта страница игры после появления нового окна Player.";
                return;
            }
        }catch(Exception e){Log("Окно сайта оставлено открытым   /   "+e.Message);}
    }
    void TrimBackground(){
        if(Isolated||testingMode||closedApp)return;
        if(restorePending||sampling!=null||comparison!=null||busy||plan!=null||pausedByUser||playerDialogOpen||queueRunning||LaunchBusy||!goodSnapshot){
            Warn("Завершите замер, запуск или проверку перед очисткой памяти.");return;
        }
        if(DateTime.UtcNow-lastRelease<TimeSpan.FromMinutes(5)){Warn("Повторная очистка доступна через пять минут после предыдущей.");return;}
        var before=seen.Keys.ToArray();
        var candidates=before.Where(k=>EligibleBackground(k,false)&&MayManage(k)).ToArray();
        if(candidates.Length==0){Warn("Нет доступных фоновых окон с разрешением на управление.");return;}
        if(!Confirm("Windows попробует освободить часть ОЗУ свёрнутых Player. Защищённые окна останутся без изменений. При разворачивании возможны краткие задержки. Продолжить?"))return;
        if(closedApp||restorePending||sampling!=null||comparison!=null||busy||plan!=null||pausedByUser||playerDialogOpen||queueRunning||LaunchBusy||!goodSnapshot||
           DateTime.UtcNow-lastRelease<TimeSpan.FromMinutes(5)){
            notice.Text="Условия изменились. Очистка пропущена.";return;
        }
        int n=0;
        using(var batch=Players.Capture()){
            if(!batch.Complete||!ExactWindows(before,seen.Keys.ToArray())||
                !ExactWindows(before,batch.Windows.Select(WindowKey).ToArray())||
                batch.Windows.Any(PlayerDialog)){
                notice.Text="Состав окон изменился. Очистка пропущена.";return;
            }
            foreach(var p in batch.Windows){
                string key=WindowKey(p);
                if(candidates.Contains(key)&&seen.ContainsKey(key)&&EligibleBackground(key,false)&&
                   MayManage(p,key)&&!PlayerDialog(p)&&SafeToPark(p.Id,LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow()))&&
                   Ram.Release(p)){relief.Mark(key);n++;}
            }
        }
        if(n>0){lastRelease=DateTime.UtcNow;}
        notice.Text=n==0?"Нет доступных свёрнутых клиентов.":"Windows приняла запрос для окон   "+n+". Оцените свободную память через 15 секунд.";
        Log(notice.Text);
    }
    void MemoryPanel(){
        var toggle=Btn(data.LowRam?"●  Одна страница":"Одна страница",delegate{
            if(!data.LowRam&&!Confirm("Ограничить новые страницы сайта одной? После нажатия Play и появления нового окна Player Orbit автоматически закроет страницу этой игры. Проверка основана на появлении окна, успешный вход в игру не подтверждается."))return;
            data.LowRam=!data.LowRam;Save();Draw();
        },data.LowRam?"#234B44":Line,data.LowRam?Mint:White);
        var guard=Btn(data.RelieveMemory?"✓ При нехватке":"При нехватке",delegate{
            if(comparison!=null||sampling!=null){Warn("Дождитесь окончания замера.");return;}
            var next=data.CopyProfiles();next.RelieveMemory=!data.RelieveMemory;Storage.Save(next);
            data.RelieveMemory=next.RelieveMemory;relief.Break();Draw();
        },data.RelieveMemory?"#234B44":Line,data.RelieveMemory?Mint:White);
        guard.IsEnabled=!Isolated;
        guard.ToolTip="При нехватке ОЗУ и невысоком CPU, не чаще раза в 5 минут. Только для разрешённого свёрнутого окна. Возможна краткая задержка при возврате.";
        var explain=T("«При нехватке» запрашивает разгрузку одного свёрнутого Player после 30 с в экономном режиме. Порог сейчас "+GB(ReliefPolicy.Threshold(meter.TotalMB,data.ReserveGB))+". Возможны задержки при возврате. «Одна страница» закрывает сайт после появления Player.",13,Muted);
        explain.TextWrapping=TextWrapping.Wrap;
        var trim=Btn("Освободить ОЗУ",TrimBackground);
        trim.ToolTip="Разовая очистка памяти свёрнутых окон при нехватке ОЗУ. Возможны краткие задержки при возврате в игру.";
        Gap(cards,Box(Col(Split(T("Экономия ОЗУ",16,White,true),Row(toggle,guard,trim)),explain)),0,12);
    }
}
