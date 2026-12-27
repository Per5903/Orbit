using System;
using System.Collections.Generic;

partial class Orbit {
    // All values are derived from the existing monitor. No process access,
    // settings, stored profile names or extra sampling timer.
    sealed class CapacityPoint {
        public double At,SystemCpu,Free,CommitRoom;
        public int Count;
        public double Private,PlayerCpu,MaxCpu,MaxPrivate,MaxCommit;
        public double MinCpu=Double.PositiveInfinity,MinPrivate=Double.PositiveInfinity;
        public bool Include(double cpu,ResourceRead.Bytes bytes){
            if(!(cpu>=0&&cpu<=100)||!bytes.KnownPrivate||bytes.Private<=0||
                bytes.Resident<bytes.Private||bytes.Commit<=0)return false;
            double ram=bytes.Private/1048576.0;
            Count++;PlayerCpu+=cpu;Private+=ram;
            MinCpu=Math.Min(MinCpu,cpu);MaxCpu=Math.Max(MaxCpu,cpu);
            MinPrivate=Math.Min(MinPrivate,ram);MaxPrivate=Math.Max(MaxPrivate,ram);
            MaxCommit=Math.Max(MaxCommit,bytes.Commit/1048576.0);
            return true;
        }
    }

    struct CapacityRange {
        public double CpuLow,CpuHigh,RamLow,RamHigh,FreeAfter,CommitAfter;
        public string Line(int count,int cpuLimit,int reserve){
            var risks=new List<string>();
            if(CpuHigh>=100)risks.Add("перегрузка CPU");
            else if(CpuHigh>=cpuLimit)risks.Add("порог CPU");
            if(FreeAfter<reserve*1024.0)risks.Add("мало ОЗУ");
            if(CommitAfter<1024)risks.Add("лимит выделений Windows");
            // Cap utilization at 100%, while flagging demand exceeding available CPU.
            double lo=Math.Floor(Math.Min(100,CpuLow)),hi=Math.Ceiling(Math.Min(100,CpuHigh));
            string low=(RamLow/1024).ToString("0.0"),high=(RamHigh/1024).ToString("0.0");
            return "\n"+count+" окон   ·   CPU ПК "+lo+(lo==hi?"":"–"+hi)+"%   ·   частная ОЗУ Player "+
                low+(low==high?"":"–"+high)+" ГиБ"+(risks.Count==0?"":"   ·   риск — "+String.Join(", ",risks));
        }
    }

    sealed class CapacityHistory {
        readonly Queue<CapacityPoint> points=new Queue<CapacityPoint>();
        string group;
        CapacityPoint last;
        public void Clear(){points.Clear();last=null;group=null;}
        public void Push(string signature,CapacityPoint next){
            if(next==null||String.IsNullOrEmpty(signature)||next.Count<2||next.Count>GroupLimit||
                !(next.At>=0&&next.At<double.PositiveInfinity&&next.SystemCpu>=0&&next.SystemCpu<=100&&
                  next.Free>=0&&next.CommitRoom>=0&&next.PlayerCpu>0&&next.PlayerCpu<=next.SystemCpu+1)){
                Clear();return;
            }
            if(last!=null&&(group!=signature||last.Count!=next.Count||next.At<last.At||next.At-last.At>6))Clear();
            if(last!=null&&next.At==last.At)return;
            while(points.Count!=0&&next.At-points.Peek().At>30)points.Dequeue();
            points.Enqueue(next);last=next;group=signature;
        }
        public bool Ready(double now){
            return points.Count>=6&&now>=last.At&&now-last.At<=6&&last.At-points.Peek().At>=20;
        }
        // Keep the measured system and all existing windows once. For each
        // additional slot use the lightest and heaviest observed per-window
        // costs, separately for CPU, private resident RAM, and private commit.
        public CapacityRange Estimate(int target){
            int extra=target-last.Count;
            var range=new CapacityRange{CpuLow=Double.PositiveInfinity,RamLow=Double.PositiveInfinity,
                FreeAfter=Double.PositiveInfinity,CommitAfter=Double.PositiveInfinity};
            foreach(var p in points){
                range.CpuLow=Math.Min(range.CpuLow,p.SystemCpu+extra*p.MinCpu);
                range.CpuHigh=Math.Max(range.CpuHigh,p.SystemCpu+extra*p.MaxCpu);
                range.RamLow=Math.Min(range.RamLow,p.Private+extra*p.MinPrivate);
                range.RamHigh=Math.Max(range.RamHigh,p.Private+extra*p.MaxPrivate);
                range.FreeAfter=Math.Min(range.FreeAfter,p.Free-extra*p.MaxPrivate);
                range.CommitAfter=Math.Min(range.CommitAfter,p.CommitRoom-extra*p.MaxCommit);
            }
            return range;
        }
        public string Text(double now,int cpuLimit,int reserve){
            if(!Ready(now))return "";
            return "\nЛинейная оценка по "+last.Count+" окнам за "+(int)(last.At-points.Peek().At)+" с"+
                (last.Count<6?Estimate(6).Line(6,cpuLimit,reserve):"")+Estimate(10).Line(10,cpuLimit,reserve)+
                "\nДиапазон по нагрузке текущих окон. GPU, FPS и пики запуска не учтены.";
        }
    }

    readonly CapacityHistory capacity=new CapacityHistory();
    long capacityStamp=-1;
    bool CapacityEligible(){
        return !Isolated&&!testingMode&&!closedApp&&goodSnapshot&&seen.Count>=2&&seen.Count<=GroupLimit&&
            plan==null&&!LaunchBusy&&!busy&&!queueRunning&&!pausedByUser&&!playerDialogOpen&&
            comparison==null&&!restorePending&&sessions.Count==0&&webLife.Draining==0&&
            meter.SystemFresh&&meter.PlayerCpuReady&&meter.RamReady&&meter.PoolComplete&&
            meter.CommitRoomMB.HasValue&&!IncompleteSnapshot(resources)&&resources.Stamp==meter.SampleStamp&&
            resources.Game.Count==seen.Count&&resources.Game.Private.HasValue&&resources.Dialog.Count==0;
    }
    void UpdateCapacity(){
        if(!CapacityEligible()){capacity.Clear();return;}
        if(capacityStamp==meter.SampleStamp)return;
        capacityStamp=meter.SampleStamp;
        var counters=meter.CurrentCounters;
        // UpdateResources already validated every PID and start time against
        // seen before publishing a complete snapshot for this same stamp.
        if(counters==null||!counters.Complete||counters.Stamp!=capacityStamp){capacity.Clear();return;}
        double now=elapsed.Elapsed.TotalSeconds;
        var point=new CapacityPoint{At=now,SystemCpu=meter.Cpu,Free=meter.FreeMB,CommitRoom=meter.CommitRoomMB.Value};
        string place=null;
        var owners=new HashSet<string>();
        foreach(string key in seen.Keys){
            SiteGame site;string owner;ResourceRead.Bytes bytes;
            if(!gameLinks.TryGetValue(key,out site)||!labels.TryGetValue(key,out owner)||
                String.IsNullOrEmpty(owner)||site.Owner!=owner||!owners.Add(owner)||site.NativeIdentity!=key||
                !site.Evidence.ConfirmedForStatistics||ConnectionIssue(site)!=""||
                site.Since<0||now-site.Since<15||now-site.Checked>5||
                String.IsNullOrEmpty(site.Place)||place!=null&&place!=site.Place||
                site.Place==GpoPlace&&(!gpoGroup.Bound(owner,key)||!gpoGroup.OnServer(owner))||
                !resources.TryGame(key,out bytes)||!point.Include(meter.CpuFor(key),bytes)){
                capacity.Clear();return;
            }
            place=site.Place;
        }
        capacity.Push(resources.Signature+"|"+place+"|"+meter.AppliedPolicy+"|"+meter.PoolSignature,point);
    }
    string CapacityText(){
        return CapacityEligible()&&capacityStamp==meter.SampleStamp?
            capacity.Ready(elapsed.Elapsed.TotalSeconds)?capacity.Text(elapsed.Elapsed.TotalSeconds,data.CpuLimit,data.ReserveGB):
                "\nПрогноз до 10 окон   ·   недостаточно замеров":seen.Count>0?
                "\nПрогноз до 10 окон   ·   нужны стабильные подключения минимум двух игроков в одной игре":"";
    }
}
