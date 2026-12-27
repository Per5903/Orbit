using System;
using System.IO;
using System.Linq;

partial class Orbit {
    internal static bool Demo {get;private set;}
    internal static bool Isolated {get;private set;}
    internal static bool Headless {get;private set;}
    static string testArtFolder;
    static bool SetTestOutput(){
        string parent=Environment.CurrentDirectory;
        testArtFolder=Path.Combine(parent,"demoSkins");
        if(!Headless||!Isolated)return false;
        foreach(var root in new[]{parent,Path.GetTempPath()}){
            try{
                string dir=Path.Combine(root,"Orbit.TestResults-"+Guid.NewGuid().ToString("N"));
                if(Directory.Exists(dir))continue;
                Directory.CreateDirectory(dir);
                if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
                Environment.CurrentDirectory=dir;
                return true;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return false;
    }
    static bool IsTestRoot(string root){
        if(!Isolated||String.IsNullOrEmpty(root))return false;
        const string prefix="OrbitTests";
        string folder=Path.GetFileName(root);
        Guid id;
        return folder.StartsWith(prefix,StringComparison.Ordinal)&&
            Guid.TryParseExact(folder.Substring(prefix.Length),"N",out id)&&id!=Guid.Empty&&
            String.Equals(Path.GetFullPath(root),Path.GetFullPath(Path.Combine(Path.GetTempPath(),folder)),StringComparison.OrdinalIgnoreCase);
    }
    static Catalog DemoCatalog(){
        var db=new Catalog();
        foreach(string name in new[]{"LunarFox","Mango_02","NovaRunner","CobaltSky","Mooncake_5","PixelRider"}){
            int i=db.Profiles.Count;
            db.Profiles.Add(new Profile{Name=name,Group=i%2==0?"Основные":"Друзья",Star=i<2,
                Note=i==0?"Строительство и тесты":""});
        }
        FillSampleWork(db,DateTime.Today);
        db.FiveKeys=db.Profiles.Take(5).Select(p=>p.Key).ToList();
        return db;
    }
    bool DemoBlocked(){
        if(!Isolated&&!Demo)return false;
        if(!Demo)return true;
        notice.Text="Демо   ·   Сайт и Player отключены. Для своих аккаунтов откройте Orbit.exe без параметра --demo.";
        return true;
    }
    void DemoCheck(){
        // A self-contained smoke test. Never call Open or Start with a real profile.
        if(!Demo||!Headless||!testingMode||data.Profiles.Count!=6||!IsTestRoot(Storage.Root)){
            Environment.ExitCode=1;File.WriteAllText("demo-check.txt","Isolation precondition failed");Close();return;
        }
        try{
            var p=data.Profiles[0];
            System.Windows.Media.GlyphTypeface embedded;
            if(!new System.Windows.Media.Typeface(InterfaceType,System.Windows.FontStyles.Normal,System.Windows.FontWeights.Normal,System.Windows.FontStretches.Normal)
                .TryGetGlyphTypeface(out embedded)||embedded.FontUri.Scheme!="pack")
                throw new InvalidOperationException("The embedded UI typeface is unavailable.");
            bool blocked=!Open(p,"home");
            StartCard(p,Bee);OpenNative(Bee);StartJourney();Launch();
            Navigate(FarmTab);IncrementFarm(new[]{p});UndoFarm();Navigate("Все аккаунты");
            if(!blocked||sessions.Count!=0||seen.Count!=0||plan!=null||IsActive||
                Directory.Exists(Storage.Root)||p.Work.Amount!=8)Environment.ExitCode=1;
        }catch(Exception e){File.WriteAllText("demo-check.txt",e.ToString());Environment.ExitCode=1;}
        Close();
    }
}
