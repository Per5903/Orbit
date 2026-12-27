using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;
sealed class Gpu3D : IDisposable {
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQuery(string source,UIntPtr data,out IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query,string path,UIntPtr data,out IntPtr result);
 [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter,uint flags,ref uint bytes,out uint count,IntPtr data);
 [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
 [StructLayout(LayoutKind.Sequential)] struct Entry{public IntPtr Name;public uint Status;public double Value;}
 IntPtr query,counter;
 public Gpu3D(){
  try{
   if(PdhOpenQuery(null,UIntPtr.Zero,out query)!=0)return;
   if(PdhAddEnglishCounter(query,@"\GPU Engine(*)\Utilization Percentage",UIntPtr.Zero,out counter)!=0)Dispose();
  }catch{Dispose();}
 }
 public sealed class Engines {
  public readonly Dictionary<int,double> Peak=new Dictionary<int,double>();
  readonly Dictionary<string,Dictionary<int,double>> busy=new Dictionary<string,Dictionary<int,double>>();
  public void Add(int pid,string adapterEngine,double value){
   if(pid<=0||String.IsNullOrEmpty(adapterEngine)||!(value>=0&&value<=100))return;
   double old;
   if(!Peak.TryGetValue(pid,out old)||value>old)Peak[pid]=value;
   Dictionary<int,double> engine;
   if(!busy.TryGetValue(adapterEngine,out engine))busy[adapterEngine]=engine=new Dictionary<int,double>();
   if(!engine.TryGetValue(pid,out old)||value>old)engine[pid]=value;
  }
  public double? Combined(HashSet<int> wanted){
   if(wanted==null||wanted.Count==0||!wanted.All(id=>Peak.ContainsKey(id)))return null;
   double max=0;
   foreach(var engine in busy.Values){
    double total=0;foreach(var point in engine)if(wanted.Contains(point.Key))total+=point.Value;
    max=Math.Max(max,total);
   }
   return Math.Min(100,max);
  }
 }
 public Dictionary<int,double> Snapshot(){return Measure(null).Peak;}
 public Engines Measure(HashSet<int> filter){
  var values=new Engines();
  if(query==IntPtr.Zero||counter==IntPtr.Zero)return values;
  IntPtr mem=IntPtr.Zero;
  try{
   if(PdhCollectQueryData(query)!=0)return values;
   uint bytes=0,count;
   uint rc=PdhGetFormattedCounterArray(counter,0x200,ref bytes,out count,IntPtr.Zero);
   if(rc!=0x800007d2||bytes==0||bytes>8*1024*1024)return values;
   mem=Marshal.AllocHGlobal((int)bytes);
   if(PdhGetFormattedCounterArray(counter,0x200,ref bytes,out count,mem)!=0)return values;
   int size=Marshal.SizeOf(typeof(Entry));
   if(count>bytes/size)return values;
   for(int i=0;i<count;i++){
    IntPtr pointer=IntPtr.Add(mem,size*i);
    if(Marshal.ReadInt32(pointer,8)<0||Marshal.ReadInt32(pointer,8)>1)continue;
    IntPtr source=Marshal.ReadIntPtr(pointer);
    if(source==IntPtr.Zero)continue;
    // The full PDH name contains the adapter LUID, physical device, engine number and type.
    string name=Marshal.PtrToStringUni(source);
    if(!name.StartsWith("pid_",StringComparison.OrdinalIgnoreCase)||!name.EndsWith("_engtype_3D",StringComparison.OrdinalIgnoreCase))continue;
    int pos=name.IndexOf('_',4),pid;
    if(pos<5||!int.TryParse(name.Substring(4,pos-4),out pid)||(filter!=null&&!filter.Contains(pid)))continue;
    values.Add(pid,name.Substring(pos),BitConverter.Int64BitsToDouble(Marshal.ReadInt64(pointer,16)));
   }
  }catch{values=new Engines();}
  finally{if(mem!=IntPtr.Zero)Marshal.FreeHGlobal(mem);}
  return values;
 }
 public void Dispose(){if(query!=IntPtr.Zero)try{PdhCloseQuery(query);}catch{}query=counter=IntPtr.Zero;}
}
