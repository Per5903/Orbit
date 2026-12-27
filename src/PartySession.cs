using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// A single short-lived launch session. Only this queue can request another Player.
// The app's own instance lock serializes Orbit. A pair of compatibility
// markers is not evidence that a Player exists. Never adopt a running Player.
internal sealed class PartySession : IDisposable {
    Mutex first,second;
    bool Active {get{return first!=null&&second!=null;}}
    readonly int size;
    string[] prior=new string[0];
    int issued;
    PartySession(int total){size=total;}
    readonly Dictionary<string,Version> builds=new Dictionary<string,Version>();
    internal Version BuildFor(string key){
        Version value;return key!=null&&builds.TryGetValue(key,out value)?value:null;
    }
    public static PartySession Open(int total,Dictionary<string,Version> selected=null){
        if(total<2||total>Orbit.GroupLimit||Orbit.Isolated)throw new InvalidOperationException("Нужны 2–"+Orbit.GroupLimit+" профилей и обычный режим.");
        var session=new PartySession(total);
        try{
            if(selected!=null)foreach(var pair in selected)session.builds.Add(pair.Key,pair.Value);
            session.Enable();
            Players.RequireFreePlayer();
            return session;
        }catch{session.Dispose();throw;}
    }
    internal static bool Matches(bool complete,int background,int index,int total,string[] expected,string[] current){
        return complete&&background==0&&total>=2&&total<=Orbit.GroupLimit&&index>=0&&index<total&&
            expected!=null&&expected.Length==index&&current!=null&&current.Length==index&&
            expected.All(LaunchFlight.Strong)&&expected.Distinct().Count()==index&&
            new HashSet<string>(expected).SetEquals(current);
    }
    public bool CanStart(int index,string[] expected,string[] current){
        return Active&&issued==index&&prior.SequenceEqual(expected??new string[0])&&Matches(true,0,index,size,expected,current);
    }
    public void Reserve(){
        if(Orbit.Isolated||!Active||prior.Length!=issued)throw new InvalidOperationException("Шаг больше не активен.");
        using(var actual=Players.Capture()){
            if(!Matches(actual.Complete,actual.WithoutWindow.Length,issued,size,prior,actual.Windows.Select(LoadMeter.Key).ToArray()))
                throw new InvalidOperationException("Состав окон изменился. Запуск остановлен.");
        }
        issued++;
    }
    public void Accept(string key,string[] now){
        if(!Active||issued!=prior.Length+1||!LaunchFlight.Strong(key)||LaunchFlight.Candidate(prior,now)!=key)
            throw new InvalidOperationException("Не удалось подтвердить новое окно группы.");
        prior=now.ToArray();
    }
    internal static bool ConsistentStart(bool firstCreated,bool secondCreated){
        return firstCreated==secondCreated;
    }
    void Enable(){
        if(Orbit.Isolated)throw new InvalidOperationException("Управление Player отключено в изолированном режиме.");
        if(Active)return;
        Players.RequireFreePlayer();
        try{
            bool a,b;
            first=new Mutex(true,"ROBLOX_singletonMutex",out a);
            second=new Mutex(true,"ROBLOX_singletonEvent",out b);
            // External launchers can keep both markers alive with zero Players.
            // Never wait on or release another owner's mutex. Only close our
            // references. Open() rechecks all live and tray Players afterwards.
            if(!ConsistentStart(a,b))throw new Exception("Обнаружен незавершённый сеанс. Запуск группы отменён.");
        }catch(WaitHandleCannotBeOpenedException){
            Dispose();throw new Exception("Roblox ещё работает в фоне. Закройте его через значок в трее и повторите.");
        }catch{Dispose();throw;}
    }
    public void Dispose(){
        builds.Clear();if(second!=null)second.Dispose();if(first!=null)first.Dispose();first=second=null;
    }
}
