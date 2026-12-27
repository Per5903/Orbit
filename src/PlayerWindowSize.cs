using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using RectI=System.Drawing.Rectangle;
using SizeI=System.Drawing.Size;

partial class Orbit {
    // All coordinates are in the same Win32 coordinate space. Do not mix in WPF DIPs.
    sealed class PlayerFrame {
        internal IntPtr Handle;
        internal RectI Outer;
        internal SizeI Client;
        internal bool Matches(PlayerFrame other){
            return other!=null&&Handle==other.Handle&&Outer==other.Outer&&Client==other.Client;
        }
        internal PlayerFrame Fit(int limit){
            int maxHeight=limit*9/16;
            double scale=Math.Min(1,Math.Min((double)limit/Client.Width,(double)maxHeight/Client.Height));
            int width=(int)Math.Round(Client.Width*scale),height=(int)Math.Round(Client.Height*scale);
            if(width<1||height<1||width>=Client.Width||height>=Client.Height)return null;
            return new PlayerFrame{Handle=Handle,Client=new SizeI(width,height),
                Outer=new RectI(Outer.X,Outer.Y,Outer.Width-Client.Width+width,Outer.Height-Client.Height+height)};
        }
        internal int FewerPixels(PlayerFrame next){
            if(next==null||Client.Width<1||Client.Height<1)return 0;
            return (int)Math.Round(100.0*(1.0-(double)next.Client.Width*next.Client.Height/Client.Width/Client.Height));
        }
        internal string Label {get{return Client.Width+" × "+Client.Height;}}
    }
    sealed class SizeChange {
        internal int Pid;
        internal PlayerFrame Original,Applied;
    }
    readonly Dictionary<string,SizeChange> playerSizes=new Dictionary<string,SizeChange>();
    readonly HashSet<string> pendingSizes=new HashSet<string>();
    static readonly int[] playerLimits={1600,1280,960};
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out WRect rect);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out WRect rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern uint ReadPlayerStyle(IntPtr h,int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int bytes);

    static bool HasWindowFrame(uint style){
        const uint caption=0x00C00000,thick=0x00040000,popupOrChild=0xC0000000;
        return (style&popupOrChild)==0&&(style&(caption|thick))==(caption|thick);
    }
    string ReadPlayerFrame(string key,int pid,IntPtr expected,out PlayerFrame frame){
        frame=null;
        const string changed="Окно закрылось или изменилось. Выберите его заново.";
        if(!LaunchFlight.Strong(key)||pid<=0)return changed;
        if(!MayManage(key))return "Это окно защищено. Размер оставлен без изменений.";
        try{
            using(var p=Process.GetProcessById(pid)){
                if(p.ProcessName!="RobloxPlayerBeta"||p.SessionId!=Players.Session||p.HasExited||WindowKey(p)!=key)return changed;
                var h=p.MainWindowHandle;
                if(h==IntPtr.Zero||!IsWindowVisible(h))return "У этого Player нет видимого окна.";
                if(expected!=IntPtr.Zero&&expected!=h||LoadMeter.ForegroundPid(h)!=pid)return changed;
                if(LoadMeter.IsIconic(h))return "Сначала разверните свёрнутое окно Player.";
                if(IsZoomed(h))return "Верните окно Player из развёрнутого состояния в обычное.";
                if(IsHungAppWindow(h))return "Player не отвечает. Повторите попытку позже.";
                if(!IsWindowEnabled(h)||PlayerDialog(p))return "Закройте диалог Player и повторите попытку.";
                const int cloakedAttribute=14;
                int cloaked;
                if(DwmGetWindowAttribute(h,cloakedAttribute,out cloaked,4)!=0||cloaked!=0)return "Не удалось подтвердить видимость окна Player.";
                if(!HasWindowFrame(ReadPlayerStyle(h,-16)))return "Переключите Player в обычное окно с изменяемыми границами.";
                WRect r,c;
                if(!GetWindowRect(h,out r)||!GetClientRect(h,out c))return changed;
                var outer=RectI.FromLTRB(r.x1,r.y1,r.x2,r.y2);
                var client=new SizeI(c.x2-c.x1,c.y2-c.y1);
                if(client.Width<=0||client.Height<=0||outer.Width<client.Width||outer.Height<=client.Height)
                    return "Не удалось определить рамку Player. Выберите обычный оконный режим.";
                if(p.HasExited||!MayManageWindow(p,key,h))return changed;
                frame=new PlayerFrame{Handle=h,Outer=outer,Client=client};
                return null;
            }
        }catch(Exception){return "Не удалось проверить окно Player. Размер не изменён.";}
    }

    // Reject stale previews and manual movement, including changes made by Arrange().
    string QueuePlayerSize(string key,int pid,PlayerFrame before,PlayerFrame after){
        PlayerFrame actual;
        string error=ReadPlayerFrame(key,pid,before.Handle,out actual);
        if(error!=null)return error;
        if(!before.Matches(actual)||after.Handle!=before.Handle||after.Outer.Location!=before.Outer.Location||!MayManage(key))
            return "Положение или размер окна изменились. Откройте выбор размера заново.";
        const uint noMove=2,noOrder=4,noActivate=16,noOwnerOrder=512,asyncWindowPos=0x4000;
        return SetWindowPos(before.Handle,IntPtr.Zero,0,0,after.Outer.Width,after.Outer.Height,
            noMove|noOrder|noActivate|noOwnerOrder|asyncWindowPos)?null:"Windows отклонила запрос изменения размера.";
    }
    enum SizeAction { Retry,Restore,Leave }
    static SizeAction CheckSize(SizeChange saved,PlayerFrame actual,bool pending){
        if(pending||actual==null)return SizeAction.Retry;
        // A later move, resize or a replacement window supersedes our adjustment.
        return saved.Applied.Matches(actual)?SizeAction.Restore:SizeAction.Leave;
    }
    bool RestoreOneSize(string key,bool closing){
        SizeChange saved;
        if(!playerSizes.TryGetValue(key,out saved))return true;
        if(Isolated||testingMode||!MayManage(key))return false;
        PlayerFrame actual=null;
        bool pending=pendingSizes.Contains(key);
        if(!pending)ReadPlayerFrame(key,saved.Pid,IntPtr.Zero,out actual);
        var action=CheckSize(saved,actual,pending);
        if(action==SizeAction.Retry)return false;
        if(action==SizeAction.Leave){
            playerSizes.Remove(key);return true;
        }
        if(QueuePlayerSize(key,saved.Pid,saved.Applied,saved.Original)!=null)return false;
        // SWP_ASYNCWINDOWPOS only queues the request. Never repeat the write in
        // this pass. Closing is synchronous; allow a few frames for delivery.
        for(int i=0;i<=(closing?4:0);i++){
            if(i!=0)System.Threading.Thread.Sleep(16);
            if(ReadPlayerFrame(key,saved.Pid,saved.Applied.Handle,out actual)!=null)return false;
            if(saved.Original.Matches(actual)){playerSizes.Remove(key);return true;}
        }
        return false;
    }
    bool RestorePlayerSizes(){
        if(Isolated||testingMode)return true;
        bool confirmed=true;
        foreach(string key in new List<string>(playerSizes.Keys)){
            if(!MayManage(key))continue;
            if(!RestoreOneSize(key,true))confirmed=false;
        }
        return confirmed;
    }
    void PlayerSizeDialog(string key,int pid){
        if(testingMode)return;
        if(pendingSizes.Contains(key)){Warn("Дождитесь подтверждения предыдущего размера.");return;}
        if(sampling!=null||comparison!=null){Warn("Завершите замер перед изменением размера.");return;}
        PlayerFrame current;
        string error=ReadPlayerFrame(key,pid,IntPtr.Zero,out current);
        if(error!=null){Warn(error);return;}
        SizeChange saved;
        if(playerSizes.TryGetValue(key,out saved)&&!saved.Applied.Matches(current)){
            playerSizes.Remove(key);saved=null;
        }
        var dialog=new Form(this,"Размер окна Player","PID "+pid+"   ·   Область игры сейчас "+current.Label+" пикселей.");
        Gap(dialog.Body,Wrapped("Выберите предел для области игры. Пропорции и положение окна сохранятся. Влияние на нагрузку зависит от игры."),15);
        var choices=new StackPanel();
        dialog.Body.Children.Add(choices);
        var report=Wrapped("",13,"#FFD2A0");
        var cancel=Btn("Закрыть",dialog.Close);cancel.IsCancel=true;cancel.HorizontalAlignment=HorizontalAlignment.Right;
        Action<PlayerFrame,bool> resize=async delegate(PlayerFrame target,bool restore){
            if(target==null||!choices.IsEnabled||closedApp)return;
            if(sampling!=null||comparison!=null){report.Text="Сначала завершите замер.";return;}
            string refusal=QueuePlayerSize(key,pid,current,target);
            if(refusal!=null){report.Text=refusal;return;}
            choices.IsEnabled=false;
            report.Text="Ожидаем подтверждения размера…";
            // SWP_ASYNCWINDOWPOS is only an acknowledgement of delivery. Remember only
            // this exact geometry and verify it again before any automatic restoration.
            if(!restore)playerSizes[key]=new SizeChange{Pid=pid,Original=saved==null?current:saved.Original,Applied=target};
            pendingSizes.Add(key);
            try{
                for(int i=0;i<15;i++){
                    await Task.Delay(60);
                    if(closedApp||!MayManage(key))return;
                    PlayerFrame actual;
                    if(ReadPlayerFrame(key,pid,current.Handle,out actual)!=null)break;
                    if(!target.Matches(actual))continue;
                    if(restore)playerSizes.Remove(key);
                    notice.Text=(restore?"Восстановлен размер":"Размер области игры")+"   ·   PID "+pid+"   ·   "+target.Label;
                    if(dialog.IsVisible)dialog.Close();
                    return;
                }
                PlayerFrame latest;
                if(!restore&&ReadPlayerFrame(key,pid,current.Handle,out latest)==null&&current.Matches(latest)){
                    if(saved!=null)playerSizes[key]=saved;else playerSizes.Remove(key);
                }
            }finally{pendingSizes.Remove(key);}
            report.Text="Player не подтвердил точный размер. Проверьте окно и откройте выбор заново.";
            notice.Text=report.Text;
        };
        bool any=false;
        foreach(int limit in playerLimits){
            var next=current.Fit(limit);
            var button=Btn("",()=>resize(next,false),Line);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Content=Split(T("До "+limit+" × "+limit*9/16,14,White,true),T(next==null?"Уже помещается":next.Label+"   ·   −"+current.FewerPixels(next)+"% пикселей",13,next==null?Muted:Mint,true));
            button.IsEnabled=next!=null;any|=button.IsEnabled;
            Gap(choices,button,8);
        }
        if(saved!=null)Gap(choices,Btn("Вернуть "+saved.Original.Label,()=>resize(saved.Original,true),"#423760"),10);
        if(any||saved!=null)Gap(dialog.Body,Wrapped("При выходе Orbit попробует вернуть исходный размер, если управление по-прежнему разрешено, а положение и размер открытого окна не менялись.",12),14);
        else report.Text="Уменьшать окно не требуется.";
        Gap(dialog.Body,report,6);
        Gap(dialog.Body,cancel,12);
        dialog.ShowDialog();
    }
    static void WindowSizeTests(Action<bool,string> check){
        WatchTests(check);
        var source=new PlayerFrame{Handle=new IntPtr(7),Outer=new RectI(-1842,43,1936,1119),Client=new SizeI(1920,1080)};
        check(source.FewerPixels(source.Fit(960))==75&&source.FewerPixels(source.Fit(1280))==56&&source.FewerPixels(null)==0,"Window cap shows actual pixel-area change, not a claimed FPS or RAM saving");
        foreach(int limit in playerLimits){
            var scaled=source.Fit(limit);
            check(scaled.Client==new SizeI(limit,limit*9/16)&&scaled.Outer.Location==source.Outer.Location&&
                scaled.Outer.Width==limit+16&&scaled.Outer.Height==limit*9/16+39&&scaled.Fit(limit)==null,"Window size cap "+limit+" preserves frame and origin");
        }
        var wide=new PlayerFrame{Outer=new RectI(0,0,2576,1119),Client=new SizeI(2560,1080)};
        var portrait=new PlayerFrame{Outer=new RectI(0,0,1216,1639),Client=new SizeI(1200,1600)};
        check(wide.Fit(1280).Client==new SizeI(1280,540)&&portrait.Fit(960).Client==new SizeI(405,540),"Preserve ultrawide and portrait aspect ratio");
        var applied=source.Fit(960);
        check(applied.Fit(1600)==null&&applied.Matches(source.Fit(960)),"Do not enlarge an already small window");
        var edited=source.Fit(960);edited.Outer=new RectI(20,20,976,579);
        var saved=new SizeChange{Original=source,Applied=applied};
        check(CheckSize(saved,applied,false)==SizeAction.Restore&&CheckSize(saved,null,false)==SizeAction.Retry&&
            CheckSize(saved,applied,true)==SizeAction.Retry&&CheckSize(saved,source,false)==SizeAction.Leave&&
            CheckSize(saved,edited,false)==SizeAction.Leave,"Restore only a confirmed unchanged frame and retain unresolved changes for retry");
        check(!edited.Matches(applied)&&!source.Matches(applied),"Do not undo manual movement or a later resize");
        edited=source.Fit(960);edited.Handle=new IntPtr(8);
        check(!edited.Matches(applied)&&!HasWindowFrame(0x80000000)&&!HasWindowFrame(0x00C00000)&&HasWindowFrame(0x00CF0000),"Reject a replaced handle, borderless windows and fixed frames");
    }
}
