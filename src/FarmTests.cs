using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class Orbit {
    static IEnumerable<T> TestTree<T>(DependencyObject source) where T:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(source);i++){
            var child=VisualTreeHelper.GetChild(source,i);
            if(child is T)yield return (T)child;
            foreach(var next in TestTree<T>(child))yield return next;
        }
    }
    void ExerciseForm(Action open,Action<Form> inspect){
        if(!testingMode)throw new InvalidOperationException();
        Exception error=null;bool ran=false;
        if(Headless){
            Form.InspectTestForm=delegate(Form form){
                if(form.IsActive||form.ShowActivated||form.Topmost||form.ShowInTaskbar||form.Left>=0||form.Top>=0)
                    throw new InvalidOperationException("Test form was not isolated.");
                inspect(form);ran=true;
            };
            try{open();}finally{Form.InspectTestForm=null;}
            if(!ran)throw new InvalidOperationException("Test dialog did not open.");
            return;
        }
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
            var modal=Application.Current.Windows.OfType<Form>().LastOrDefault(w=>w.IsVisible&&w.Owner==this);
            try{
                if(modal==null)throw new InvalidOperationException("Expected a visible test dialog");
                modal.UpdateLayout();inspect(modal);ran=true;
            }catch(Exception e){error=e;}
            finally{if(modal!=null&&modal.IsVisible)modal.Close();}
        }));
        open();
        if(error!=null)throw error;
        if(!ran)throw new InvalidOperationException("Test dialog did not open.");
    }
    static void PressForm(Form modal,string button){
        TestTree<Button>(modal.Body).Single(b=>b.Content as string==button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void FillSampleWork(Catalog db,DateTime day){
        int i=0;
        foreach(var p in db.Profiles.Take(6)){
            p.Work=new FarmRecord{Task=new[]{"Задания медведя","Проверить настройки","Собрать полевой набор","Улучшить рюкзак","Квесты на лугу","Открыть новую зону"}[i],
                Amount=new[]{8,1,3,7,10,2}[i],Goal=new[]{10,1,6,12,10,5}[i],Flag=i==2?1:i==5?2:0};
            p.Visits=i+2;p.ActiveSeconds=3700+i*540;p.LastGameUtc=day.AddHours(-2).ToUniversalTime();p.LastGamePlace=Bee;
            p.LastActiveDay=FarmRecord.Day(day);p.DaySeconds=310+i*60;
            for(int j=6;j>=0;j--)if(j==0?i==4||i==1:(i+j)%3!=0)p.Work.Mark(day.AddDays(-j),true);
            i++;
        }
    }
    void FarmConnectionTests(Profile a,Profile b){
        var folder=System.IO.Path.Combine(Storage.Root,"demo-evidence");
        Directory.CreateDirectory(folder);
        var file=System.IO.Path.Combine(folder,"0.751.0.1234567_20260102T030405Z_Player_ABCD0_last.log");
        var born=new DateTime(2026,1,2,3,4,0,DateTimeKind.Utc);
        string key="1497-"+born.Ticks;
        const string stamp="2026-01-02T03:04:05.001Z,0.12,bc1,6 ";
        File.WriteAllText(file,stamp+"[FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:"+Bee+", join_time:0.1, universeid:0,\r\n"+
            stamp+"[DFLog::NetworkClient] Connection accepted from example\n");
        File.SetCreationTimeUtc(file,born.AddSeconds(3));
        var evidence=new PlayerEvidence(key,Bee,folder);
        bool original=usageChanged;
        int visits=a.Visits;long seconds=a.ActiveSeconds;
        var last=a.LastGameUtc;
        try{
            farmFilter=5;Draw();
            Check(farmReadings.Count==0&&farmTime==null,"In-game filter starts empty");
            seen[key]=1497;labels[key]=b.Key;
            var link=new SiteGame(key,Bee,a.Key,evidence);gameLinks[key]=link;
            evidence.Poll(born.AddSeconds(10));RecordConnection(link,1);
            Check(evidence.Connected&&!evidence.ConfirmedForStatistics&&a.Visits==visits,"Pending evidence is excluded from profile statistics");
            evidence.Poll(born.AddSeconds(16));RecordConnection(link,2);RefreshFarm();
            Check(farmReadings.Count==1&&farmReadings[0].Profile==a&&a.Visits==visits+1&&FarmKey(b)==null,"Empty in-game filter recovers and ignores manual window labels");
            link.Counter.Pause();RecordConnection(link,6);
            Check(a.ActiveSeconds==seconds,"Missing windows interrupt time intervals");
            gameLinks[key]=new SiteGame(key,Bee,b.Key,evidence);RefreshFarm();
            Check(farmReadings.Count==1&&farmReadings[0].Profile==b,"In-game filter updates when owner changes with the same count");
            seen.Remove(key);RefreshFarm();
            Check(farmReadings.Count==0&&farmTime==null,"In-game filter removes disappeared windows");
            farmDay=FarmRecord.Day(DateTime.Today.AddDays(-1));RefreshFarm();
            Check(farmDay==FarmRecord.Day(DateTime.Today),"Empty task filter still responds to midnight");
        }finally{
            seen.Remove(key);gameLinks.Remove(key);labels.Remove(key);
            usageChanged=original;a.Visits=visits;a.LastGameUtc=last;
            File.Delete(file);Directory.Delete(folder);farmFilter=0;Draw();
        }
    }
    async Task FarmTests(){
        if(!testingMode)throw new InvalidOperationException();
        var original=data;
        try{
            var now=DateTime.Today;
            var legacy=new JavaScriptSerializer().Deserialize<Profile>("{\"Name\":\"OrbitTest\"}");
            Check(legacy.Work==null&&legacy.ActiveSeconds==0&&legacy.LastGamePlace==""&&!FarmRecord.Read(legacy).Done(FarmRecord.Day(now)),"Old profiles require no catalog migration");
            var values=new FarmRecord();
            for(int j=120;j>=0;j--)values.Mark(now.AddDays(-j),true);
            values.Mark(now,true);
            Check(values.Marks.Count==90&&values.CountWeek(now)==7&&values.CountWeek(now.AddDays(1))==6,"Unique local days across months, seven day view, 90 day retention");
            values.Mark(now,false);
            Check(values.CountWeek(now)==6&&!values.Done(FarmRecord.Day(now))&&values.Done(FarmRecord.Day(now.AddDays(-1))),"Daily undo leaves previous dates intact");
            long number;
            Check(FarmRecord.Number("23 000",out number)&&number==23000&&FarmRecord.Number("999999999999999",out number)&&
                !FarmRecord.Number("1000000000000000",out number)&&!FarmRecord.Number("-5",out number)&&!FarmRecord.Number("1.0",out number),"Task counter input rejects negatives, decimal values and overflow");
            var clock=new ConnectionClock();var test=new Profile();
            var local=new DateTime(2026,1,1,18,0,0);
            Check(!clock.Observe(test,Bee,false,0,local.ToUniversalTime(),local)&&test.Visits==0&&test.ActiveSeconds==0,"A process without connection evidence earns no play time");
            foreach(double s in new[]{1d,1.3,1.9,3.01,5.01,5.01,180.0,182.0})
                clock.Observe(test,Bee,true,s,local.AddSeconds(s).ToUniversalTime(),local.AddSeconds(s));
            Check(test.Visits==1&&test.ActiveSeconds==6&&test.DaySeconds==6&&test.LastGamePlace==Bee,"Accumulate confirmed seconds only once and exclude sleep gaps");
            clock.Observe(test,Bee,false,183,local.ToUniversalTime(),local);
            clock.Observe(test,Bee,true,184,local.ToUniversalTime(),local);
            clock.Observe(test,Bee,true,186,local.ToUniversalTime(),local.Date.AddDays(1).AddSeconds(1));
            Check(test.ActiveSeconds==8&&test.DaySeconds==1&&test.Visits==1,"Midnight and uncertain evidence are handled without an extra visit");
            data=original.CopyProfiles();data.Profiles=original.Profiles.Select(p=>p.Copy()).ToList();
            var a=data.Profiles[0];var b=data.Profiles[1];var c=data.Profiles[2];
            string beforeGroup=a.Group;var pair=new[]{a,b};
            var change=FarmChange.Apply(data,pair,p=>{p.Group="Team";p.Work.Amount=4;p.Work.Task="Task";p.Work.Mark(now,true);},"local");
            var saved=Storage.Load();
            Check(saved.Profiles[0].Work.Amount==4&&saved.Profiles[1].Group=="Team"&&saved.Profiles[2].Work==null&&saved.Profiles[0].Work.Done(FarmRecord.Day(now))&&ReferenceEquals(data.Profiles[0],a),"Batch commit preserves object references and unselected profiles");
            a.ActiveSeconds=40;a.Note="Note updated";
            Check(change.Undo(data)&&!change.CanUndo(data)&&a.Work==null&&a.Group==beforeGroup&&a.ActiveSeconds==40&&Storage.Load().Profiles[0].Note=="Note updated","Revert just task and group metadata, keep newer game counters and notes");
            bool failed=false;
            try{FarmChange.Apply(data,new[]{a,a},p=>p.Work.Goal=9,"x");}catch(InvalidOperationException){failed=true;}
            Check(failed&&a.Work==null,"Duplicate batch rejected");
            failed=false;
            try{FarmChange.Apply(data,new[]{a,b.Copy()},p=>p.Work.Amount=5,"x");}catch(InvalidOperationException){failed=true;}
            Check(failed&&a.Work==null&&b.Work==null,"Reject stale batch references");
            failed=false;
            try{FarmChange.Apply(data,pair,p=>p.Work.Task="UserTest:example","x");}catch(ArgumentException){failed=true;}
            Check(failed&&a.Work==null,"Credential-like text is never persisted as a task");
            var stale=FarmChange.Apply(data,pair,p=>p.Work.Goal=10,"local");a.Group="other";
            Check(!stale.Undo(data)&&a.Group=="other"&&b.Work.Goal==10,"Group edited elsewhere invalidates undo");
            a.Group=beforeGroup;
            string root=Storage.Root;
            a.ActiveSeconds=1240;var pendingUsage=Storage.SaveUsage(data);
            failed=false;
            try{
                Storage.Root=System.IO.Path.Combine(root,"catalog.dat");
                try{FarmChange.Apply(data,pair,p=>p.Work.Goal=12,"x");}catch(IOException){failed=true;}
            }finally{Storage.Root=root;}
            Check(failed&&a.Work.Goal==10&&b.Work.Goal==10&&Storage.Load().Profiles[0].Work.Goal==10,"Failed save leaves the full batch unchanged on disk and in memory");
            await pendingUsage;
            Check(Storage.Load().Profiles[0].ActiveSeconds==1240,"Failed foreground edit retains previously queued stats save");
            Check(stale.Undo(data),"Previous good transaction remains reversible after a failed edit");
            a.Note=original.Profiles[0].Note;
            FillSampleWork(data,now);
            var csv=FarmCsv(data,pair,now);
            Check(csv.Trim().Split('\n').Length==3&&csv.Trim().Split('\n').All(row=>row.Split(';').Length==11)&&
                csv.Substring(csv.IndexOf('\n')+1).All(ch=>Char.IsDigit(ch)||ch==';'||ch=='\r'||ch=='\n')&&
                !csv.Contains(a.Name)&&!csv.Contains(a.Group)&&!csv.Contains(a.Work.Task)&&!csv.Contains(a.Key),"CSV exports only selected numeric task fields without personal text");
            notice.Text="Пример задач   ·   Все имена и значения вымышлены";
            Navigate(FarmTab);await Task.Delay(170);ExampleShot("farm.png");
            Check(farmReadings.Count==6&&farmOnline==0&&menuViewport.ScrollableHeight==0&&farmTime.Text==DurationLabel(data.Profiles.Sum(p=>p.DaySeconds)),"Farm dashboard shows six profiles and observed daily time");
            farmFilter=1;Draw();Check(farmReadings.Count==3,"Today excludes done and paused profiles");
            farmFilter=2;Draw();Check(farmReadings.Count==2,"Completed today");
            farmFilter=3;Draw();Check(farmReadings.Count==1&&farmReadings[0].Profile==c,"Needs attention filter");
            farmFilter=4;Draw();Check(farmReadings.Count==1,"Paused filter");
            farmFilter=5;Draw();Check(farmReadings.Count==0,"No fake in-game status");
            FarmConnectionTests(a,b);
            farmFilter=6;Draw();Check(farmReadings.Count==2,"Completed target filter");
            farmFilter=0;search.Text="РЮКЗАК";Check(farmReadings.Count==1,"Search by task in Russian");
            search.Clear();FarmSelection(pair);Check(marked.Count==2,"Hand off selected cards to tasks");
            await Task.Delay(100);Shot("farm-selected.png");
            search.Text=a.Name;Check(marked.Count==1&&marked.Contains(a.Key),"Narrowing results clears hidden selections");
            search.Clear();MarkFarm(pair,true);Check(a.Work.Done(farmDay)&&b.Work.Done(farmDay),"Mark a batch done today");
            UndoFarm();Check(!a.Work.Done(farmDay)&&b.Work.Done(farmDay),"Undo respects prior individual daily state");
            IncrementFarm(pair);Check(a.Work.Amount==9&&b.Work.Amount==2&&c.Work.Amount==3,"Counter actions are scoped to selection");
            UndoFarm();
            ExerciseForm(()=>EditFarm(a),f=>{
                var field=TestTree<TextBox>(f.Body).First();field.Text="Оставить ввод";
                if(!Headless)Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
                    var prompt=Application.Current.Windows.OfType<Form>().FirstOrDefault(w=>w.IsVisible&&w.Owner==f);
                    if(prompt!=null)prompt.Close();
                    else foreach(var other in Application.Current.Windows.OfType<Form>().Where(w=>w!=f&&w.IsVisible).ToArray())other.Close();
                }));
                PressForm(f,"Профиль");
                Check(f.IsVisible&&field.Text=="Оставить ввод","Declining navigation keeps unsaved task edits");
            });
            ExerciseForm(()=>EditFarm(a),f=>{
                f.Shot("farm-editor.png");var fields=TestTree<TextBox>(f.Body).ToList();
                fields[0].Text="Пример";fields[1].Text="12";fields[2].Text="20";
                TestTree<ComboBox>(f.Body).Single().SelectedIndex=2;
                PressForm(f,"Сохранить");
            });
            Check(a.Work.Task=="Пример"&&a.Work.Amount==12&&a.Work.Goal==20&&a.Work.Flag==2,"Save the task editor through the actual form");
            UndoFarm();
            ExerciseForm(()=>EditFarmBatch(pair),f=>{
                var fields=TestTree<TextBox>(f.Body).ToList();
                fields[0].Text="Групповая задача";fields[2].Text="15";
                PressForm(f,"Применить");
            });
            Check(a.Work.Goal==15&&b.Work.Goal==15&&b.Work.Amount==1&&a.Work.Amount==8&&b.Work.Task==a.Work.Task&&c.Work.Goal==6,"Batch editor keeps blank fields and untouched accounts");
            UndoFarm();
            Navigate("Группы");await Task.Delay(130);Shot("groups.png");
            Check(group==null&&MainSection(tab)=="Все аккаунты"&&cards.Children.Count==1,"Groups are an account tab");
            ExerciseForm(NewGroup,f=>{
                TestTree<TextBox>(f.Body).First().Text="Архив";
                var boxes=TestTree<CheckBox>(f.Body).ToArray();
                boxes[0].IsChecked=true;boxes[0].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                PressForm(f,"Создать");
            });
            Check(group=="Архив"&&VisibleProfiles().Count()==1,"Create a named group and open its accounts");
            UndoFarm();
            notice.Text="Демонстрация интерфейса   ·   Пример с условными никами";
            Navigate("Игры");await Task.Delay(100);ExampleShot("games.png");
            Check(data.Games.Count==original.Games.Count&&LibraryMatches(data.Games[0],a.Name).Single()==a,"Virtual featured games and profile search");
            ExerciseForm(()=>LibraryProfiles(new Game{Title="Bee Swarm Simulator",Id=Bee}),f=>f.Shot("pick-game.png"));
            ExerciseForm(Help,f=>f.Shot("help.png"));
            Navigate("Клиенты");await Task.Delay(100);Shot("clients.png");
            Check(windowActions.Visibility==Visibility.Visible&&MainSection(tab)=="В игре","Window actions are scoped to clients");
            Width=980;Height=610;await Task.Delay(220);
            Check(menuViewport.ScrollableHeight==0,"Navigation fits at minimum window height");
            Navigate(FarmTab);await Task.Delay(130);Shot("farm-small.png");
            Navigate("Игры");await Task.Delay(110);Shot("games-small.png");
            Navigate("Обзор");await Task.Delay(130);Shot("overview-small.png");
            Check(scroll.ScrollableHeight<1,"Overview fits without vertical scrolling at minimum window size");
            Navigate("Нагрузка");await Task.Delay(120);Shot("load-small.png");
            Navigate("Все аккаунты");foreach(var p in data.Profiles)marked.Add(p.Key);
            Draw();await Task.Delay(110);Shot("selected-small.png");
            Check(searchFrame.ActualWidth>=120&&menuViewport.ScrollableHeight==0,"Narrow search bar stays usable with bulk actions");
            bool priorReliable=goodSnapshot;
            data.ViewMode=2;labels["503-1234567"]=a.Key;goodSnapshot=false;Draw();UpdateLayout();
            Check(!TestTree<Button>(cards).Any(bt=>System.Windows.Automation.AutomationProperties.GetName(bt)=="На экран"),
                "An incomplete snapshot cannot focus an account from its previous label");
            goodSnapshot=true;seen["503-1234567"]=503;Draw();UpdateLayout();
            Check(TestTree<Button>(cards).Any(bt=>System.Windows.Automation.AutomationProperties.GetName(bt)=="На экран")&&
                TestTree<Button>(cards).Count(bt=>System.Windows.Automation.AutomationProperties.GetName(bt)=="Выбрать другую игру")==5,"Compact active profile gets a focus action without duplicate play buttons");
            data.ViewMode=0;labels.Clear();seen.Remove("503-1234567");goodSnapshot=priorReliable;
            Navigate("Группы");await Task.Delay(110);Shot("groups-small.png");
            Navigate("В игре");await Task.Delay(100);Shot("play-empty.png");
            Navigate("Клиенты");await Task.Delay(100);Shot("clients-small.png");
            Check(sessions.Count==0&&seen.Count==0&&gameLinks.Count==0,"All UI flows isolated from websites and real games");
            data.Profiles.Clear();
            for(int i=0;i<1000;i++)data.Profiles.Add(new Profile{Name="Player_"+i,Group="Group"+i%8});
            Navigate(FarmTab);page=19;Draw();
            Check(farmReadings.Count==50&&page==19&&menuViewport.ScrollableHeight==0,"Thousand profile task pages keep the sidebar fixed");
        }finally{
            lastFarmChange=null;farmOrder=0;farmFilter=0;
            data=original;Width=1210;Height=812;Save();Navigate("Все аккаунты");
        }
        await Task.Delay(170);
    }
}
