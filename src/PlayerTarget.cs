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
    FileStream lease;
    PlayerTarget(string path,FileStream held){file=path;lease=held;}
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
    internal static PlayerTarget Find(){
        FileStream held=null;
        try{
            string path=Players.PathToPlayer();
            if(!InstalledPath(path))return null;
            for(var parent=new DirectoryInfo(Path.GetDirectoryName(path));parent!=null;parent=parent.Parent)
                if((parent.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!ValidPublisher(path,held))return null;
            var target=new PlayerTarget(path,held);held=null;return target;
        }catch{return null;}
        finally{if(held!=null)held.Dispose();}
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
    public void Dispose(){if(lease!=null){lease.Dispose();lease=null;}}
}
