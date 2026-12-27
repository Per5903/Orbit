using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public static class CatalogTransactionTests {
    static bool Fails<T>(Action action) where T:Exception {
        try{action();return false;}catch(T){return true;}
    }

    // Run synchronously before other storage tests. A test host may supply a junction factory.
    public static void Run(Action<bool,string> check,Action<string,string> createJunction=null){
        string previous=Storage.Root;
        string temporary=Path.GetFullPath(Path.GetTempPath());
        string root=Path.Combine(temporary,"OrbitCatalog-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(root)||File.Exists(root))throw new IOException("Test directory already exists.");
        Directory.CreateDirectory(root);
        try{
            Storage.Root=root;
            var data=new JavaScriptSerializer().Deserialize<Catalog>("{}");
            check(data.QuickPlace=="1537690962"&&data.MainKey==""&&data.QuickKeys.Count==0,"Quick launch defaults for old catalogs");
            var p=new Profile{Star=true,TestSlot="fixture",UserId=42};
            var other=new Profile{Name="Other"};
            data.Profiles.Add(other);
            data.QuickKeys.Add(p.Key);data.QuickKeys.Add(other.Key);data.MainKey=p.Key;
            CatalogTransactions.SaveProfile(data,p,"First","Group","123","Note");
            check(Storage.Load().Profiles.Count==2&&data.Profiles[1]==p&&p.Star,"New card committed once");
            string web=Path.Combine(root,"Web"),catalog=Path.Combine(root,"catalog.dat");
            string folder=Path.Combine(web,p.Key);
            string nested=Path.Combine(folder,"Inner");
            string sibling=Path.Combine(web,other.Key);
            Directory.CreateDirectory(nested);Directory.CreateDirectory(sibling);
            string marker=Path.Combine(nested,"marker"),untouched=Path.Combine(sibling,"marker");
            File.WriteAllText(marker,"keep");File.WriteAllText(untouched,"other");
            var fresh=new Profile();
            using(File.Open(catalog,FileMode.Open,FileAccess.Read,FileShare.None)){
                check(Fails<IOException>(()=>CatalogTransactions.SaveProfile(data,p,"Next","G","456","Text"))
                    &&p.Name=="First"&&p.Group=="Group"&&p.Place=="123"&&p.Note=="Note","Failed edit leaves active card unchanged");
                check(Fails<IOException>(()=>CatalogTransactions.SaveProfile(data,fresh,"New","","",""))
                    &&data.Profiles.Count==2&&fresh.Name=="","Failed insert does not leave a phantom card");
                check(Fails<IOException>(()=>CatalogTransactions.DeleteProfile(data,p))&&File.ReadAllText(marker)=="keep"
                    &&data.Profiles.Contains(p)&&data.MainKey==p.Key&&data.QuickKeys.Count==2,"Disk failure before deleting browser data");
            }
            check(Storage.Load().Profiles[1].Name=="First"&&Directory.GetFiles(root,"*.tmp").Length==0,"Original catalog preserved and temporary files removed");
            CatalogTransactions.SaveProfile(data,p,"Next","G","456","Text");
            var edited=Storage.Load().Profiles[1];
            check(data.Profiles[1]==p&&p.Name=="Next"&&edited.Name=="Next"&&edited.Group=="G"&&edited.Note=="Text"
                &&edited.Place=="456"&&edited.Star&&edited.Key==p.Key&&edited.TestSlot=="fixture"&&edited.UserId==42,
                "Edit preserves references and noneditable fields");
            string key=p.Key;
            p.Key=@"..\escape";
            check(Fails<InvalidOperationException>(()=>CatalogTransactions.DeleteProfile(data,p)),"Reject malformed folder key");
            p.Key=other.Key.ToUpperInvariant();
            check(Fails<InvalidOperationException>(()=>CatalogTransactions.DeleteProfile(data,p)),"Reject duplicate folder key");
            p.Key=key;
            using(File.Open(marker,FileMode.Open,FileAccess.Read,FileShare.None)){
                check(Fails<IOException>(()=>CatalogTransactions.DeleteProfile(data,p))
                    &&Storage.Load().Profiles.Count==2&&data.Profiles.Contains(p),"Locked browser data leaves a retryable card");
            }
            var candidate=data.CopyProfiles();
            candidate.Profiles.Remove(p);
            bool committedBeforeCleanup=false;
            bool rolledBack=Fails<IOException>(()=>CatalogTransactions.CommitRemoval(data,candidate,delegate{
                committedBeforeCleanup=Storage.Load().Profiles.Count==1;
                throw new IOException("Simulated late file lock");
            }));
            check(rolledBack&&committedBeforeCleanup&&Storage.Load().Profiles[1].Key==p.Key&&data.Profiles[1]==p,
                "Late cleanup failure restores saved catalog and retains active references");
            if(createJunction!=null){
                string link=Path.Combine(nested,"Link");
                createJunction(link,sibling);
                try{
                    check(Fails<IOException>(()=>CatalogTransactions.DeleteProfile(data,p))
                        &&File.ReadAllText(untouched)=="other"&&File.Exists(marker)&&Storage.Load().Profiles.Count==2,
                        "Refuse nested junctions without changing either folder");
                }finally{Directory.Delete(link,false);}
            }
            CatalogTransactions.DeleteProfile(data,p);
            var saved=Storage.Load();
            check(saved.Profiles.Count==1&&saved.Profiles[0].Key==other.Key&&saved.MainKey==""&&data.MainKey==""
                &&saved.QuickKeys.SequenceEqual(new[]{other.Key})&&data.QuickKeys.SequenceEqual(saved.QuickKeys)
                &&!Directory.Exists(folder)&&File.ReadAllText(untouched)=="other","Retry removes only confirmed profile and quick-launch links");
            CatalogTransactions.SaveProfile(data,fresh,"New","","","");
            if(createJunction!=null){
                string link=Path.Combine(web,fresh.Key);
                createJunction(link,sibling);
                try{
                    check(Fails<IOException>(()=>CatalogTransactions.DeleteProfile(data,fresh))
                        &&File.ReadAllText(untouched)=="other"&&Storage.Load().Profiles.Count==2,
                        "Refuse junction at the profile folder");
                }finally{Directory.Delete(link,false);}
            }
            CatalogTransactions.DeleteProfile(data,fresh);
            check(Storage.Load().Profiles.Count==1&&data.Profiles[0]==other,"Card with no browser folder");
        }finally{
            Storage.Root=previous;
            if(Directory.Exists(root)&&String.Equals(Directory.GetParent(root).FullName,temporary.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)
                &&(File.GetAttributes(root)&FileAttributes.ReparsePoint)==0)Directory.Delete(root,true);
        }
    }
}
