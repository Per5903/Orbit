using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

public class Profile {
    public string Key=Guid.NewGuid().ToString("N"), Name="", Group="", Note="", Place="";
    public bool Star,SharedSite;
    public DateTime Used,LastGameUtc;
    public string LastGamePlace="";
    public int Visits,LastActiveDay;
    public long ActiveSeconds,DaySeconds;
    public FarmRecord Work;
    public long UserId;
    public string TestSlot="";
    internal Profile Copy(){return (Profile)MemberwiseClone();}
}
public class Game {
    public string Title="", Id="", Group="";
}
public class Catalog {
    public List<Profile> Profiles=new List<Profile>();
    public List<Game> Games=new List<Game>();
    public bool ManageOwnLaunch=false,SharedForNew,Compact, Eco=true,LowRam,SortNames,ShowSkins=true,HideDuringPlay=true,PrioritizeGame=false,TrimAfterStart=false,EfficientBackground=true,QuietBackgroundTimers=true,RelieveMemory=false;
    public int WebSlots(){return LowRam?1:MaxWeb;}
    public int SharedCpu=0,MaxWeb=2,MaxPlayers=1,ReserveGB=5,CpuLimit=85,Spacing=1;
    public string Extras="",BenchPlace="1818";
    public string QuickPlace="1537690962", MainKey="";
    public List<string> QuickKeys=new List<string>();
    public List<string> FiveKeys;
    public string FivePlace="1537690962";
    List<SavedRoster> savedRosters=new List<SavedRoster>();
    public List<SavedRoster> SavedRosters {
        get{return savedRosters;}
        set{savedRosters=SavedRoster.ReadSafe(value);}
    }
    public int BenchCount=1,BenchSeconds=90,ViewMode=0;
    internal Catalog CopyProfiles(){
        var copy=(Catalog)MemberwiseClone();
        copy.Profiles=new List<Profile>(Profiles);
        copy.FiveKeys=FiveKeys==null?null:new List<string>(FiveKeys);
        copy.QuickKeys=new List<string>(QuickKeys??new List<string>());
        copy.savedRosters=savedRosters.ConvertAll(s=>s.Copy());
        return copy;
    }
}
static class Storage {
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitRoblox");
    static string FileName { get {return Path.Combine(Root,"catalog.dat");} }
    public static string Place(string value) {
        string raw=(value??"").Trim();
        if(raw.Length==0||raw.Length>2048||PrivateRoute(raw))return "";
        const string website=@"https://(?:www\.)?roblox\.com/(?:[a-z]{2}(?:-[a-z]{2})?/)?games/";
        var m=Regex.Match(raw,@"\A(?:("+website+@")([1-9][0-9]{0,18})(?:[/?#].*)?|"+
            website+@"start\?placeId=([1-9][0-9]{0,18})(?:&[^#\s]*)?|([1-9][0-9]{0,18}))\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!m.Success)return "";
        string id=m.Groups[2].Value+m.Groups[3].Value+m.Groups[4].Value;
        long n;return Int64.TryParse(id,out n)&&n>0?id:"";
    }
    internal static bool PrivateRoute(string input){
        return Regex.IsMatch(input??"", @"(?i)(?:[?&](?:privateServerLinkCode|linkCode|accessCode)=|roblox\.com/(?:share|share-links)\?[^#\s]*?(?:type=server|code=))",RegexOptions.CultureInvariant);
    }
    public static bool Sensitive(string input){
        if(PrivateRoute(input))return true;
        return Regex.IsMatch(input??"", @"(?im)(?:^\s*(?:\d+[.)]\s*)?@?[a-z0-9_]{1,20}\s*[:：]\s*\S|\.ROBLOSECURITY|_\|WARNING:-DO-NOT-SHARE)");
    }
    public static string NickOnly(string input){
        var m=Regex.Match(input.Trim(), @"\A(?:[0-9]+[.)]\s*)?@?([a-zA-Z0-9_]{1,20})\z");
        return m.Success?m.Groups[1].Value:"";
    }
    public static bool Valid(string name) {return Regex.IsMatch(name,@"\A[a-zA-Z0-9_]{1,20}\z");}
    // Last-used timestamps may be batched. All catalog transactions supersede older pending snapshots.
    static readonly object writeLock=new object();
    static long generation;
    static readonly object pendingLock=new object();
    static Task pending=Task.FromResult(true);
    static byte[] Serialize(Catalog data){return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));}
    public static void Save(Catalog data) {
        if(Orbit.Demo)return;
        // Preserve the earlier queued usage snapshot if this transaction fails.
        lock(writeLock){Write(Serialize(data));Interlocked.Increment(ref generation);}
    }
    public static Task SaveUsage(Catalog data) {
        if(Orbit.Demo)return Task.FromResult(true);
        byte[] snapshot=Serialize(data);
        string folder=Root;
        long serial=Interlocked.Increment(ref generation);
        lock(pendingLock){
            return pending=Task.Run(async delegate{
                await Task.Delay(130).ConfigureAwait(false);
                lock(writeLock)if(Interlocked.Read(ref generation)==serial&&Root==folder)Write(snapshot);
            });
        }
    }
    public static void FlushUsage(){
        Task final;lock(pendingLock)final=pending;
        final.GetAwaiter().GetResult();
    }
    static void Write(byte[] bytes) {
        Directory.CreateDirectory(Root);
        var encrypted=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
        string temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool pending=false;
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                pending=true;
                output.Write(encrypted,0,encrypted.Length);
                output.Flush(true);
            }
            if(File.Exists(FileName)) File.Replace(temp,FileName,FileName+".bak");
            else File.Move(temp,FileName);
            pending=false;
        }finally{
            if(pending)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public static Catalog Load() {
        if(!File.Exists(FileName))return Orbit.Isolated?new Catalog():Orbit.FreshCatalog();
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser);
        return new JavaScriptSerializer().Deserialize<Catalog>(Encoding.UTF8.GetString(bytes));
    }
}
