using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// This is local, manually entered information. It contains no Roblox account or session credentials.
public sealed class FarmRecord {
    public string Task="";
    public int Flag;
    public long Amount,Goal;
    public List<int> Marks=new List<int>();
    internal const long Max=999999999999999L;
    internal static int Day(DateTime local){return local.Year*10000+local.Month*100+local.Day;}
    internal static FarmRecord Read(Profile p){return p.Work??new FarmRecord();}
    internal FarmRecord Copy(){
        var x=(FarmRecord)MemberwiseClone();
        x.Marks=Marks==null?new List<int>():new List<int>(Marks);
        return x;
    }
    internal bool Done(int day){return Marks!=null&&Marks.Contains(day);}
    internal bool Complete(){return Goal>0&&Amount>=Goal;}
    internal void Mark(DateTime date,bool done){
        int day=Day(date),cutoff=Day(date.AddDays(-89));
        if(Marks==null)Marks=new List<int>();
        Marks.RemoveAll(d=>d==day||d<cutoff);
        if(done)Marks.Add(day);
        Marks=Marks.Distinct().OrderByDescending(d=>d).Take(90).ToList();
    }
    internal bool Valid(){
        return Task!=null&&Task.Length<=80&&!Storage.Sensitive(Task)&&Task.IndexOfAny(new[]{'\n','\r'})<0&&
            Flag>=0&&Flag<=2&&Amount>=0&&Goal>=0&&Amount<=Max&&Goal<=Max;
    }
    internal static bool Number(string raw,out long value){
        string v=(raw??"").Trim().Replace(" ","").Replace("\u00A0","").Replace("\u202F","");
        value=0;return v==""||(long.TryParse(v,NumberStyles.None,CultureInfo.InvariantCulture,out value)&&value<=Max);
    }
    internal int CountWeek(DateTime now){
        int n=0;for(int i=0;i<7;i++)if(Done(Day(now.AddDays(-i))))n++;return n;
    }
}

// Commit a batch once. Keep references held by cards, queues and WebView windows valid.
// Undo restores only task metadata and group, never current game counters, profile notes or sessions.
internal sealed class FarmChange {
    sealed class Revision {
        internal Profile Source,Before,After;
    }
    readonly List<Revision> revisions=new List<Revision>();
    public string Title;
    int Count {get{return revisions.Count;}}
    internal bool CanUndo(Catalog db){
        var active=new HashSet<Profile>(db.Profiles);
        return Count>0&&revisions.All(r=>active.Contains(r.Source)&&r.Source.Key==r.After.Key&&
            r.Source.Group==r.After.Group&&ReferenceEquals(r.Source.Work,r.After.Work));
    }
    static void CopyFields(Profile real,Profile from){real.Group=from.Group;real.Work=from.Work;}
    static void Write(Catalog db){
        try{Storage.Save(db);}catch(Exception e){throw new IOException("Не удалось сохранить изменения. Проверьте доступ к каталогу и свободное место.",e);}
    }
    internal static FarmChange Apply(Catalog db,IList<Profile> list,Action<Profile> edit,string title){
        if(list==null||list.Count==0||list.Any(p=>p==null)||list.Distinct().Count()!=list.Count)
            throw new InvalidOperationException("Проверьте выбранные карточки.");
        var next=db.CopyProfiles();
        var result=new FarmChange{Title=title};
        var positions=new Dictionary<Profile,int>();
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<db.Profiles.Count;i++){
            var each=db.Profiles[i];Guid key;
            if(each==null||!Guid.TryParseExact(each.Key,"N",out key)||key==Guid.Empty||!keys.Add(each.Key))
                throw new InvalidOperationException("Ошибка идентификатора карточки. Изменения отменены.");
            positions.Add(each,i);
        }
        foreach(var p in list){
            int index;
            if(!positions.TryGetValue(p,out index))throw new InvalidOperationException("Состав группы изменился. Выберите аккаунты ещё раз.");
            var edited=p.Copy();
            edited.Work=FarmRecord.Read(p).Copy();
            edit(edited);
            if(edited.Work==null||!edited.Work.Valid()||edited.Group==null||edited.Group.Length>40||
                (edited.Group!=p.Group&&Storage.Sensitive(edited.Group)))throw new ArgumentException("Проверьте значения и уберите из текста данные входа.");
            var staged=p.Copy();CopyFields(staged,edited);
            next.Profiles[index]=staged;
            result.revisions.Add(new Revision{Source=p,Before=p.Copy(),After=staged});
        }
        Write(next);
        foreach(var r in result.revisions)CopyFields(r.Source,r.After);
        return result;
    }
    internal bool Undo(Catalog db){
        if(!CanUndo(db))return false;
        var next=db.CopyProfiles();
        foreach(var r in revisions){
            var restored=r.Source.Copy();CopyFields(restored,r.Before);
            next.Profiles[next.Profiles.IndexOf(r.Source)]=restored;
        }
        Write(next);
        foreach(var r in revisions)CopyFields(r.Source,r.Before);
        revisions.Clear();return true;
    }
}

// Track only a fresh confirmed connection and elapsed intervals actually observed by Orbit.
// A suspended or excessively late timer must not invent idle hours.
internal sealed class ConnectionClock {
    double last=-1,rest;
    bool started;
    internal void Pause(){last=-1;rest=0;}
    internal bool Observe(Profile p,string place,bool connected,double monotonic,DateTime utc,DateTime local){
        if(!connected||p==null||monotonic<0){Pause();return false;}
        bool changed=false;
        if(!started){
            started=true;
            if(p.Visits<int.MaxValue)p.Visits++;
            p.LastGameUtc=utc;p.LastGamePlace=place;changed=true;
        }
        int day=FarmRecord.Day(local);
        if(day!=p.LastActiveDay){
            p.DaySeconds=0;p.LastActiveDay=day;changed=true;
        }
        double delta=monotonic-last;
        if(last>=0&&delta>0&&delta<=6){
            rest+=delta;
            int seconds=(int)rest;rest-=seconds;
            if(seconds>0){
                p.ActiveSeconds+=seconds;
                p.DaySeconds+=Math.Min(seconds,(int)local.TimeOfDay.TotalSeconds);
                changed=true;
            }
        }
        last=monotonic;return changed;
    }
}
partial class Orbit {
    double usageDue;
    bool usageChanged;
    FarmChange lastFarmChange;
    void RecordConnection(SiteGame link,double now){
        if(String.IsNullOrEmpty(link.Owner))return;
        var owner=data.Profiles.FirstOrDefault(p=>p.Key==link.Owner);
        var utc=DateTime.UtcNow;
        if(link.Counter.Observe(owner,link.Place,link.Evidence.ConfirmedForStatistics,now,utc,utc.ToLocalTime()))usageChanged=true;
    }
    void CheckpointUsage(double now){
        if(!usageChanged||now<usageDue&&gameLinks.Count>0)return;
        usageChanged=false;usageDue=now+60;SaveUsage();
    }
    bool ChangeFarm(IList<Profile> list,Action<Profile> action,string message){
        try{lastFarmChange=FarmChange.Apply(data,list,action,message);}
        catch(Exception ex){Warn(ex.Message);return false;}
        notice.Text=message+"   ·   "+list.Count+"   ·   Отменить можно в «Ферме»";
        Draw();return true;
    }
    void UndoFarm(){
        if(lastFarmChange==null||!lastFarmChange.Undo(data)){
            notice.Text="Карточки изменились. Отмена недоступна.";
        }else notice.Text="Последнее изменение отменено.";
        lastFarmChange=null;Draw();
    }
    static long TodayPlay(Profile p,int date){return p.LastActiveDay==date?p.DaySeconds:0;}
    static string FarmCsv(Catalog db,IEnumerable<Profile> profiles,DateTime today){
        int date=FarmRecord.Day(today);
        var lines=new StringBuilder("slot;local_date;status;done_today;done_last_7_days;amount;goal;goal_reached;launches;seconds_today;seconds_total\r\n");
        var set=new HashSet<Profile>(profiles);
        for(int i=0;i<db.Profiles.Count;i++){
            var p=db.Profiles[i];if(!set.Contains(p))continue;
            var w=FarmRecord.Read(p);
            // Only numeric columns. No nicknames, profile keys, notes, descriptions, places or site data.
            lines.AppendLine(String.Join(";",new long[]{i+1,date,w.Flag,w.Done(date)?1:0,w.CountWeek(today),w.Amount,w.Goal,
                w.Complete()?1:0,p.Visits,TodayPlay(p,date),p.ActiveSeconds}.Select(v=>v.ToString(CultureInfo.InvariantCulture))));
        }
        return lines.ToString();
    }
}
