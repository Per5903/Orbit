using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

partial class Orbit {
    static class CatalogRecoveryTests {
        static byte[] Fixture(object value){
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value));
            return ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
        }
        static bool Blocked(Action action){
            try{action();return false;}
            catch(IOException){return true;}
            catch(InvalidDataException){return true;}
            catch(UnauthorizedAccessException){return true;}
        }
        internal static void Run(Action<bool,string> check){
            if(!Headless||Demo||!testingMode||!IsTestRoot(Storage.Root))
                throw new InvalidOperationException("Catalog recovery tests need an isolated test directory.");
            // The test host removes this tree with its sandbox. No changes to Storage.Root.
            string root=Path.Combine(Storage.Root,"Recovery-"+Guid.NewGuid().ToString("N"));
            string primary=Path.Combine(root,"catalog.dat"),backup=primary+".bak";
            Func<string,bool> unexpected=delegate{throw new InvalidOperationException("Unexpected recovery question.");};
            Func<string,bool> accept=delegate{return true;};
            Func<string,bool> reject=delegate{return false;};
            var db=new Catalog();
            var account=new Profile{Name="RecoveryFixture",SharedSite=true};
            db.Profiles.Add(account);
            db.Games.Add(new Game{Title="Fixture",Id="123"});
            var good=Fixture(db);
            var broken=new byte[]{1,3,7,9};
            check(CatalogRecovery.Read(root,unexpected).Profiles.Count==0&&!Directory.Exists(root),
                "Fresh install does not write or ask about recovery");
            Directory.CreateDirectory(root);
            File.WriteAllBytes(backup,good);
            check(CatalogRecovery.Read(root,reject)==null&&!File.Exists(primary)&&File.ReadAllBytes(backup).SequenceEqual(good),
                "Declining a missing catalog leaves the backup alone");
            var result=CatalogRecovery.Read(root,accept);
            check(result.Profiles.Single().Key==account.Key&&result.Profiles.Single().SharedSite&&result.Games.Single().Id=="123"&&
                File.ReadAllBytes(primary).SequenceEqual(good)&&File.ReadAllBytes(backup).SequenceEqual(good),
                "A missing catalog is restored from the unchanged encrypted backup");
            using(File.Open(backup,FileMode.Open,FileAccess.Read,FileShare.None))
                check(CatalogRecovery.Read(root,unexpected).Profiles.Single().Name==account.Name,
                    "A valid primary does not require opening the backup");
            using(File.Open(primary,FileMode.Open,FileAccess.Read,FileShare.None))
                check(Blocked(()=>CatalogRecovery.Read(root,unexpected)),"A locked primary is not considered missing or damaged");
            File.WriteAllBytes(primary,broken);
            using(File.Open(primary,FileMode.Open,FileAccess.Read,FileShare.Read))
                check(Blocked(()=>CatalogRecovery.Read(root,accept))&&File.ReadAllBytes(primary).SequenceEqual(broken)&&
                    File.ReadAllBytes(backup).SequenceEqual(good)&&Directory.GetFiles(root).Length==2,
                    "A readable primary held by another reader is never replaced");
            check(CatalogRecovery.Read(root,reject)==null&&File.ReadAllBytes(primary).SequenceEqual(broken)&&Directory.GetFiles(root).Length==2,
                "Declining a damaged catalog keeps both files without staging");
            check(Blocked(()=>CatalogRecovery.Read(root,delegate{
                File.WriteAllBytes(primary,good);return true;
            }))&&File.ReadAllBytes(primary).SequenceEqual(good)&&Directory.GetFiles(root).Length==2,
                "Do not replace a catalog repaired during confirmation");
            File.WriteAllBytes(primary,broken);
            check(Blocked(()=>CatalogRecovery.Read(root,delegate{
                File.WriteAllBytes(backup,broken);return true;
            }))&&File.ReadAllBytes(primary).SequenceEqual(broken)&&Directory.GetFiles(root).Length==2,
                "A changed backup cancels recovery and removes the staged file");
            foreach(var invalid in new[]{broken,Fixture(new{}),Fixture(new{Profiles=new[]{new{Name="NoKey"}}}),
                Fixture(new{Profiles=new[]{account,account}})}){
                File.WriteAllBytes(backup,invalid);
                check(Blocked(()=>CatalogRecovery.Read(root,unexpected))&&File.ReadAllBytes(primary).SequenceEqual(broken)&&
                    File.ReadAllBytes(backup).SequenceEqual(invalid),"Reject damaged, incomplete or ambiguous backup data without writing");
            }
            File.WriteAllBytes(backup,good);
            result=CatalogRecovery.Read(root,accept);
            var saved=Directory.GetFiles(root,"catalog.dat.damaged-*");
            check(result.Profiles.Single().Key==account.Key&&saved.Length==1&&File.ReadAllBytes(saved[0]).SequenceEqual(broken)&&
                File.ReadAllBytes(primary).SequenceEqual(good)&&File.ReadAllBytes(backup).SequenceEqual(good)&&Directory.GetFiles(root).Length==3,
                "Restore preserves the encrypted backup and the full damaged original");
        }
    }
}
