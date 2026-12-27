using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

partial class Ui {
    internal static bool ConfirmCatalogRecovery(string question){
        return !Orbit.Isolated&&Prompt(null,question,true);
    }
}

// Startup only, before any catalog writes are queued. A null result cancels startup.
static class CatalogRecovery {
    internal static Catalog Load(){
        if(Orbit.Isolated)return new Catalog();
        return Read(Storage.Root,Ui.ConfirmCatalogRecovery);
    }

    // File.Exists also returns false for access errors. Only actual absence is a
    // reason to offer a first run or to install a missing primary file.
    static byte[] ReadFile(string path){
        FileAttributes flags;
        try{flags=File.GetAttributes(path);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        if((flags&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
            throw new IOException("Ожидался обычный файл каталога. Открытие отменено.");
        return File.ReadAllBytes(path);
    }

    static Catalog Decode(byte[] encrypted){
        if(encrypted==null||encrypted.Length==0)return null;
        try{
            var bytes=ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);
            var serializer=new JavaScriptSerializer();
            var raw=serializer.DeserializeObject(new UTF8Encoding(false,true).GetString(bytes)) as IDictionary<string,object>;
            object value;
            if(raw==null||!raw.TryGetValue("Profiles",out value))return null;
            var entries=value as IList;
            if(entries==null)return null;
            // Profile's constructor generates a key for new cards. Never invent
            // a replacement site identity when a saved key is missing.
            var keys=new HashSet<Guid>();
            foreach(var entry in entries){
                var fields=entry as IDictionary<string,object>;
                Guid key;
                if(fields==null||!fields.TryGetValue("Key",out value)||
                    !Guid.TryParseExact(value as string,"N",out key)||key==Guid.Empty||!keys.Add(key))return null;
            }
            var db=serializer.ConvertToType<Catalog>(raw);
            if(db==null||db.Profiles==null||db.Profiles.Count!=keys.Count||db.Games==null||db.QuickKeys==null)return null;
            foreach(var p in db.Profiles)
                if(p==null||!Storage.Valid(p.Name)||p.Group==null||p.Note==null||p.Place==null)return null;
            foreach(var g in db.Games)
                if(g==null||String.IsNullOrWhiteSpace(g.Title)||String.IsNullOrEmpty(g.Id)||Storage.Place(g.Id)!=g.Id)return null;
            return db;
        }catch(CryptographicException){return null;}
         catch(ArgumentException){return null;}
         catch(InvalidOperationException){return null;}
         catch(InvalidCastException){return null;}
         catch(FormatException){return null;}
         catch(OverflowException){return null;}
    }

    internal static Catalog Read(string root,Func<string,bool> confirm){
        string path=Path.Combine(root,"catalog.dat"),backup=path+".bak";
        var original=ReadFile(path);
        var current=Decode(original);
        if(current!=null)return current;
        var copy=ReadFile(backup);
        if(original==null&&copy==null)return Orbit.Isolated?new Catalog():Orbit.FreshCatalog();
        var restored=Decode(copy);
        if(restored==null)throw new InvalidDataException(
            "Не удалось открыть каталог или его резервную копию. Проверьте файлы и учётную запись Windows. Данные не изменены.");
        string reason=original==null?"Файл каталога отсутствует.":
            "Не удалось прочитать каталог. Прежний файл сохранится отдельно.";
        if(!confirm(reason+"\n\nВосстановить каталог из резервной копии? В ней профилей — "+restored.Profiles.Count+
            ". Последние изменения могут отсутствовать.\n\nПри отказе Orbit закроется без изменений."))return null;

        // Stage the exact encrypted bytes next to the destination. Storage.Save
        // would rotate the damaged primary into the only known good backup.
        string suffix=Guid.NewGuid().ToString("N"),temp=path+"."+suffix+".tmp";
        bool staged=false;
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                staged=true;
                output.Write(copy,0,copy.Length);
                output.Flush(true);
            }
            // A user may have repaired or replaced either file while the dialog was open.
            if(!Same(copy,ReadFile(backup))||!Same(original,ReadFile(path)))
                throw new IOException("Файлы каталога изменились. Откройте Orbit повторно для новой проверки.");
            if(original==null)File.Move(temp,path);
            else{
                // A readable catalog can still be read-only or held by another
                // program. Check write access without truncating or editing it.
                using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
                File.Replace(temp,path,path+".damaged-"+suffix);
            }
            staged=false;
        }finally{
            if(staged)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return restored;
    }

    static bool Same(byte[] a,byte[] b){
        return a==null?b==null:b!=null&&a.SequenceEqual(b);
    }
}
