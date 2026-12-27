using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using Microsoft.Win32;

partial class Orbit {
    sealed class FarmReading {
        internal Profile Profile;
        internal TextBlock State,Progress;
    }
    readonly List<FarmReading> farmReadings=new List<FarmReading>();
    static readonly string[] farmStates={"Обычный","Проверить","Пауза"};
    static readonly string[] farmFilters={"Все статусы","Осталось сегодня","Готово сегодня","Проверить","На паузе","В игре","Цель достигнута","Без задачи"};
    static readonly string[] farmOrders={"По группе","По имени","Сначала срочные","По прогрессу","По времени в игре"};
    int farmFilter,farmOrder,farmDay,farmOnline;
    TextBlock farmTime;
    string farmSignature="";
    static string DurationLabel(long seconds){
        if(seconds<60)return seconds+" с";
        if(seconds<3600)return seconds/60+" мин";
        return seconds/3600+" ч "+seconds%3600/60+" мин";
    }
    static string ShortQuantity(long n){
        if(n<10000)return n.ToString("N0",CultureInfo.GetCultureInfo("ru-RU"));
        string[] units={""," тыс."," млн"," млрд"," трлн"};
        double x=n;int i=0;
        while(x>=1000&&i<units.Length-1){x/=1000;i++;}
        return x.ToString("0.#",CultureInfo.GetCultureInfo("ru-RU"))+units[i];
    }
    bool MatchesFarm(Profile p,int date,string q){
        var work=FarmRecord.Read(p);
        if(q.Length>0&&(p.Name+" "+GroupLabel(p.Group)+" "+work.Task).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)return false;
        switch(farmFilter){
            case 1:return work.Flag!=2&&!work.Done(date);
            case 2:return work.Done(date);
            case 3:return work.Flag==1;
            case 4:return work.Flag==2;
            case 5:return FarmConfirmed(FarmKey(p));
            case 6:return work.Complete();
            case 7:return String.IsNullOrWhiteSpace(work.Task);
            default:return true;
        }
    }
    List<Profile> FarmRows(int day){
        string query=search.Text.Trim();
        var rows=data.Profiles.Where(p=>MatchesFarm(p,day,query));
        var byName=StringComparer.OrdinalIgnoreCase;
        switch(farmOrder){
            case 1:return rows.OrderBy(p=>p.Name,byName).ToList();
            case 2:return rows.OrderBy(p=>FarmRecord.Read(p).Flag==1?0:FarmRecord.Read(p).Flag==2?3:FarmRecord.Read(p).Done(day)?2:1).ThenBy(p=>p.Name,byName).ToList();
            case 3:return rows.OrderByDescending(p=>p.Work!=null&&p.Work.Goal>0?1d*p.Work.Amount/p.Work.Goal:-1d).ThenBy(p=>p.Name,byName).ToList();
            case 4:return rows.OrderByDescending(p=>p.ActiveSeconds).ThenBy(p=>p.Name,byName).ToList();
            default:return rows.OrderBy(p=>String.IsNullOrEmpty(p.Group)).ThenBy(p=>p.Group,byName).ThenByDescending(p=>p.Star).ThenBy(p=>p.Name,byName).ToList();
        }
    }
    void FarmSelection(IEnumerable<Profile> profiles){
        var keys=profiles.Select(p=>p.Key).ToList();Navigate(FarmTab);
        marked.UnionWith(keys);Draw();
    }
    // The verified launch determines the account, regardless of an editable window caption.
    string FarmKey(Profile profile){
        foreach(var entry in gameLinks)if(entry.Value.Owner==profile.Key&&seen.ContainsKey(entry.Key))return entry.Key;
        var label=LinkedKey(profile);
        return label!=null&&!gameLinks.ContainsKey(label)?label:null;
    }
    bool FarmConfirmed(string key){
        SiteGame link;
        return key!=null&&seen.ContainsKey(key)&&gameLinks.TryGetValue(key,out link)&&link.Evidence.ConfirmedForStatistics;
    }
    string OnlineSet(out int count){
        var items=gameLinks.Where(x=>FarmConfirmed(x.Key)&&!String.IsNullOrEmpty(x.Value.Owner))
            .Select(x=>x.Value.Owner).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToList();
        count=items.Count;return String.Join("|",items);
    }
    void RefreshFarm(){
        if(tab!=FarmTab)return;
        int date=FarmRecord.Day(DateTime.Today),count;
        string users=OnlineSet(out count);
        if(date!=farmDay||users!=farmSignature){Draw();return;}
        if(farmTime==null)return;
        farmTime.Text=DurationLabel(data.Profiles.Sum(p=>TodayPlay(p,date)));
        foreach(var entry in farmReadings){
            var p=entry.Profile;
            var key=FarmKey(p);bool online=FarmConfirmed(key);
            if(entry.Progress!=null)entry.Progress.Text=p.Visits>0?"В игре   "+DurationLabel(p.ActiveSeconds):"Цель не задана";
            PlayReading sample=new PlayReading();
            string resources="";
            if(key!=null&&playReadings.TryGetValue(key,out sample))
                resources="   ·   "+(sample.Cpu<0?"…":sample.Cpu.ToString("0.#")+"%")+"   ·   "+GB(sample.PrivateMB??sample.MemoryMB);
            entry.State.Text=(online?"В игре":ServerLost(key)?"Связь потеряна":key!=null?"Окно Player":GroupLabel(p.Group))+resources;
            entry.State.Foreground=B(online?Mint:ServerLost(key)?"#FFA7AE":Muted);
            entry.State.ToolTip=entry.State.Text+(sample.MemoryMB>0?"\n"+sample.MemoryHint:"")+"\nВ игре сегодня   "+DurationLabel(TodayPlay(p,date))+"\nВсего   "+DurationLabel(p.ActiveSeconds);
        }
    }
    void FarmOptions(bool sort){
        var f=new Form(this,sort?"Сортировка":"Фильтр задач",sort?"Выберите порядок карточек.":"Поиск по тексту сохранится.");
        var list=sort?farmOrders:farmFilters;
        for(int i=0;i<list.Length;i++){
            int index=i;
            var b=Btn(list[i],delegate{
                if(sort)farmOrder=index;else farmFilter=index;
                f.Close();page=0;scroll.ScrollToTop();Draw();
            },(sort?farmOrder:farmFilter)==index?"#413660":Line);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;Gap(f.Body,b,7);
        }
        f.ShowDialog();
    }
    void ExportFarm(IList<Profile> rows){
        var picker=new SaveFileDialog{FileName="Orbit-Tasks-"+DateTime.Now.ToString("yyyy-MM-dd")+".csv",DefaultExt=".csv",
            Filter="CSV (*.csv)|*.csv",Title="Отчёт без имён и текста задач   ·   "+rows.Count+" профилей",OverwritePrompt=true,AddExtension=true};
        if(picker.ShowDialog(this)!=true)return;
        if(!String.Equals(System.IO.Path.GetExtension(picker.FileName),".csv",StringComparison.OrdinalIgnoreCase)){
            Warn("Выберите файл с расширением .csv");return;
        }
        File.WriteAllText(picker.FileName,FarmCsv(data,rows,DateTime.Today),new UTF8Encoding(true));
        notice.Text="Отчёт сохранён без ников, групп, заметок и текста задач. Строк   "+rows.Count;
    }
    void FarmLinks(StackPanel right){
        var undo=IconButton("\uE7A7","Отменить последнее изменение в задачах или группах",UndoFarm,"Transparent",Muted);
        undo.IsEnabled=lastFarmChange!=null&&lastFarmChange.CanUndo(data);
        if(undo.IsEnabled)undo.ToolTip="Отменить  ·  "+lastFarmChange.Title;
        right.Children.Add(undo);
        var export=LabelButton("\uE896","CSV",delegate{
            var rows=FarmRows(FarmRecord.Day(DateTime.Today));
            if(marked.Count>0)rows.RemoveAll(p=>!marked.Contains(p.Key));
            if(rows.Count==0){Warn("Нет карточек для отчёта.");return;}
            ExportFarm(rows);
        },"Transparent",Muted);
        export.ToolTip="Сохранить выбранные карточки или текущую выборку без ников и текста задач";
        export.Padding=new Thickness(9,5,9,5);
        right.Children.Add(export);
    }
    FrameworkElement FarmMetric(string icon,string caption,TextBlock count,string shade,string help){
        var symbol=Box(Icon(icon,16,shade),"#27293A",8,9);symbol.VerticalAlignment=VerticalAlignment.Center;
        var info=Col(T(caption,12,Muted),count);((FrameworkElement)info.Children[1]).Margin=new Thickness(0,0,0,0);
        var holder=new DockPanel();symbol.Margin=new Thickness(0,0,11,0);Put(holder,symbol,Dock.Left);holder.Children.Add(info);
        var frame=Framed(holder,PanelBg,0,11);frame.Padding=new Thickness(12,9,11,9);frame.Margin=new Thickness(4,0,4,0);
        frame.ToolTip=help;return frame;
    }
    void FarmSummary(int date){
        var all=data.Profiles;
        int ready=all.Count(p=>p.Work!=null&&p.Work.Done(date));
        int urgent=all.Count(p=>p.Work!=null&&p.Work.Flag==1);
        int goals=all.Count(p=>p.Work!=null&&p.Work.Goal>0);
        int met=all.Count(p=>p.Work!=null&&p.Work.Complete());
        var metrics=new UniformGrid{Columns=4};
        metrics.Children.Add(FarmMetric("\uE73E","Сегодня",T(ready+" / "+all.Count,18,White,true),Mint,"Отмечено за сегодня по всем профилям. Новый день начинается в полночь по местному времени."));
        metrics.Children.Add(FarmMetric("\uE7C1","Цели",T(met+" / "+goals,18,White,true),Accent,"Достигнутые числовые цели среди всех заданных."));
        metrics.Children.Add(FarmMetric("\uE7BA","Проверить",T(urgent.ToString(),18,urgent>0?"#FFCA89":White,true),"#FFCA89","Карточки, которые вы пометили для проверки вручную."));
        farmTime=T("—",18,White,true);
        metrics.Children.Add(FarmMetric("\uE823","В игре сегодня",farmTime,"#8CC9FF","Сумма времени подтверждённых сеансов с запуска через Orbit. Отключённый менеджер и сон компьютера не учитываются."));
        metrics.Margin=new Thickness(-4,0,-4,12);cards.Children.Add(metrics);
    }
    FrameworkElement MarkWeek(FarmRecord work,DateTime local){
        var line=Row();var desc=new List<string>();
        for(int n=6;n>=0;n--){
            var date=local.AddDays(-n);bool done=work.Done(FarmRecord.Day(date));
            var cell=Box(null,done?Mint:"#35394C",0,3);
            cell.Height=cell.Width=9;cell.Margin=new Thickness(0,0,3,0);
            if(n==0){cell.BorderBrush=B(done?"#C1FFED":"#9381CC");cell.BorderThickness=new Thickness(1);}
            line.Children.Add(cell);
            desc.Add(date.ToString("dd.MM")+"   "+(done?"Готово":"Без отметки"));
        }
        var result=Col(T("7 дней   ·   "+work.CountWeek(local),11,Muted),line);
        result.ToolTip=String.Join("\n",desc);return result;
    }
    static Grid FarmBar(FarmRecord w){
        var bar=new Grid{Height=4};
        double ratio=w.Goal>0?Math.Min(1d,(double)w.Amount/w.Goal):0;
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});
        var baseTrack=Box(null,"#303346",0,2);Grid.SetColumnSpan(baseTrack,2);bar.Children.Add(baseTrack);
        if(ratio>0)bar.Children.Add(Box(null,w.Complete()?Mint:Accent,0,2));
        return bar;
    }
    void FarmRow(Profile p,DateTime local){
        var work=FarmRecord.Read(p);bool ready=work.Done(farmDay),chosen=marked.Contains(p.Key);
        var check=Mark(p,chosen);
        var user=T("@"+p.Name,14,White,true);user.ToolTip=user.Text;var state=T("",12,Muted);
        var identity=Col(user,state);state.Margin=new Thickness(0,2,0,0);
        var reading=new FarmReading{Profile=p,State=state};farmReadings.Add(reading);
        var left=Row(check,Avatar(p,34));left.Margin=new Thickness(0,0,11,0);
        var profile=new DockPanel();Put(profile,left,Dock.Left);profile.Children.Add(identity);
        profile.Margin=new Thickness(0,0,12,0);
        var task=T(String.IsNullOrWhiteSpace(work.Task)?"Добавить задачу":work.Task,13,
            String.IsNullOrWhiteSpace(work.Task)?Accent:White,true);
        var detail=new DockPanel();
        if(work.Flag!=0){
            var badge=T(work.Flag==2?"Пауза":"Проверить",11,work.Flag==2?"#A5BEFB":"#FFC483",true);
            badge.Margin=new Thickness(0,0,8,0);Put(detail,badge,Dock.Left);
        }
        string progress=work.Goal>0?ShortQuantity(work.Amount)+" / "+ShortQuantity(work.Goal):
            work.Amount>0?"Счётчик   "+ShortQuantity(work.Amount):p.Visits>0?"В игре   "+DurationLabel(p.ActiveSeconds):"Цель не задана";
        var label=T(progress,12,work.Complete()?Mint:Muted);
        if(work.Goal==0&&work.Amount==0)reading.Progress=label;
        detail.Children.Add(label);
        var desc=Col(task,detail);detail.Margin=new Thickness(0,2,0,0);
        if(work.Goal>0){var bar=FarmBar(work);bar.Margin=new Thickness(0,4,5,0);desc.Children.Add(bar);}
        var editor=Btn("",()=>EditFarm(p),"Transparent");editor.Content=desc;editor.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        editor.ToolTip=task.Text+"\nПрогресс   "+work.Amount+(work.Goal>0?" / "+work.Goal:"")+"\nИзменить задачу и статус";
        AutomationProperties.SetName(editor,"Задача @"+p.Name);
        editor.Padding=new Thickness(5,2,6,2);editor.Margin=new Thickness(0,0,10,0);
        var plus=Btn("+1",()=>IncrementFarm(new[]{p}),"#302942","#D2C4FF");plus.ToolTip="Увеличить счётчик на один";
        plus.IsEnabled=work.Amount<FarmRecord.Max;plus.Padding=new Thickness(8,6,8,6);
        var done=IconButton("\uE73E",ready?"Снять отметку за сегодня":"Выполнено сегодня",
            ()=>MarkFarm(new[]{p},!ready),ready?"#21473F":Line,ready?Mint:Muted,14);
        var edit=IconButton("\uE70F","Задача и статистика @"+p.Name,()=>EditFarm(p),"Transparent",Muted,15);
        var actions=Row(plus,done,edit);
        var grid=new Grid();
        foreach(double w in new[]{1.12,1.0,98,118})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=w<10?new GridLength(w,GridUnitType.Star):new GridLength(w)});
        int i=0;
        foreach(var child in new FrameworkElement[]{profile,editor,MarkWeek(work,local),actions}){
            Grid.SetColumn(child,i++);grid.Children.Add(child);
        }
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        var card=Framed(grid,chosen?"#242136":PanelBg,0,11,chosen?"#7761BA":"#282B39");
        card.Padding=new Thickness(12,8,9,8);Gap(cards,card,0,6);
    }
    void FarmPage(){
        var local=DateTime.Today;farmDay=FarmRecord.Day(local);farmSignature=OnlineSet(out farmOnline);farmTime=null;
        var rows=FarmRows(farmDay);
        marked.IntersectWith(rows.Select(p=>p.Key));
        var selected=rows.Where(p=>marked.Contains(p.Key)).ToList();
        sub.Text=local.ToString("d MMMM",CultureInfo.GetCultureInfo("ru-RU"))+"    ·    Показано "+rows.Count+" из "+data.Profiles.Count+"    ·    В игре "+farmOnline;
        var filterButton=Btn(farmFilters[farmFilter]+"  ⌄",()=>FarmOptions(false));
        var sort=IconButton("\uE8CB","Сортировка   ·   "+farmOrders[farmOrder],()=>FarmOptions(true),Line,White);
        var choose=Btn(marked.Count==rows.Count&&rows.Count>0?"Снять выбор":"Выбрать все",delegate{
            if(marked.Count==rows.Count)marked.Clear();else foreach(var p in rows)marked.Add(p.Key);
            Draw();
        });choose.IsEnabled=rows.Count>0;
        var actions=Row(filterButton,sort,choose);
        actions.Margin=new Thickness(9,0,0,0);AttachSearch(actions);
        if(data.Profiles.Count==0){Empty("Пока нет аккаунтов","Добавьте свои профили и назначьте им задачи.","Добавить аккаунт",Add);return;}
        if(rows.Count==0){Empty("Нет совпадений","Измените фильтр или запрос.","Показать все",()=>Navigate(FarmTab));return;}
        if(selected.Count>0){
            var bulk=Row(Btn("Готово",()=>MarkFarm(selected,true),"#21473F",Mint),Btn("Снять отметку",()=>MarkFarm(selected,false)),
                Btn("+1",()=>IncrementFarm(selected)),Btn("Изменить",()=>EditFarmBatch(selected),"#6952DF"));
            var panel=Framed(Split(T("Выбрано   "+selected.Count,14,White,true),bulk),"#1F1C32",10,10,"#42395F");
            Gap(cards,panel,0,12);
        }else FarmSummary(farmDay);
        int pages=(rows.Count+pageSize-1)/pageSize;page=Math.Max(0,Math.Min(page,pages-1));
        if(pages>1)Gap(cards,Row(Btn("←",delegate{page--;scroll.ScrollToTop();Draw();}),T((page+1)+" / "+pages,13,Muted),
            Btn("→",delegate{page++;scroll.ScrollToTop();Draw();})),0,9);
        if(farmTime==null)farmTime=T("");
        foreach(var p in rows.Skip(page*pageSize).Take(pageSize))FarmRow(p,local);
        RefreshFarm();
    }
}
