using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// A single short-lived launch session. Only this queue can request another Player.
// Never join a previous manager's session or modify an already running process.
internal sealed class PartySession : IDisposable {
    Mutex first,second;
    bool Active {get{return first!=null&&second!=null;}}
    readonly int size;
    string[] prior=new string[0];
    int issued;
    PartySession(int total){size=total;}
    public static PartySession Open(int total){
        if(total<2||total>Orbit.GroupLimit||Orbit.Isolated)throw new InvalidOperationException("Нужны 2–"+Orbit.GroupLimit+" профилей и обычный режим.");
        var session=new PartySession(total);
        try{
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
    void Enable(){
        if(Orbit.Isolated)throw new InvalidOperationException("Управление Player отключено в изолированном режиме.");
        if(Active)return;
        Players.RequireFreePlayer();
        try{
            bool a,b;
            first=new Mutex(true,"ROBLOX_singletonMutex",out a);
            second=new Mutex(true,"ROBLOX_singletonEvent",out b);
            if(!a||!b)throw new Exception("Предыдущий сеанс ещё работает. Запуск группы отменён.");
        }catch(WaitHandleCannotBeOpenedException){
            Dispose();throw new Exception("Roblox ещё работает в фоне. Закройте его через значок в трее и повторите.");
        }catch{Dispose();throw;}
    }
    public void Dispose(){
        if(second!=null)second.Dispose();if(first!=null)first.Dispose();first=second=null;
    }
}
