using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Web.Script.Serialization;

partial class Orbit {
    public class RunRecord {
        public int schema {get;set;}
        public bool uncertain {get;set;}
        public string game {get;set;}
        public long placeId {get;set;}
        public int playerWindows {get;set;}
        public bool userConfirmed {get;set;}
        public bool eco {get;set;}
        public bool inGameMode {get;set;}
        public bool autoMinimize {get;set;}
        public int sharedCpu {get;set;}
        public int duration {get;set;}
        public string timestamp {get;set;}
        public List<PointSample> samples {get;set;}
        public double MeanCpu(){return Weighted(samples,x=>x.systemCPU);}
        public double MeanPlayer(){return Weighted(samples,x=>x.playerCPU);}
        public double MeanRam(){return Weighted(samples,x=>x.playerMB)/1024.0;}
        public bool Valid(){
            if(game==null||game.Length>120||placeId<0||playerWindows<0||playerWindows>30||samples==null||samples.Count<2||samples.Count>1000)return false;
            double prior=-1;
            foreach(var p in samples){
                if(p==null||!(p.seconds>prior&&p.seconds<100000)||!(p.systemCPU>=0&&p.systemCPU<=100)||!(p.playerCPU>=0&&p.playerCPU<=101)||p.freeMB<0||p.playerMB<0||p.minimized<0||p.minimized>playerWindows)return false;
                if(!(p.interval>=0&&p.interval<=8)||p.gpu3D.HasValue&&!(p.gpu3D>=0&&p.gpu3D<=100))return false;
                if(p.gpuLagMs<0||p.gpuLagMs>1000||p.pooledWindows<0||p.pooledWindows>playerWindows||
                   p.foregroundCPU.HasValue&&!(p.foregroundCPU>=0&&p.foregroundCPU<=101))return false;
                if(p.activeSlot.HasValue&&(p.activeSlot<1||p.activeSlot>playerWindows)||p.orphanCount<0||
                    p.minimizedBits<0||p.pooledBits<0||p.minimizedBits>=(1L<<playerWindows)||p.pooledBits>=(1L<<playerWindows)||
                    p.minimizedBits.HasValue&&LoadMeter.BitCount(p.minimizedBits.Value)!=p.minimized||
                    p.pooledBits.HasValue&&LoadMeter.BitCount(p.pooledBits.Value)!=p.pooledWindows)return false;
                if(schema>=4){
                    var applied=new[]{p.managedWindows,p.effectiveEcoreWindows,p.quietTimerWindows,p.memoryPriorityWindows,p.ecoWindows};
                    if(applied.Any(n=>!n.HasValue||n<0||n>playerWindows))return false;
                }
                if(p.extraProcesses<0||p.extraResidentMB<0||p.extraPrivateMB<0||p.extraPrivateMB>p.extraResidentMB||
                    p.extraCPU.HasValue&&(!(p.extraCPU>=0&&p.extraCPU<=101)||!p.extraProcesses.HasValue))return false;
                if(p.privateResidentMB<0||p.privateCommitMB<0||p.commitRoomMB<0||p.orphanMB<0||p.orbitPrivateMB<0||p.sitePrivateMB<0)return false;
                if(p.backgroundCPU.HasValue&&!(p.backgroundCPU>=0&&p.backgroundCPU<=101)||p.poolLoad.HasValue&&!(p.poolLoad>=0&&p.poolLoad<=100)||
                    p.combined3D.HasValue&&!(p.combined3D>=0&&p.combined3D<=100)||
                    p.transition==true&&(p.foregroundCPU.HasValue||p.backgroundCPU.HasValue))return false;
                prior=p.seconds;
            }
            return true;
        }
        public string Description(){
            return (uncertain?"Неполные данные   ·   ":"")+"Окон "+playerWindows+"   ·   "+(inGameMode?"В игре":eco?"Экономия":"Обычный режим")+(sharedCpu>0&&(eco||inGameMode)?" / "+sharedCpu+" ЛП":"")+"   ·   "+(duration==0?90:duration)+" с";
        }
    }
    class SavedRun {
        public string FilePath;
        public DateTime Time;
        public RunRecord Record;
        public string Game,Description;
    }
    string selectedRun,compareRun;
    List<SavedRun> LoadRuns(out int invalid,bool summaryOnly=false){
        invalid=0;var runs=new List<SavedRun>();
        if(!Directory.Exists(Storage.Root))return runs;
        var files=new DirectoryInfo(Storage.Root).GetFiles("*.json").Where(f=>f.Name.StartsWith("Crossroads-")||f.Name.StartsWith("Run-")).OrderByDescending(f=>f.LastWriteTimeUtc).Take(100);
        foreach(var fi in files){
            try{
                if(fi.Length>1024*1024||(fi.Attributes&FileAttributes.ReparsePoint)!=0){invalid++;continue;}
                var rec=new JavaScriptSerializer().Deserialize<RunRecord>(File.ReadAllText(fi.FullName));
                if(rec==null||!rec.Valid()){invalid++;continue;}
                bool keep=!summaryOnly||runs.Count==0||fi.FullName==selectedRun||fi.FullName==compareRun;
                runs.Add(new SavedRun{FilePath=fi.FullName,Time=fi.LastWriteTime,Record=keep?rec:null,Game=rec.game,Description=rec.Description()});
            }catch{invalid++;}
        }
        return runs;
    }
    string SaveRun(RunRecord r){
        if(!r.Valid())throw new InvalidDataException("Проверьте данные замера.");
        Directory.CreateDirectory(Storage.Root);
        string name=System.IO.Path.Combine(Storage.Root,(r.placeId==1818?"Crossroads-":"Run-")+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".json");
        var tmp=name+".partial";
        File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(r),Encoding.UTF8);
        File.Move(tmp,name);return name;
    }
    static string Csv(RunRecord r){
        var b=new StringBuilder("seconds;system_cpu_percent;player_cpu_percent;player_working_set_MiB;system_used_MiB;available_MiB;minimized;windows;place_id;eco;shared_cpu;interval_s;max_player_3d_percent;in_game_mode;auto_minimize;gpu_lag_ms;pooled_windows;foreground_player_cpu_pct;background_player_cpu_pct;foreground_slot;minimized_mask;pool_mask;transition;pool_time_pct;combined_engine_3d_pct;player_private_ws_MiB;player_private_commit_MiB;system_commit_free_MiB;player_no_window_count;player_no_window_ws_MiB;orbit_private_ws_MiB;web_private_ws_MiB;conditions_uncertain;schema");
        if(r.schema>=3)b.Append(";additional_processes;additional_cpu_pct;additional_working_set_MiB;additional_private_ws_MiB");
        if(r.schema>=4)b.Append(";managed_windows;efficient_set_windows;reduced_timer_windows;low_memory_priority_windows;ecoqos_windows");
        b.AppendLine();
        var locale=CultureInfo.GetCultureInfo("ru-RU");
        foreach(var sample in r.samples){
            b.Append(String.Format(locale,"{0:0.00};{1:0.00};{2:0.00};{3};{4};{5};{6};{7};{8};{9};{10};{11};{12:0.00};{13};{14};{15};{16};{17:0.00};{18:0.00};{19};{20};{21};{22};{23:0.00};{24:0.00};{25};{26};{27};{28};{29};{30};{31};{32};{33}",sample.seconds,sample.systemCPU,sample.playerCPU,sample.playerMB,sample.usedSystemMB,sample.freeMB,sample.minimized,r.playerWindows,r.placeId,r.eco?1:0,r.sharedCpu,sample.interval>0?sample.interval.ToString("0.000",locale):"",sample.gpu3D,r.inGameMode?1:0,r.autoMinimize?1:0,sample.gpuLagMs,sample.pooledWindows,sample.foregroundCPU,
                sample.backgroundCPU,sample.activeSlot,sample.minimizedBits,sample.pooledBits,
                sample.transition.HasValue?(sample.transition.Value?"1":"0"):"",sample.poolLoad,sample.combined3D,
                sample.privateResidentMB,sample.privateCommitMB,sample.commitRoomMB,sample.orphanCount,sample.orphanMB,
                sample.orbitPrivateMB,sample.sitePrivateMB,r.uncertain?1:0,r.schema));
            if(r.schema>=3)b.AppendFormat(locale,";{0};{1:0.00};{2};{3}",sample.extraProcesses,sample.extraCPU,sample.extraResidentMB,sample.extraPrivateMB);
            if(r.schema>=4)b.AppendFormat(locale,";{0};{1};{2};{3};{4}",sample.managedWindows,sample.effectiveEcoreWindows,sample.quietTimerWindows,sample.memoryPriorityWindows,sample.ecoWindows);
            b.AppendLine();
        }
        return b.ToString();
    }
    static bool CsvDestination(string path){
        if(String.IsNullOrWhiteSpace(path))return false;
        try{
            return String.Equals(System.IO.Path.GetExtension(path),".csv",StringComparison.OrdinalIgnoreCase)&&
                !String.IsNullOrWhiteSpace(System.IO.Path.GetFileNameWithoutExtension(path))&&
                path.IndexOf(':',Math.Min(2,path.Length))<0;
        }catch(ArgumentException){return false;}
    }
    void ExportNumericCsv(string title,string name,string csv){
        var dlg=new Microsoft.Win32.SaveFileDialog{Title=title,Filter="CSV (*.csv)|*.csv",FileName=name,
            DefaultExt=".csv",AddExtension=true,OverwritePrompt=true};
        if(dlg.ShowDialog(this)!=true)return;
        if(!CsvDestination(dlg.FileName)){Warn("Выберите файл с расширением .csv");return;}
        if(File.Exists(dlg.FileName)&&(File.GetAttributes(dlg.FileName)&FileAttributes.ReparsePoint)!=0){
            Warn("Выберите обычный файл CSV вместо ссылки.");return;
        }
        File.WriteAllText(dlg.FileName,csv,new UTF8Encoding(true));
        notice.Text="Экспорт завершён. В таблице нет ников и данных входа.";
    }
    void ExportRun(SavedRun saved){
        if(saved==null||saved.Record==null||!saved.Record.Valid()){Warn("Нельзя экспортировать повреждённый замер.");return;}
        ExportNumericCsv("Экспорт числовых данных","Orbit-"+saved.Time.ToString("yyyy-MM-dd-HHmmss")+".csv",Csv(saved.Record));
    }
    static string Change(double v,string unit){return v.ToString("+0.00;-0.00;0.00")+" "+unit;}
    static string Difference(RunRecord a,RunRecord b){
        bool known=a.samples.Concat(b.samples).All(p=>p.privateResidentMB.HasValue);
        double ram=known?(Weighted(a.samples,x=>x.privateResidentMB.Value)-Weighted(b.samples,x=>x.privateResidentMB.Value))/1024.0:a.MeanRam()-b.MeanRam();
        return "CPU ПК  "+Change(a.MeanCpu()-b.MeanCpu(),"п. п.")+"     /     CPU Player  "+Change(a.MeanPlayer()-b.MeanPlayer(),"п. п.")+
            (known?"     /     Частная ОЗУ  ":"     /     Рабочий набор  ")+Change(ram,"ГиБ");
    }
    static bool Comparable(RunRecord a,RunRecord b){
        if(a.uncertain||b.uncertain||a.schema!=b.schema)return false;
        if(a.schema>=2){
            var both=a.samples.Concat(b.samples).ToList();
            if(both.Any(x=>x.transition!=false||!x.minimizedBits.HasValue||!x.orphanCount.HasValue)||
                both.Select(x=>x.activeSlot).Distinct().Count()!=1||both.Select(x=>x.minimizedBits).Distinct().Count()!=1||
                both.Select(x=>x.orphanCount).Distinct().Count()!=1)return false;
        }
        return a.placeId==b.placeId&&a.playerWindows==b.playerWindows&&
            a.samples.Concat(b.samples).Select(p=>p.minimized).Distinct().Count()==1&&
            (a.duration==0?90:a.duration)==(b.duration==0?90:b.duration);
    }
    static FrameworkElement Plot(List<PointSample> samples,bool ram){
        var c=new Canvas{Background=B("#13151F"),Height=94,ClipToBounds=true};
        var a=new Polyline{Stroke=B(ram?"#FFB579":"#AB98FF"),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round};
        var b=new Polyline{Stroke=B(Mint),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round};
        double top=ram?Math.Max(1,Math.Ceiling(samples.Max(p=>p.playerMB)/1024.0)):100;
        for(int i=0;i<=2;i++){
            double y=9+i*38;
            var l=new Line{X1=45,Y1=y,Y2=y,Stroke=B(Line),StrokeThickness=1};
            c.Children.Add(l);c.SizeChanged+=delegate{l.X2=c.ActualWidth-5;};
            var label=T((top*(2-i)/2).ToString("0.#")+(ram?"":"%"),11,Muted);
            Canvas.SetLeft(label,1);Canvas.SetTop(label,y-8);c.Children.Add(label);
        }
        c.Children.Add(a);if(!ram)c.Children.Add(b);
        c.SizeChanged+=delegate{
            a.Points.Clear();b.Points.Clear();
            double first=samples.First().seconds,span=Math.Max(.001,samples.Last().seconds-first);
            foreach(var p in samples){
                double x=46+Math.Max(0,c.ActualWidth-53)*(p.seconds-first)/span;
                a.Points.Add(new Point(x,85-76*(ram?p.playerMB/1024.0:p.systemCPU)/top));
                if(!ram)b.Points.Add(new Point(x,85-76*p.playerCPU/100));
            }
        };
        c.MouseMove+=(s,e)=>{
            double f=Math.Max(0,Math.Min(1,(e.GetPosition(c).X-46)/Math.Max(1,c.ActualWidth-53)));
            double second=samples.First().seconds+f*(samples.Last().seconds-samples.First().seconds);
            var p=samples.OrderBy(x=>Math.Abs(x.seconds-second)).First();
            c.ToolTip=String.Format("{0:0} с   ·   ПК {1:0.0}%   ·   Player {2:0.0}%   ·   {3} МиБ WS",p.seconds-samples.First().seconds,p.systemCPU,p.playerCPU,p.playerMB);
        };
        return c;
    }
    void HistoryPage(){
        int invalid;
        var runs=LoadRuns(out invalid,true);
        sub.Text="Последние замеры   ·   "+runs.Count+(invalid>0?"    /    Пропущено повреждённых файлов   "+invalid:"");
        if(!runs.Any()){
            tools.Children.Add(T("Здесь сохраняются измерения с этого компьютера.",13,Muted));
            Empty("Пока нет результатов","Можно измерить нагрузку компьютера даже без Roblox.","Перейти к тестам",()=>Navigate("Тест игры"));return;
        }
        var active=runs.FirstOrDefault(x=>x.FilePath==selectedRun)??runs.First();
        selectedRun=active.FilePath;
        var r=active.Record;foreach(var old in runs.Where(k=>k!=active&&k.FilePath!=compareRun))old.Record=null;
        var compare=runs.FirstOrDefault(x=>x.FilePath==compareRun&&x!=active);
        var actions=Row(Btn("Экспорт CSV",()=>ExportRun(active)),Btn("Обновить",Draw));
        Put(tools,actions,Dock.Right);
        tools.Children.Add(T(r.game+"   /   "+active.Time.ToString("dd.MM.yyyy  HH:mm:ss"),16,White,true));
        var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(var pair in new[]{new[]{"CPU компьютера",r.MeanCpu().ToString("0.0")+"%","#B9A6FF"},new[]{"CPU Player",r.MeanPlayer().ToString("0.0")+"%",Mint},new[]{"Рабочий набор",r.MeanRam().ToString("0.00")+" ГиБ","#FFB579"}}){
            var card=Box(Col(T(pair[0]+"   ·   среднее",12,Muted),T(pair[1],22,pair[2],true)),PanelBg,12);
            card.Margin=new Thickness(0,0,7,0);stats.Children.Add(card);
        }
        Gap(cards,stats,0,9);
        var chartRow=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        chartRow.Children.Add(Col(Row(T("●  ПК",12,"#B9A6FF"),T("●  Player   /   CPU",12,Mint)),Plot(r.samples,false)));
        chartRow.Children.Add(Col(T("●  Рабочий набор Player, ГиБ",12,"#FFB579"),Plot(r.samples,true)));
        string peaks=String.Format("Пик CPU {0:0.0}%    ·    Пик рабочего набора {1:0.00} ГиБ    ·    Минимум свободно {2:0.00} ГиБ",r.samples.Max(x=>x.systemCPU),r.samples.Max(x=>x.playerMB)/1024.0,r.samples.Min(x=>x.freeMB)/1024.0);
        var graphics=r.samples.Where(p=>p.gpu3D.HasValue).ToList();
        if(graphics.Count>0)peaks+="    ·    3D макс. "+graphics.Max(p=>p.gpu3D.Value).ToString("0.0")+"%";
        Gap(cards,Box(Col(chartRow,T(peaks,13,Muted))),0,10);
        if(r.schema>=2){
            var privateData=r.samples.Where(p=>p.privateResidentMB.HasValue).ToList();
            string line="Частная ОЗУ Player   "+(privateData.Count==r.samples.Count?GB((long)Weighted(privateData,p=>p.privateResidentMB.Value)):"—")+
                "   ·   Переходов между окнами и режимами   "+r.samples.Count(p=>p.transition==true);
            var poolData=r.samples.Where(p=>p.poolLoad.HasValue).ToList();
            if(poolData.Count>0)line+="   ·   Пик пула   "+poolData.Max(p=>p.poolLoad.Value).ToString("0.0")+"%";
            Gap(cards,Wrapped(line,13,Muted),0,9);
            if(r.schema>=4){
                var lead="Пик числа окон   ·   под управлением "+r.samples.Max(p=>p.managedWindows)+"    эко-ядра "+r.samples.Max(p=>p.effectiveEcoreWindows)+
                    "    таймеры "+r.samples.Max(p=>p.quietTimerWindows)+"    EcoQoS "+r.samples.Max(p=>p.ecoWindows)+"    приоритет ОЗУ "+r.samples.Max(p=>p.memoryPriorityWindows);
                Gap(cards,Wrapped(lead,13,Muted),0,9);
            }
            string extra=ExtraReport(r.samples);
            if(extra!="")Gap(cards,Wrapped(extra,13,"#CDC1F3"),0,9);
        }
        if(compare!=null){
            var note=Comparable(r,compare.Record)?"Разница с "+compare.Time.ToString("dd.MM HH:mm:ss"):"Разные условия. Сравнение ориентировочное.";
            Gap(cards,Box(Col(Split(T(note,14,"#D5CBFF",true),Btn("Сбросить",delegate{compareRun=null;Draw();})),T(Difference(r,compare.Record),13)),"#28243F"),0,12);
        }
        Gap(cards,T("ЗАПИСИ    /    "+r.Description(),12,Muted,true),4,8);
        foreach(var item in runs){
            var picked=item==active;
            var buttons=Row(Btn(picked?"Выбрано":"Открыть",delegate{selectedRun=item.FilePath;compareRun=null;scroll.ScrollToTop();Draw();},picked?"#42396C":Line));
            if(!picked){var compareBtn=Btn(item==compare?"База":"Сравнить",delegate{compareRun=item.FilePath;scroll.ScrollToTop();Draw();});compareBtn.Margin=new Thickness(6,0,0,0);buttons.Children.Add(compareBtn);}
            var line=Col(T(item.Game+"   ·   "+item.Time.ToString("dd.MM  HH:mm:ss"),14,White,true),T(item.Description,12,Muted));
            Gap(cards,Box(Split(line,buttons),picked?"#27243D":PanelBg,10),0,6);
        }
    }
}
