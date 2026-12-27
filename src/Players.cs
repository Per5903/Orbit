using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

static class Players {
    public static bool LaunchAllowed(bool complete,int running){return complete&&running==0;}
    public static void RequireFreePlayer(){
        if(Orbit.Isolated)throw new InvalidOperationException("В изолированном режиме запуск отключён.");
        using(var current=Capture())if(!LaunchAllowed(current.Complete,current.All.Count))
            throw new InvalidOperationException("Player уже работает или список окон недоступен. Текущая игра сохранена.");
    }
    public static readonly int Session=Process.GetCurrentProcess().SessionId;
    internal sealed class Batch : IDisposable {
        public readonly List<Process> All=new List<Process>();
        public Process[] Windows,WithoutWindow;
        public bool Complete=true;
        public void Dispose(){foreach(var p in All)p.Dispose();}
    }
    public static Batch Capture(bool empty=false){
        var batch=new Batch();
        var visible=new List<Process>();var hidden=new List<Process>();
        Process[] list;
        try{list=empty||Orbit.Isolated?new Process[0]:Process.GetProcessesByName("RobloxPlayerBeta");}
        catch{list=new Process[0];batch.Complete=false;}
        foreach(var p in list){
            try{
                if(p.SessionId!=Session){p.Dispose();continue;}
                var handle=p.MainWindowHandle;
                batch.All.Add(p);
                (handle==IntPtr.Zero?hidden:visible).Add(p);
            }catch{p.Dispose();batch.Complete=false;}
        }
        batch.Windows=visible.OrderBy(p=>p.Id).ToArray();
        batch.WithoutWindow=hidden.ToArray();
        return batch;
    }
    public static Process[] Windows(){
        var batch=Capture();
        foreach(var p in batch.WithoutWindow)p.Dispose();
        return batch.Windows;
    }
    public static int[] Ids(){
        var windows=Windows();
        try{return windows.Select(p=>p.Id).ToArray();}
        finally{foreach(var p in windows)p.Dispose();}
    }
    public static string[] PlayerPaths(out string preferred){
        preferred=null;
        if(Orbit.Isolated)return new string[0];
        var paths=new List<string>();
        try{
            string command=Registry.GetValue(@"HKEY_CLASSES_ROOT\roblox-player\shell\open\command","","") as string;
            string registered=(command??"").Split('"').ElementAtOrDefault(1);
            if(PlayerTarget.InstalledPath(registered)&&File.Exists(registered)){paths.Add(registered);preferred=registered;}
        }catch(Exception){}
        foreach(var folder in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
            string root=Environment.GetFolderPath(folder);
            if(root=="")continue;
            root=Path.Combine(root,"Roblox","Versions");
            try{
                if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)continue;
                foreach(string dir in Directory.EnumerateDirectories(root,"version-*").Take(32)){
                    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
                    string path=Path.Combine(dir,"RobloxPlayerBeta.exe");
                    if(PlayerTarget.InstalledPath(path)&&File.Exists(path))paths.Add(path);
                }
            }catch(UnauthorizedAccessException){}catch(IOException){}
        }
        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static Process Start(){
        RequireFreePlayer();
        using(var target=PlayerTarget.Find()){
            if(target==null)throw new InvalidOperationException("Проверьте установку и цифровую подпись Roblox Player.");
            return target.OpenApp();
        }
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);

    public static bool Focus(Process p){
        if(Orbit.Isolated)return false;
        var hwnd=p.MainWindowHandle;
        if(hwnd==IntPtr.Zero)return false;
        if(LoadMeter.IsIconic(hwnd))ShowWindowAsync(hwnd,9);
        return SetForegroundWindow(hwnd);
    }
}
