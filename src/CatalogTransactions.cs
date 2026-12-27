using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class CatalogTransactions {
    static string Key(Catalog data,Profile p){
        Guid id;
        if(p==null||p.Key==null||p.Key.Length!=32||!Guid.TryParseExact(p.Key,"N",out id)||id==Guid.Empty)
            throw new InvalidOperationException("Некорректный ключ карточки. Изменения отменены.");
        if(data.Profiles.Any(x=>x!=p&&SameKey(x.Key,p.Key))||data.Profiles.Count(x=>x==p)>1)
            throw new InvalidOperationException("У нескольких карточек один ключ. Изменения отменены.");
        return id.ToString("N");
    }
    static bool SameKey(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static void Commit(Catalog next){
        try{Storage.Save(next);}
        catch(Exception ex){
            throw new IOException("Не удалось сохранить каталог. Проверьте свободное место и доступ к файлу, затем повторите.",ex);
        }
    }
    public static void SaveProfile(Catalog data,Profile p,string name,string group,string place,string note){
        Key(data,p);
        var next=data.CopyProfiles();
        int i=next.Profiles.IndexOf(p);
        var edited=p.Copy();
        edited.Name=name;edited.Group=group;edited.Place=place;edited.Note=note;
        if(i<0)next.Profiles.Add(edited);else next.Profiles[i]=edited;
        Commit(next);
        // Existing buttons and queues retain references to this exact object.
        p.Name=name;p.Group=group;p.Place=place;p.Note=note;
        if(i<0)data.Profiles.Add(p);
    }

    // Called only after the user confirms removal and the page has closed.
    public static void DeleteProfile(Catalog data,Profile p,Action deleteNamedSite=null){
        string key=Key(data,p);
        var next=data.CopyProfiles();
        if(!next.Profiles.Remove(p))throw new InvalidOperationException("Эта карточка уже удалена.");
        next.QuickKeys.RemoveAll(x=>SameKey(x,key));
        if(next.FiveKeys!=null)next.FiveKeys.RemoveAll(x=>SameKey(x,key));
        if(SameKey(next.MainKey,key))next.MainKey="";

        string root=Path.GetFullPath(Storage.Root);
        string web=Path.Combine(root,"Web");
        string folder=Path.Combine(web,key);
        if(p.SharedSite){
            if(deleteNamedSite==null&&Directory.Exists(Path.Combine(root,"WebShared")))
                throw new IOException("Сначала нужно закрыть именованный профиль сайта.");
            CommitRemoval(data,next,deleteNamedSite??delegate{});
        }else
        using(var home=OpenDirectory(root,false))
        using(var parent=home==null?null:OpenDirectory(web,false))
        using(var target=parent==null?null:OpenDirectory(folder,true)){
            // Detect locks and links before changing either the catalog or browser files.
            if(target!=null)Visit(folder,target,false);
            CommitRemoval(data,next,delegate{if(target!=null)Visit(folder,target,true);});
        }
        data.Profiles.Remove(p);
        data.QuickKeys=next.QuickKeys;
        data.FiveKeys=next.FiveKeys;
        data.MainKey=next.MainKey;
    }
    internal static void CommitRemoval(Catalog data,Catalog next,Action removeFiles){
        Commit(next);
        try{removeFiles();}
        catch(Exception cleanup){
            try{Storage.Save(data);}
            catch(Exception rollback){
                throw new IOException("Ошибка очистки и восстановления каталога на диске. Карточка осталась в памяти. Проверьте доступ к диску и сохраните её снова до выхода.",
                    new AggregateException(cleanup,rollback));
            }
            throw new IOException("Карточка восстановлена. Часть файлов могла быть удалена. Закройте страницу, дождитесь освобождения папки и повторите удаление.",cleanup);
        }
    }

    // Hold each parent without FILE_SHARE_DELETE. Open each child without following
    // reparse points and delete only through the handle whose attributes we checked.
    const uint ReadAttributes=0x80,DeleteAccess=0x10000,OpenExisting=3;
    const uint OpenReparsePoint=0x00200000,BackupSemantics=0x02000000;
    const int FileAttributeTagInfo=9,FileDispositionInfo=4;
    [StructLayout(LayoutKind.Sequential)] struct TagInfo { public FileAttributes Attributes;public uint Tag; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,FileShare share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int cls,out TagInfo info,uint size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle h,int cls,ref byte value,uint size);
    static IOException Unavailable(int error){
        return new IOException("Папка сайта занята или недоступна. Закройте страницу, дождитесь освобождения файлов и повторите удаление.",new Win32Exception(error));
    }
    static SafeFileHandle OpenDirectory(string path,bool deleting){
        bool dir;
        var h=OpenEntry(path,deleting,out dir);
        if(h!=null&&!dir){h.Dispose();throw new IOException("Вместо папки сайта найден файл. Удаление отменено.");}
        return h;
    }
    static SafeFileHandle OpenEntry(string path,bool deleting,out bool dir){
        dir=false;
        var h=CreateFile(path,ReadAttributes|(deleting?DeleteAccess:0),FileShare.ReadWrite,IntPtr.Zero,
            OpenExisting,OpenReparsePoint|BackupSemantics,IntPtr.Zero);
        if(h.IsInvalid){
            int error=Marshal.GetLastWin32Error();
            h.Dispose();
            if(error==2||error==3)return null;
            throw Unavailable(error);
        }
        try{
            TagInfo info;
            if(!GetFileInformationByHandleEx(h,FileAttributeTagInfo,out info,8))throw Unavailable(Marshal.GetLastWin32Error());
            if((info.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("В папке сайта обнаружена ссылка или точка подключения. Удаление отменено.");
            dir=(info.Attributes&FileAttributes.Directory)!=0;
            if(deleting&&!dir&&(info.Attributes&FileAttributes.ReadOnly)!=0)
                throw new IOException("Файл сайта доступен только для чтения. Проверьте права и повторите удаление.");
            return h;
        }catch{h.Dispose();throw;}
    }
    static void Visit(string directory,SafeFileHandle handle,bool remove){
        foreach(string child in Directory.GetFileSystemEntries(directory)){
            bool dir;
            using(var h=OpenEntry(child,true,out dir)){
                if(h==null)continue;
                if(dir)Visit(child,h,remove);
                else if(remove)DeleteEntry(h);
            }
        }
        if(remove)DeleteEntry(handle);
    }
    static void DeleteEntry(SafeFileHandle h){
        byte delete=1;
        if(!SetFileInformationByHandle(h,FileDispositionInfo,ref delete,1))throw Unavailable(Marshal.GetLastWin32Error());
    }
}
