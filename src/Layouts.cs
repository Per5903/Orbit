using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using RectI=System.Drawing.Rectangle;
using Screen=System.Windows.Forms.Screen;

partial class Orbit {
    [StructLayout(LayoutKind.Sequential)] struct WPoint {public int x,y;}
    [StructLayout(LayoutKind.Sequential)] struct WRect {public int x1,y1,x2,y2;}
    [StructLayout(LayoutKind.Sequential)] struct Placement {
        public int length,flags,show;
        public WPoint minimum,maximum;
        public WRect normal;
    }
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr handle,ref Placement placement);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr handle,ref Placement placement);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int command);
    sealed class SavedLayout {
        internal IntPtr Handle;
        internal Placement Place;
    }
    Dictionary<string,SavedLayout> positions=new Dictionary<string,SavedLayout>();
    bool MayManageWindow(Process p,string expectedKey,IntPtr handle){
        if(handle==IntPtr.Zero||p==null||!MayManage(expectedKey))return false;
        try{
            // A confirmation dialog can outlive the HWND cached by Process.
            p.Refresh();
            return MayManage(p,expectedKey)&&p.MainWindowHandle==handle&&
                !PlayerDialog(p)&&LoadMeter.ForegroundPid(handle)==p.Id;
        }catch(InvalidOperationException){return false;}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    static RectI[] GridFor(RectI area,int count,int layout){
        if(count<=0)return new RectI[0];
        if(count==1)return new[]{area};
        if(layout==1){
            int mainWidth=area.Width*57/100;
            var right=new RectI(area.X+mainWidth,area.Y,area.Width-mainWidth,area.Height);
            return new[]{new RectI(area.X,area.Y,mainWidth,area.Height)}.Concat(GridFor(right,count-1,0)).ToArray();
        }
        int columns=1;double best=0;
        for(int x=1;x<=count;x++){
            int y=(count+x-1)/x;
            double aspect=area.Width*(double)y/(x*area.Height);
            double score=(count/(double)(x*y))/(1+Math.Abs(Math.Log(aspect/(16.0/9)))*0.75);
            if(score>best){columns=x;best=score;}
        }
        int rows=(count+columns-1)/columns;
        var grid=new List<RectI>();
        for(int row=0;row<rows;row++){
            int n=Math.Min(count-grid.Count,columns);
            for(int col=0;col<n;col++){
                int x1=area.Left+area.Width*col/n,x2=area.Left+area.Width*(col+1)/n;
                int y1=area.Top+area.Height*row/rows,y2=area.Top+area.Height*(row+1)/rows;
                grid.Add(RectI.FromLTRB(x1,y1,x2,y2));
            }
        }
        return grid.ToArray();
    }
    static RectI[] PlanGrid(RectI[] screens,int n,int layout){
        if(screens.Length==0||n<=0)return new RectI[0];
        var plan=new List<RectI>();
        for(int i=0;i<screens.Length;i++){
            int count=n/screens.Length+(i<n%screens.Length?1:0);
            plan.AddRange(GridFor(screens[i],count,i==0?layout:0));
        }
        return plan.ToArray();
    }
    void Arrange(RectI[] screens,int layout,string primary,string[] selection){
        if(testingMode)return;
        var all=Players.Windows();
        try{
            var wins=all.Select(p=>new{Process=p,Key=WindowKey(p),Handle=p.MainWindowHandle})
                .Where(w=>selection.Contains(w.Key)&&MayManageWindow(w.Process,w.Key,w.Handle))
                .OrderByDescending(w=>w.Key==primary).ToArray();
            if(wins.Length==0||primary!=null&&!wins.Any(w=>w.Key==primary)){
                Warn("Выбранные окна недоступны. Откройте настройки расположения заново.");return;
            }
            var rects=PlanGrid(screens,wins.Length,layout);
            if(rects.Any(r=>r.Width<360||r.Height<240)&&!Confirm("Некоторые области меньше 360 × 240. Из-за минимального размера Player окна могут перекрываться. Продолжить?"))return;
            if(wins.Any(w=>!MayManageWindow(w.Process,w.Key,w.Handle))){
                notice.Text="Состав окон или разрешения изменились. Раскладка отменена.";return;
            }
            var previous=new Dictionary<string,SavedLayout>();
            for(int i=0;i<wins.Length;i++){
                var w=wins[i];var place=new Placement{length=Marshal.SizeOf(typeof(Placement))};
                var handle=w.Handle;
                if(!GetWindowPlacement(handle,ref place)||!MayManageWindow(w.Process,w.Key,handle))continue;
                var r=rects[i];
                if(place.show!=1&&!ShowWindowAsync(handle,4))continue;
                if(MayManageWindow(w.Process,w.Key,handle)&&SetWindowPos(handle,IntPtr.Zero,r.Left,r.Top,r.Width,r.Height,0x0004|0x0010|0x4000))
                    previous[w.Key]=new SavedLayout{Handle=handle,Place=place};
            }
            if(previous.Count>0){positions=previous;singleFocus=false;}
            notice.Text="Раскладка отправлена для окон   "+previous.Count+" / "+wins.Length+". Защищённые окна оставлены без изменений.";
            if(tab=="Нагрузка")Draw();
        }finally{foreach(var p in all)p.Dispose();}
    }
    void UndoGrid(string[] selection){
        if(testingMode)return;
        int count=0;
        foreach(var p in Players.Windows()){
            using(p){
                SavedLayout saved;string key=WindowKey(p);
                if(!selection.Contains(key)||!positions.TryGetValue(key,out saved))continue;
                var place=saved.Place;
                if(MayManageWindow(p,key,saved.Handle)&&SetWindowPlacement(saved.Handle,ref place)){count++;positions.Remove(key);}
            }
        }
        if(count>0)singleFocus=false;
        notice.Text="Восстановлено окон   "+count+". Защищённые окна оставлены без изменений.";
        if(tab=="Нагрузка")Draw();
    }
    void LayoutDialog(){
        var ids=seen.Keys.Where(k=>MayManage(k)).ToArray();
        var monitors=Screen.AllScreens.OrderByDescending(x=>x.Primary).ToArray();
        var f=new Form(this,"Расположение окон","Выберите монитор и раскладку. Автосворачивание отключится. Защищённые окна останутся без изменений.");
        string lead=null;
        if(ids.Length>1){
            Gap(f.Body,T("Главное окно для широкой области",13,Muted),12,5);
            var choose=new ComboBox{Height=32,VerticalContentAlignment=VerticalAlignment.Center};
            foreach(string k in ids){
                var p=labels.ContainsKey(k)?data.Profiles.FirstOrDefault(x=>x.Key==labels[k]):null;
                choose.Items.Add((p==null?"Player":"@"+p.Name)+"    /    PID "+seen[k]);
            }
            choose.SelectionChanged+=delegate{if(choose.SelectedIndex>=0)lead=ids[choose.SelectedIndex];};
            choose.SelectedIndex=0;
            f.Body.Children.Add(choose);
        }
        Action<string,RectI[]> option=(title,areas)=>{
            Gap(f.Body,T(title,14,White,true),14,5);
            var grid=Btn("Сетка",delegate{f.Close();Arrange(areas,0,lead,ids);},"#493F7A");
            var large=Btn("Главное слева",delegate{f.Close();Arrange(areas,1,lead,ids);});
            grid.IsEnabled=large.IsEnabled=ids.Length>0;
            f.Body.Children.Add(Row(grid,large));
        };
        for(int j=0;j<monitors.Length;j++){
            var screen=monitors[j];
            option("Монитор "+(j+1)+"   /   "+screen.Bounds.Width+" × "+screen.Bounds.Height+(screen.Primary?"   ·   основной":""),new[]{screen.WorkingArea});
        }
        if(monitors.Length>1)option("Все мониторы",monitors.Select(x=>x.WorkingArea).ToArray());
        var undo=Btn("Вернуть прежнее расположение",delegate{f.Close();UndoGrid(ids);});
        undo.IsEnabled=positions.Keys.Intersect(ids).Any();Gap(f.Body,undo,20);
        if(ids.Length==0)Gap(f.Body,Wrapped(seen.Count==0?"Откройте Player, чтобы применить раскладку.":"Нет окон с разрешением на управление."),8);
        f.ShowDialog();
    }
}
