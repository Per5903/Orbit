using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

partial class Orbit {
    bool stopStarts;
    async void Launch(){
        if(DemoBlocked())return;
        if(busy||queueRunning||plan!=null||sampling!=null||pausedByUser||LaunchBusy||comparison!=null){Warn("Сначала завершите запуск, замер или снимите паузу.");return;}
        busy=true;stopStarts=false;launch.IsEnabled=false;
        try{
            if(tab=="Клиенты")Draw();
            UpdatePlayers();
            var reason=HoldLaunch(sessions.Count,false);
            if(reason!=""){notice.Text=reason;return;}
            {
                string prefix="";
                var watch=Stopwatch.StartNew();
                double started=elapsed.Elapsed.TotalSeconds;
                var before=stableKeys.ToArray();
                if(!goodSnapshot||LaunchBusy)return;
                using(var p=Players.Start()){
                    NativeStarted(p,before,started);
                    int seconds=-1;
                    while(watch.Elapsed.TotalSeconds<35){
                        if(stopStarts||!IsVisible)return;
                        p.Refresh();
                        if(p.HasExited){notice.Text=prefix+"Процесс завершился до появления окна. Проверьте обновления Player.";Log(notice.Text);return;}
                        if(p.MainWindowHandle!=IntPtr.Zero)break;
                        if(seconds!=(int)watch.Elapsed.TotalSeconds){
                            seconds=(int)watch.Elapsed.TotalSeconds;
                            notice.Text=prefix+"Запуск Player   ·   "+seconds+" с";
                        }
                        await Task.Delay(150);
                    }
                    if(p.MainWindowHandle==IntPtr.Zero){flight.Ambiguous();notice.Text=prefix+"Окно не появилось за 35 с.";Log(notice.Text);return;}
                    if(PlayerDialog(p)){SetPause(true,"Диалог Player. Проверьте окно и закройте сообщение.");return;}
                    notice.Text=prefix+"Окно Player появилось за "+watch.Elapsed.TotalSeconds.ToString("0.0")+" с   ·   PID "+p.Id;
                    Log(notice.Text);UpdatePlayers();
                }
            }
        }catch(Exception e){Warn(e.Message);}
        finally{launch.IsEnabled=true;busy=false;if(IsVisible&&tab=="Клиенты")Draw();}
    }
}
