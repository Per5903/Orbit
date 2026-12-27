using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    sealed class UsageItem {
        public string Name;
        public long Ticks,Bytes;
        public double Load;
        public int Count;
    }
    static Dictionary<int,UsageItem> Snapshot(){
        var values=new Dictionary<int,UsageItem>();
        foreach(var p in Isolated?new[]{Process.GetCurrentProcess()}:Process.GetProcesses()){
            using(p)try{
                if(p.Id<=0||p.SessionId!=Players.Session)continue;
                values[p.Id]=new UsageItem{Name=p.ProcessName,Ticks=p.TotalProcessorTime.Ticks,Bytes=p.WorkingSet64};
            }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(NotSupportedException){}
        }
        return values;
    }
    static List<UsageItem> Rank(Dictionary<int,UsageItem> initial,Dictionary<int,UsageItem> end,double seconds){
        var list=new List<UsageItem>();
        foreach(var p in end){
            UsageItem old;
            long delta=initial.TryGetValue(p.Key,out old)&&old.Name==p.Value.Name?Math.Max(0,p.Value.Ticks-old.Ticks):0;
            list.Add(new UsageItem{Name=p.Value.Name,Bytes=p.Value.Bytes,Load=delta/100000.0/seconds/Environment.ProcessorCount});
        }
        return list.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Select(g=>new UsageItem{Name=g.Key,Bytes=g.Sum(x=>x.Bytes),Load=g.Sum(x=>x.Load),Count=g.Count()}).OrderByDescending(x=>x.Load).ToList();
    }
    void Diagnostics(){
        var f=new Form(this,"Что нагружает ПК","Снимок за 5 секунд. Показаны доступные процессы этого сеанса Windows. Системные службы и процессы без доступа могут отсутствовать.");
        f.Width=610;
        var rows=new StackPanel();
        var summaryLine=T("Начинаем измерение…",13,Mint,true);
        bool showRam=false,measuring=false;List<UsageItem> results=null;
        Action draw=delegate{
            rows.Children.Clear();if(results==null)return;
            var ordered=showRam?results.OrderByDescending(x=>x.Bytes).AsEnumerable():results.AsEnumerable();
            foreach(var r in ordered.Take(10)){
                var cpu=T(r.Load.ToString("0.0")+"% CPU",13,r.Load>=5?"#FFB579":Mint,true);
                cpu.Width=98;var mem=T((r.Bytes/1048576)+" МБ",13,Muted);mem.Width=86;
                var name=T(r.Name+(r.Count>1?"  × "+r.Count:""),14,White,true);name.ToolTip=r.Name;
                Gap(rows,Box(Split(name,Row(cpu,mem)),PanelBg,9,7),3);
            }
        };
        Func<Task> measure=async delegate{
            if(measuring)return;measuring=true;
            try{
                var first=await Task.Run(()=>Snapshot());
                var sw=Stopwatch.StartNew();
                for(int n=5;n>0;n--){if(!f.IsVisible)return;summaryLine.Text="Измеряем загрузку   ·   "+n+" с";await Task.Delay(1000);}
                if(!f.IsVisible)return;
                var lastSnapshot=await Task.Run(()=>Snapshot());
                results=Rank(first,lastSnapshot,sw.Elapsed.TotalSeconds);
                summaryLine.Text="Первые 10 из "+results.Count+" групп   ·   "+DateTime.Now.ToString("HH:mm:ss");
                draw();
            }catch(Exception e){summaryLine.Text="Не удалось завершить замер.";summaryLine.ToolTip=e.Message;}
            finally{measuring=false;}
        };
        Gap(f.Body,Row(Btn("По CPU",delegate{showRam=false;draw();}),Btn("По памяти",delegate{showRam=true;draw();}),Btn("Повторить",async delegate{await measure();},"#7057EE")),12);
        Gap(f.Body,summaryLine,10,5);f.Body.Children.Add(rows);
        var note=T("Только локальный просмотр. Список не записывается в историю. Общие страницы памяти могут учитываться несколько раз.",12,Muted);note.TextWrapping=TextWrapping.Wrap;
        Gap(f.Body,note,12);
        f.Loaded+=async delegate{await measure();};f.ShowDialog();
    }
}
