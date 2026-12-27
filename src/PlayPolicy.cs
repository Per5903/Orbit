using System;
using System.Collections.Generic;
using System.Globalization;

// Pure policy. The caller owns the clock, window detection and all OS changes.
// Evaluate on a complete snapshot and apply the desired state idempotently.
sealed class PlayPolicy {
    public const double MinimizedDelay=4.0,VisibleDelay=8.0;
    const double MaxGap=30.0;

    public sealed class Window {
        public readonly string Key;
        public readonly bool Minimized;
        public Window(string key,bool minimized){Key=key;Minimized=minimized;}
    }

    public sealed class Decision {
        public readonly bool Economize,Protected,LowerMemory;
        public readonly int SharedCpu;
        public readonly string Reason;
        internal Decision(string reason,bool protect=false,bool economize=false,bool minimized=false,int sharedCpu=0){
            Reason=reason;Protected=protect;
            Economize=!protect&&economize;
            LowerMemory=Economize&&minimized;
            SharedCpu=Economize?sharedCpu:0;
        }
    }

    sealed class State {
        public bool Eligible,Minimized,Economized;
        public double Since;
    }
    readonly Dictionary<string,State> states=new Dictionary<string,State>(StringComparer.Ordinal);
    string lastForeground;
    double previousTime=-1;

    public void Reset(){
        states.Clear();lastForeground=null;previousTime=-1;
    }

    static int Budget(int requested,int logical){
        return logical>1&&logical<=64&&requested>0&&requested<logical?requested:0;
    }

    // Intersect with ONE shared logical-processor pool, never widen a task's mask.
    // If the intersection is empty, the process must retain its existing mask.
    public static long RestrictMask(long original,int backgroundCpu,int logicalCpu){
        int n=Budget(backgroundCpu,logicalCpu);
        if(n==0||original==0)return original;
        ulong pool=((1UL<<n)-1UL)<<(logicalCpu-n);
        long limited=original&unchecked((long)pool);
        return limited==0?original:limited;
    }

    // A bare PID cannot distinguish a new process after Windows reuses its ID.
    static bool Identity(string key,out int pid){
        pid=0;
        if(String.IsNullOrEmpty(key))return false;
        int dash=key.IndexOf('-');
        long born;
        return dash>0&&dash<key.Length-1&&
            Int32.TryParse(key.Substring(0,dash),NumberStyles.None,CultureInfo.InvariantCulture,out pid)&&pid>0&&
            Int64.TryParse(key.Substring(dash+1),NumberStyles.None,CultureInfo.InvariantCulture,out born)&&born>0;
    }

    public Dictionary<string,Decision> Evaluate(IEnumerable<Window> windows,string foregroundKey,string primaryKey,
        bool enabled,int backgroundCpu,int logicalCpu,double nowSeconds,string returning=null,bool minimizedOnly=false){
        var result=new Dictionary<string,Decision>(StringComparer.Ordinal);
        if(windows==null){Reset();return result;}
        var snapshot=new Dictionary<string,Window>(StringComparer.Ordinal);
        var uncertain=new HashSet<string>(StringComparer.Ordinal);
        var pids=new Dictionary<int,string>();
        foreach(var w in windows){
            if(w==null||w.Key==null)continue;
            int pid;string first;
            if(!Identity(w.Key,out pid))uncertain.Add(w.Key);
            else if(pids.TryGetValue(pid,out first)){uncertain.Add(first);uncertain.Add(w.Key);}
            else pids.Add(pid,w.Key);
            snapshot[w.Key]=w;
        }
        bool validTime=nowSeconds>=0&&!Double.IsInfinity(nowSeconds);
        if(!enabled||!validTime||snapshot.Count==0){
            Reset();
            foreach(var key in snapshot.Keys)result[key]=new Decision(enabled?"Нет данных о времени":"Режим выключен");
            return result;
        }
        if(previousTime>=0&&(nowSeconds<previousTime||nowSeconds-previousTime>MaxGap))Reset();
        previousTime=nowSeconds;
        foreach(string key in new List<string>(states.Keys))
            if(!snapshot.ContainsKey(key)||uncertain.Contains(key))states.Remove(key);

        Window front=null,primary=null,last=null;
        if(!String.IsNullOrEmpty(foregroundKey)&&!uncertain.Contains(foregroundKey))
            snapshot.TryGetValue(foregroundKey,out front);
        if(!String.IsNullOrEmpty(primaryKey)&&!uncertain.Contains(primaryKey))
            snapshot.TryGetValue(primaryKey,out primary);
        if(front!=null)lastForeground=front.Key;
        if(lastForeground!=null&&(!snapshot.TryGetValue(lastForeground,out last)||
            uncertain.Contains(lastForeground)||last.Minimized)){
            lastForeground=null;last=null;
        }

        // A foreground app outside Roblox doesn't nominate another game.
        // No trusted visible lead means every visible Player stays unrestricted.
        bool unknownFocus=!String.IsNullOrEmpty(foregroundKey)&&front==null;
        bool visibleLead=last!=null||(primary!=null&&!primary.Minimized);
        int budget=Budget(backgroundCpu,logicalCpu);
        foreach(var w in snapshot.Values){
            string key=w.Key;
            if(uncertain.Contains(key)){
                result[key]=new Decision("Не удалось определить процесс",true);continue;
            }
            State s;
            if(!states.TryGetValue(key,out s)){s=new State();states.Add(key,s);}
            bool restored=s.Minimized&&!w.Minimized;
            bool minimizedNow=!s.Minimized&&w.Minimized;
            s.Minimized=w.Minimized;
            string protect=w==front?"В фокусе":key==returning?"Возврат без ограничений":w==primary?"Главное окно":
                w==last?"Последнее активное окно":minimizedOnly&&!w.Minimized?"Видимое окно":
                !w.Minimized&&(unknownFocus||!visibleLead)?"Видимое окно":null;
            if(protect!=null){
                s.Eligible=s.Economized=false;
                result[key]=new Decision(protect,true);continue;
            }
            if(!s.Eligible||restored||(minimizedNow&&!s.Economized)){
                s.Since=nowSeconds;s.Eligible=true;s.Economized=false;
            }
            double delay=w.Minimized?MinimizedDelay:VisibleDelay;
            if(!s.Economized&&nowSeconds-s.Since>=delay)s.Economized=true;
            result[key]=s.Economized
                ?new Decision(w.Minimized?"Свёрнуто":"В фоне",false,true,w.Minimized,budget)
                :new Decision(restored?"Окно развёрнуто":"Пауза перед экономией");
        }
        return result;
    }
}
