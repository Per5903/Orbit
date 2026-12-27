using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Linq;

// Only the installed, signed Roblox client can receive a one-use launch from a game page.
// Hold the verified file open across dispatch. Never persist or parse sign-in material.
sealed class PlayerTarget : IDisposable {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfoNative {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        public IntPtr Handle,Subject;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct TrustData {
        public uint Size;
        public IntPtr Policy,Sip;
        public uint UI,Revocation,Choice;
        public IntPtr File;
        public uint Action;
        public IntPtr State,Url;
        public uint Flags,Context;
        public IntPtr Signature;
    }
    [DllImport("wintrust.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
    static bool ValidPublisher(string path,FileStream stream){
        var file=new FileInfoNative{Size=(uint)Marshal.SizeOf(typeof(FileInfoNative)),Name=path,Handle=stream.SafeFileHandle.DangerousGetHandle()};
        IntPtr ptr=Marshal.AllocHGlobal((int)file.Size);
        try{
            Marshal.StructureToPtr(file,ptr,false);
            var guid=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),UI=2,Choice=1,File=ptr,Action=1,Flags=0x1000};
            try{if(WinVerifyTrust(new IntPtr(-1),ref guid,ref data)!=0)return false;}
            finally{data.Action=2;WinVerifyTrust(new IntPtr(-1),ref guid,ref data);}
            using(var signer=X509Certificate.CreateFromSignedFile(path))
            using(var cert=new X509Certificate2(signer))
                return String.Equals(cert.GetNameInfo(X509NameType.SimpleName,false),"Roblox Corporation",StringComparison.OrdinalIgnoreCase);
        }finally{
            Marshal.DestroyStructure(ptr,typeof(FileInfoNative));
            Marshal.FreeHGlobal(ptr);
        }
    }
    readonly string file;
    FileStream lease,library;
    PlayerTarget(string path,FileStream held,FileStream module){file=path;lease=held;library=module;}
    internal static bool InstalledPath(string path){
        if(String.IsNullOrEmpty(path)||!Path.IsPathRooted(path))return false;
        string normalized=Path.GetFullPath(path);
        if(!String.Equals(normalized,path,StringComparison.OrdinalIgnoreCase)||
            !String.Equals(Path.GetFileName(normalized),"RobloxPlayerBeta.exe",StringComparison.OrdinalIgnoreCase))return false;
        string version=Path.GetDirectoryName(normalized);
        if(String.IsNullOrEmpty(version)||!Path.GetFileName(version).StartsWith("version-",StringComparison.OrdinalIgnoreCase))return false;
        foreach(var folder in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
            string baseFolder=Environment.GetFolderPath(folder);
            if(baseFolder!=""&&String.Equals(Path.GetDirectoryName(version),Path.Combine(baseFolder,"Roblox","Versions"),StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }
    // Prefer the registered client only when both binaries verify. Never
    // invoke the shell handler. A failed launch must not retry other clients.
    internal static T ChooseVerified<T>(string[] paths,string preferred,Func<string,T> verify) where T:class,IDisposable {
        T choice=null;
        try{
            if(preferred!=null&&paths.Contains(preferred,StringComparer.OrdinalIgnoreCase)){
                var installed=verify(preferred);
                if(installed!=null)return installed;
            }
            foreach(string path in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
                if(String.Equals(path,preferred,StringComparison.OrdinalIgnoreCase))continue;
                T found=verify(path);
                if(found==null)continue;
                if(choice!=null){found.Dispose();return null;}
                choice=found;
            }
            var accepted=choice;choice=null;return accepted;
        }finally{if(choice!=null)choice.Dispose();}
    }
    static Version FileBuild(string path){
        var info=FileVersionInfo.GetVersionInfo(path);
        return FullBuild(info.FileVersion,new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart));
    }
    // FilePrivatePart is a WORD. The signed FileVersion string can carry a longer revision.
    internal static Version FullBuild(string display,Version binary){
        Version full;
        if(!Version.TryParse((display??"").Replace(',','.').Replace(" ",""),out full)||
           !SameRelease(binary,full)||full.Build!=binary.Build||(full.Revision&65535)!=binary.Revision)return binary;
        return full;
    }
    internal static bool SameRelease(Version registered,Version candidate){
        return registered!=null&&candidate!=null&&candidate.Major==registered.Major&&
            candidate.Minor==registered.Minor&&candidate.Build>=0&&candidate.Revision>=0;
    }
    // Called only on demand. No arbitrary paths, command lines or persistent per-account settings.
    internal static Version[] OtherBuilds(){
        try{
            string preferred;
            string[] paths=Players.PlayerPaths(out preferred);
            if(preferred==null)return new Version[0];
            using(var normal=VerifyPair(preferred)){
                if(normal==null)return new Version[0];
                var current=FileBuild(preferred);
                var choices=new System.Collections.Generic.List<Version>();
                foreach(var path in paths.Where(p=>!String.Equals(preferred,p,StringComparison.OrdinalIgnoreCase))){
                    using(var target=VerifyPair(path)){
                        if(target==null)continue;
                        var version=FileBuild(path);
                        if(version!=current&&SameRelease(current,version))choices.Add(version);
                    }
                }
                return choices.GroupBy(v=>v).Where(g=>g.Count()==1).Select(g=>g.Key).OrderByDescending(v=>v).ToArray();
            }
        }catch{return new Version[0];}
    }
    internal static PlayerTarget Find(Version requested=null){
        try{
            string preferred;
            var paths=Players.PlayerPaths(out preferred);
            if(paths.Length==0)return null;
            if(requested==null)return ChooseVerified(paths,preferred,VerifyPair);
            if(preferred==null)return null;
            // Revalidate the registered release and keep the chosen signed EXE + DLL leased.
            // If an installation changed, never retry another binary or suppress an update.
            using(var normal=VerifyPair(preferred)){
                if(normal==null||!SameRelease(FileBuild(preferred),requested))return null;
                return ChooseVerified<PlayerTarget>(paths,null,path=>{
                    var target=VerifyPair(path);
                    if(target==null)return null;
                    try{if(FileBuild(path)==requested){var found=target;target=null;return found;}return null;}
                    finally{if(target!=null)target.Dispose();}
                });
            }
        }catch{return null;}
    }
    internal static bool PlayerName(string original){
        return String.Equals(original,"RobloxApp.exe",StringComparison.OrdinalIgnoreCase)||
            String.Equals(original,"RobloxPlayerBeta.exe",StringComparison.OrdinalIgnoreCase);
    }
    static PlayerTarget VerifyPair(string path){
        FileStream held=null,module=null;
        try{
            if(!InstalledPath(path))return null;
            for(var parent=new DirectoryInfo(Path.GetDirectoryName(path));parent!=null;parent=parent.Parent)
                if((parent.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            string dll=Path.ChangeExtension(path,".dll");
            if(((File.GetAttributes(path)|File.GetAttributes(dll))&FileAttributes.ReparsePoint)!=0)return null;
            held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!ValidPublisher(path,held)||!PlayerName(FileVersionInfo.GetVersionInfo(path).OriginalFilename))return null;
            module=new FileStream(dll,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!ValidPublisher(dll,module))return null;
            var target=new PlayerTarget(path,held,module);held=module=null;return target;
        }catch{return null;}
        finally{if(held!=null)held.Dispose();if(module!=null)module.Dispose();}
    }
    internal static bool OfficialOrigin(string origin){
        return String.Equals(origin,"https://www.roblox.com",StringComparison.OrdinalIgnoreCase)||
            String.Equals(origin,"https://www.roblox.com/",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool GameSource(string source,string place){
        if(String.IsNullOrEmpty(place)||Storage.Place(place)!=place||String.IsNullOrEmpty(source))return false;
        return Storage.Place(source)==place&&source.StartsWith("https://www.roblox.com/",StringComparison.OrdinalIgnoreCase)&&
            source.IndexOf("/games/start?",StringComparison.OrdinalIgnoreCase)<0&&
            source.IndexOf('\\')<0;
    }
    internal static bool SingleProtocolArgument(string value){
        if(String.IsNullOrEmpty(value)||value.Length>8192)return false;
        if(!value.StartsWith("roblox-player:1+launchmode:play+",StringComparison.OrdinalIgnoreCase)||value.Length<=32)return false;
        foreach(char ch in value)if(ch<33||ch>126||ch=='"'||ch=='\\')return false;
        return true;
    }
    // This method is not a general URL launcher. No shell, no user-supplied path or switches.
    public Process OpenApp(){
        if(lease==null)throw new InvalidOperationException("Player недоступен.");
        Players.RequireFreePlayer();
        return Process.Start(new ProcessStartInfo(file,"-app"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
    }
    public Process OpenPlace(string place){
        if(lease==null||String.IsNullOrEmpty(place)||Storage.Place(place)!=place)throw new InvalidOperationException("Проверьте номер игры.");
        Players.RequireFreePlayer();
        return Process.Start(new ProcessStartInfo(file,"roblox://placeId="+place){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
    }
    // Only this exception guarantees Process.Start was never attempted.
    internal sealed class RefusedBeforeStart : InvalidOperationException {}
    public Process Dispatch(string protocol,PartySession party=null){
        try{
            if(lease==null||!SingleProtocolArgument(protocol))throw new InvalidOperationException();
            if(party==null)Players.RequireFreePlayer();else party.Reserve();
        }catch(Exception){throw new RefusedBeforeStart();}
        try{
            return Process.Start(new ProcessStartInfo(file,"\""+protocol+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
        }catch{throw new InvalidOperationException("Не удалось запустить установленный Roblox Player.");}
    }
    public void Dispose(){if(lease!=null){lease.Dispose();lease=null;}if(library!=null){library.Dispose();library=null;}}
}
