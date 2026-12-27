using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Orbit {
    // A personal check-in reminder. Nothing here observes or synthesizes user input.
    sealed class IdleReminder {
        public readonly string Owner,Key,Place;
        public const int Period=15*60;
        public bool Enabled,Alerted,Revoked;
        double due;
        public IdleReminder(string owner,string key,string place){
            if(String.IsNullOrEmpty(owner)||!LaunchFlight.Strong(key)||String.IsNullOrEmpty(place))
                throw new ArgumentException();
            Owner=owner;Key=key;Place=place;
        }
        public void Set(bool value,double now){
            if(Revoked||Enabled==value)return;
            Enabled=value;Alerted=false;due=now+Period;
        }
        public void Acknowledge(double now){
            if(Enabled){due=now+Period;Alerted=false;}
        }
        public bool Verify(bool complete,string owner,string key,string place,bool online){
            if(!complete||Owner!=owner||Key!=key||Place!=place||!online){
                Enabled=false;Revoked=true;Alerted=false;
            }
            return !Revoked;
        }
        public int Remaining(double now){return Math.Max(0,(int)Math.Ceiling(due-now));}
        public bool Notify(double now){
            if(!Enabled||Alerted||Remaining(now)>0)return false;
            Alerted=true;return true;
        }
        public string Caption(double now){
            if(Revoked)return "Связь потеряна";
            if(!Enabled)return "Выкл";
            int seconds=Remaining(now);
            return seconds==0?"Проверьте игру":String.Format("{0:00}:{1:00}",seconds/60,seconds%60);
        }
    }
    readonly List<IdleReminder> reminders=new List<IdleReminder>();
    Action idleRepaint;
    int idleDue;
    void AttachReminders(Journey run){
        reminders.Clear();idleDue=0;
        if(Isolated||testingMode||!goodSnapshot||run.Expected==null||run.Expected.Length!=run.Steps.Count||
           run.Expected.Length>GroupLimit||!ExactWindows(run.Expected,stableKeys))return;
        foreach(var step in run.Steps){
            string key=LinkedKey(step.Account);
            if(!LaunchFlight.Strong(key)||!run.Expected.Contains(key)||reminders.Any(x=>x.Key==key||x.Owner==step.Account.Key)){
                reminders.Clear();return;
            }
            reminders.Add(new IdleReminder(step.Account.Key,key,run.Place));
        }
        UpdateReminders();
    }
    void UpdateReminders(){
        if(reminders.Count==0)return;
        double now=elapsed.Elapsed.TotalSeconds;
        bool lost=false,alert=false;
        idleDue=0;
        foreach(var item in reminders){
            if(item.Revoked)continue;
            SiteGame site;string owner;
            labels.TryGetValue(item.Key,out owner);
            bool linked=gameLinks.TryGetValue(item.Key,out site)&&site.Owner==owner&&seen.ContainsKey(item.Key)&&
                site.Evidence.ConfirmedForStatistics&&ConnectionIssue(site)==""&&now-site.Checked<=5&&
                data.Profiles.Any(x=>x.Key==owner);
            if(!item.Verify(goodSnapshot&&!pausedByUser&&!playerDialogOpen,owner,site==null?null:site.NativeIdentity,
                site==null?null:site.Place,linked)){lost=true;continue;}
            if(item.Notify(now))alert=true;
            if(item.Alerted)idleDue++;
        }
        if(alert)notice.Text="АФК   ·   Проверьте игру в окнах группы. Ожидают проверки   "+idleDue;
        else if(lost)notice.Text="Напоминания для неподтверждённых окон отключены.";
        if(idleRepaint!=null&&tab==FiveTab&&(testingMode||WindowState!=WindowState.Minimized))idleRepaint();
    }
    void IdlePanel(StackPanel host){
        var panel=new StackPanel();
        var summary=T("",12,Mint,true);
        Action<bool> setAll=value=>{
            UpdateReminders();
            foreach(var item in reminders)item.Set(value,elapsed.Elapsed.TotalSeconds);
            UpdateReminders();
        };
        var all=Btn("Включить все",()=>setAll(true),"#38314F");
        var stop=Btn("Стоп",()=>setAll(false),"#492D3C","#FFC6CD");
        panel.Children.Add(Split(Col(T("АФК   /   Напоминания",14,White,true),summary),Row(all,stop)));
        Gap(panel,Wrapped("Через 15 минут Orbit напомнит проверить игру. Нажмите «Проверил», чтобы начать отсчёт заново. Автоудержание в игре не подтверждено.",12,Muted),6);
        var refresh=new List<Action>();
        foreach(var item in reminders){
            Profile profile=data.Profiles.FirstOrDefault(x=>x.Key==item.Owner);
            if(profile==null)continue;
            var toggle=new CheckBox{Content="@"+profile.Name,VerticalAlignment=VerticalAlignment.Center};
            var status=T("",13,Muted);
            var reset=Btn("Проверил",()=>{item.Acknowledge(elapsed.Elapsed.TotalSeconds);UpdateReminders();});
            AutomationProperties.SetName(reset,"Игра проверена   @"+profile.Name);
            toggle.Click+=delegate{
                bool value=toggle.IsChecked==true;
                UpdateReminders();item.Set(value,elapsed.Elapsed.TotalSeconds);UpdateReminders();
            };
            refresh.Add(delegate{
                if(toggle.IsEnabled==item.Revoked)toggle.IsEnabled=!item.Revoked;
                if(toggle.IsChecked!=item.Enabled)toggle.IsChecked=item.Enabled;
                if(reset.IsEnabled!=item.Enabled)reset.IsEnabled=item.Enabled;
                string caption=item.Caption(elapsed.Elapsed.TotalSeconds);
                if(status.Text!=caption)status.Text=caption;
                var color=B(item.Alerted?"#FFC297":item.Enabled?Mint:Muted);
                if(status.Foreground!=color)status.Foreground=color;
            });
            Gap(panel,Split(toggle,Row(status,reset)),6);
        }
        idleRepaint=delegate{
            int available=reminders.Count(x=>!x.Revoked),on=reminders.Count(x=>x.Enabled);
            string caption=available==0?"Доступны после подтверждённого запуска группы":
                "Включено   "+on+" / "+available+(idleDue>0?"      Проверьте   "+idleDue:"");
            if(summary.Text!=caption)summary.Text=caption;
            if(all.IsEnabled!=(on<available))all.IsEnabled=on<available;
            if(stop.IsEnabled!=(on>0))stop.IsEnabled=on>0;
            foreach(var draw in refresh)draw();
        };
        idleRepaint();
        Gap(host,Framed(panel,"#191B28",13,12),10);
    }
    void IdleTests(){
        var group=Enumerable.Range(1,GroupLimit).Select(i=>new IdleReminder("user"+i,i+"-900","100")).ToList();
        foreach(var item in group.Take(5))item.Set(true,0);
        Check(group.Count(x=>x.Enabled)==5&&group.All(x=>!x.Notify(899)),"Five independent reminders with a sixth disabled");
        group[2].Set(false,899);
        group[3].Acknowledge(820);
        Check(group.Count(x=>x.Notify(900))==3&&group.All(x=>!x.Notify(901)),"Reminder alerts once per due window and honours the manual check");
        group[0].Set(true,1000);
        Check(group[0].Alerted&&group[0].Remaining(1000)==0&&group[3].Remaining(1000)==720,"Master enable does not silently reset an overdue window");
        Check(!group[0].Verify(false,"user1","1-900","100",true)&&
              !group[1].Verify(true,"user2","2-901","100",true)&&
              !group[2].Verify(true,"changed","3-900","100",true)&&
              !group[3].Verify(true,"user4","4-900","101",true)&&
              !group[4].Verify(true,"user5","5-900","100",false)&&
              group[5].Verify(true,"user6","6-900","100",true),"Incomplete, reused, reassigned, teleported and offline windows are revoked separately");
        foreach(var item in group)item.Set(true,1020);
        Check(group.Count(x=>x.Enabled)==1&&group[5].Caption(1020)=="15:00","A revoked reminder cannot silently bind again");
        foreach(var item in group)item.Set(false,1021);
        Check(group.All(x=>!x.Enabled&&!x.Notify(4000)),"Stop all clears enabled and pending reminders");
    }
}
