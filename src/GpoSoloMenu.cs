using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MenuCheck=GpoAccessible.MenuCheck;

partial class Orbit {
    Button singleMenuButton;
    TextBlock singleMenuHint;
    CancellationTokenSource singleMenuStop;
    GpoWindow singleMenuTarget;
    const string SoloHint="Разверните Player и откройте главное меню GPO. Код не нужен.";

    // A handwritten label cannot enroll an existing window. SoloAccepted is set
    // only at the successful end of this manager's one-card launch.
    bool SingleMenuOwner(out Profile account,out string key){
        account=null;key=null;
        if(Isolated||testingMode||closedApp||closingPrompt||tab!=FiveTab||partyRoute!=PartyRoute.Gpo||
            gpoGroup.Active||PlayingBusy()||playerDialogOpen||sessions.Count!=0||!goodSnapshot||
            elapsed.Elapsed.TotalSeconds-snapshotAt>5||seen.Count!=1||resources==null||
            !resources.Complete||resources.Idle.Count!=0)return false;
        key=seen.Keys.First();
        SiteGame site;string owner;
        if(!LaunchFlight.Strong(key)||!gameLinks.TryGetValue(key,out site)||!site.SoloAccepted||
            site.NativeIdentity!=key||site.Place!=GpoPlace||!site.Evidence.ConfirmedForStatistics||
            ConnectionIssue(site)!=""||site.Since<0||elapsed.Elapsed.TotalSeconds-site.Since<10||
            !labels.TryGetValue(key,out owner)||owner!=site.Owner)return false;
        if(data.Profiles.Count(p=>p.Key==owner)!=1)return false;
        account=data.Profiles.First(p=>p.Key==owner);
        return account!=null&&LinkedKey(account)==key&&InviteNick(account.Name);
    }
    void SingleMenuPanel(StackPanel top){
        singleMenuButton=Btn("Проверить меню GPO",CheckSingleMenu,"#21403D",Mint);
        singleMenuButton.ToolTip="Только проверка через Windows. Без нажатий, ввода и переключения окна.";
        singleMenuButton.FontSize=13;
        singleMenuHint=Wrapped(SoloHint,12,"#D6C9FF");
        singleMenuHint.Margin=new Thickness(10,0,0,0);
        singleMenuHint.VerticalAlignment=VerticalAlignment.Center;
        Gap(top,Split(singleMenuHint,singleMenuButton),8);
        RefreshSingleMenu();
    }
    void RefreshSingleMenu(){
        if(singleMenuButton==null&&singleMenuStop==null)return;
        Profile account;string key;
        bool ready=SingleMenuOwner(out account,out key);
        if(singleMenuStop!=null&&(!ready||singleMenuTarget==null||singleMenuTarget.Native!=key||
            singleMenuTarget.Owner!=account.Key||singleMenuTarget.Nick!=account.Name))singleMenuStop.Cancel();
        if(tab!=FiveTab||partyRoute!=PartyRoute.Gpo||seen.Count!=1||gpoGroup.Active||plan!=null){
            singleMenuButton=null;singleMenuHint=null;return;
        }
        if(singleMenuButton==null)return;
        bool enabled=ready&&singleMenuStop==null&&(activeRead==null||activeRead.IsCompleted);
        if(!ready)singleMenuHint.Text="Нужно подтверждённое подключение GPO из одной карточки Orbit.";
        else if(singleMenuStop!=null)singleMenuHint.Text="Проверяем доступность меню…";
        else if(!singleMenuButton.IsEnabled&&enabled)singleMenuHint.Text=SoloHint;
        singleMenuButton.IsEnabled=enabled;
    }
    bool CurrentSingleMenu(GpoWindow target){
        Profile p;string key;
        return SingleMenuOwner(out p,out key)&&target.Native==key&&seen[key]==target.Pid&&
            p.Key==target.Owner&&p.Name==target.Nick&&target.Same();
    }
    async void CheckSingleMenu(){
        Profile p;string key;
        if(singleMenuStop!=null||activeRead!=null&&!activeRead.IsCompleted||!SingleMenuOwner(out p,out key)){
            RefreshSingleMenu();return;
        }
        var result=MenuCheck.Window;
        using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(4))){
            var token=stop.Token;
            singleMenuStop=stop;
            try{
                int id=seen[key];
                using(var process=Process.GetProcessById(id)){
                    if(process.SessionId!=Players.Session||LoadMeter.Key(process)!=key||
                        process.ProcessName!="RobloxPlayerBeta"||process.HasExited)return;
                    var target=singleMenuTarget=new GpoWindow(id,process.MainWindowHandle,key,p.Key,p.Name);
                    if(!CurrentSingleMenu(target))return;
                    RefreshSingleMenu();
                    var read=Task.Run(()=>GpoAccessible.InspectMenu(target.Handle,id,
                        ()=>!token.IsCancellationRequested&&target.Same(),target.Nick),token);
                    activeRead=read;
                    if(await Task.WhenAny(read,Task.Delay(4000,token))!=read)return;
                    var status=await read;
                    if(!token.IsCancellationRequested&&CurrentSingleMenu(target)){
                        result=status;
                        if(result==MenuCheck.Ready)MarkMenuObserved(key);
                    }
                }
            }catch(Exception){result=MenuCheck.Window;}
            finally{
                stop.Cancel();singleMenuStop=null;singleMenuTarget=null;
                RefreshSingleMenu();
                if(!closedApp&&singleMenuHint!=null){
                    string message=result==MenuCheck.Ready?"Найдены меню, ник игрока и кнопка Private Servers.":GpoMenu.Reason(result);
                    singleMenuHint.Text=message;notice.Text=message;
                }
            }
        }
    }
}
