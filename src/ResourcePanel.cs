using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    ResourceRead.Snapshot resources;
    TextBlock ramSummary,ramUsage,liveResources,launchReserve;
    Button manualWebRelease;
    readonly RoleTracker roles=new RoleTracker();
    bool prevPool;
    static string SizeMB(long? n){return n.HasValue?n.Value.ToString("N0")+" МиБ":"—";}
    static string ShortGB(long? n){return n.HasValue?GB(n.Value):"—";}
    static string GroupInfo(string name,ResourceRead.Totals data,bool valid=true){
        string amount=valid?data.ReadCount+" / "+data.Count:"—";
        return name+"   "+amount+"     ·     "+(valid?SizeMB(data.WS):"—")+"     /     "+(valid?SizeMB(data.Private):"—")+"     /     "+(valid?SizeMB(data.Commit):"—");
    }
    void UpdateResources(Players.Batch batch){
        var info=String.Join(",",seen.Keys)+"|"+
            String.Join(",",batch.WithoutWindow.Select(WindowKey))+"|"+sessions.Count+"|"+webLife.Draining+"|"+playerDialogOpen;
        if(resources==null||meter.SampleStamp!=resources.Stamp||resources.Signature!=info||!batch.Complete||!resources.Complete){
            var dialogIds=new HashSet<int>();
            if(playerDialogOpen)foreach(var p in batch.Windows)if(PlayerDialog(p))dialogIds.Add(p.Id);
            bool known;var ids=webLife.Collect(out known);
            var counters=meter.CurrentCounters;
            resources=ResourceRead.Snapshot.Take(batch,dialogIds,ids,known&&!unverifiedExit,meter.SampleStamp,info,counters);
            if(counters!=null&&!counters.Matches(meter.SampleStamp,seen))resources.Complete=false;
        }
        if(prevPool!=meter.Pool.Alert){
            prevPool=meter.Pool.Alert;
            Log(prevPool?"Высокая загрузка общего пула фоновых окон.":"Нагрузка общего пула снизилась или состав изменился.");
        }
        if(sampling!=null){
            int front=Isolated?0:LoadMeter.ForegroundPid(LoadMeter.GetForegroundWindow());
            int? active=null;int mask=0;int index=0;
            miniCount=0;
            foreach(var p in batch.Windows){
                if(p.Id==front)active=index+1;
                if(LoadMeter.IsIconic(p.MainWindowHandle)){
                    miniCount++;
                    if(index<30)mask|=1<<index;
                }
                index++;
            }
            roles.Observe(active,mask,meter.PoolSignature+"|"+meter.AppliedPolicy);
        }
    }
    string PoolText(){
        if(!meter.PoolComplete)return "Пул фона   —";
        var pool=meter.Pool;
        if(pool.Windows==0){
            string eco=efficientGuard.Paused?"Фон   ·   ядра выбирает Windows":meter.EfficientWindows>0?"Эко-ядра   ·   окон "+meter.EfficientWindows:
                (playMode?playBudget:data.Eco?data.SharedCpu:0)>0?"Нет окон в пуле":"Фон без жёсткого лимита";
            return eco+(meter.TimerWindows>0?"   ·   эко-таймеры "+meter.TimerWindows:"");
        }
        return "Пул "+pool.Width+" ЛП   "+(pool.Load.HasValue?pool.Load.Value.ToString("0")+"%":"…")+"   ·   окон "+pool.Windows;
    }
    void ShowResourceText(){
        var r=resources;if(r==null||closedApp)return;
        if(tab=="В игре"&&liveResources!=null){
            liveResources.Text="Частная ОЗУ   "+(r.Complete?ShortGB(r.Game.Private):"—")+"    ·    Без окна   "+
                (r.Complete?r.Idle.Count.ToString():"—")+"    ·    "+PoolText()+CapacityText();
            liveResources.Foreground=B(meter.Pool.Alert?"#FFD6A4":Muted);
            liveResources.ToolTip="Частная ОЗУ не включает общие страницы. Для эко-ядер и таймеров указано число окон, которым Windows применила настройку.";
        }
        if(tab!="Нагрузка"||ramSummary==null)return;
        ramSummary.Text="Запас выделений Windows   "+ShortGB(meter.CommitRoomMB)+"     ·     "+PoolText();
        ramUsage.Text=GroupInfo("Игровые окна",r.Game,r.Complete)+"\n"+GroupInfo("Player без окна",r.Idle,r.Complete)+"\n"+
            GroupInfo("Диалоги Player",r.Dialog,r.Complete)+"\n"+GroupInfo("Страницы сайта",r.Web,r.WebKnown)+"\n"+GroupInfo("Orbit",r.Orbit);
        string reserve=launches.Count>0?"Наибольшее падение доступной ОЗУ при запуске   "+SizeMB(launches.WorstRam)+"   ·   рост выделений   "+SizeMB(launches.WorstCommit):
            "Наблюдаем за пиками при запуске. Для следующего шага оставляем запас.";
        if(webLife.Draining>0)reserve+="    ·    Завершаются группы WebView2   "+webLife.Draining;
        launchReserve.Text=reserve+CapacityText();
        manualWebRelease.Visibility=webLife.TimedOut(WebLifetime.Now)?Visibility.Visible:Visibility.Collapsed;
    }
    void ResourcePanel(){
        ramSummary=Wrapped("",14,Mint);ramUsage=Wrapped("",13,White);ramUsage.LineHeight=22;
        manualWebRelease=Btn("Проверил закрытие сайта",ReleaseBusySites);
        launchReserve=Wrapped("",13,Muted);
        var shared=Btn(data.SharedForNew?"✓ Общая среда для новых":"Общая среда для новых",delegate{
            if(!data.SharedForNew&&!Confirm("Использовать общую среду WebView2 для новых карточек? У каждой останется свой профиль. Сбой общего браузера может затронуть несколько страниц. Существующие входы останутся в прежних папках."))return;
            data.SharedForNew=!data.SharedForNew;
            try{Save();}catch{data.SharedForNew=!data.SharedForNew;throw;}
            Draw();
        },data.SharedForNew?"#234B44":Line,data.SharedForNew?Mint:White);
        shared.ToolTip="Экспериментально. Для одновременно открытых сайтов. Применяется только при добавлении новых карточек.";
        var info=Wrapped("Прочитано процессов / всего     ·     рабочий набор    /    частная ОЗУ    /    частные выделения",12);
        var note=Wrapped("Не складывайте три показателя. Общие страницы могут входить в рабочий набор нескольких процессов. Для сравнения смотрите частную ОЗУ и доступную память всего ПК.",12);
        Gap(cards,Box(Col(Split(T("Откуда расход памяти",16,White,true),shared),ramSummary,info,ramUsage,note,launchReserve,manualWebRelease)),0,12);
        ShowResourceText();
    }
}
