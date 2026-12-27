using System;
using System.Runtime.InteropServices;
using System.Windows;

partial class Orbit {
    // Read only total physical memory. A temporary spike in use during setup
    // should not change the defaults saved in a new catalog.
    [StructLayout(LayoutKind.Sequential)]
    struct FirstRunMemory {
        internal uint Size,Load;
        internal ulong Total,Available,CommitLimit,CommitAvailable,Virtual,VirtualFree,Extended;
    }
    [DllImport("kernel32.dll",EntryPoint="GlobalMemoryStatusEx")]
    static extern bool ReadFirstRunMemory(ref FirstRunMemory memory);

    internal static Catalog FreshCatalog(){
        if(Isolated)return FreshCatalogFor(16*1024,8);
        var memory=new FirstRunMemory{Size=(uint)Marshal.SizeOf(typeof(FirstRunMemory))};
        long totalMiB=ReadFirstRunMemory(ref memory)?(long)(memory.Total/1048576UL):0;
        return FreshCatalogFor(totalMiB,Environment.ProcessorCount);
    }

    static Catalog FreshCatalogFor(long totalMiB,int logical){
        // Approx. one eighth of usable RAM, rounded to the nearest GiB. Keep
        // the launch check attainable on small machines and cap it on workstations.
        long bounded=Math.Max(0L,Math.Min(48L*1024,totalMiB));
        int reserve=Math.Max(1,(int)((bounded+4096)/8192));
        int cpu=logical<=2?80:logical<=4?82:logical<=8?85:logical<=12?87:88;
        bool small=totalMiB<12L*1024||logical<=4;
        return new Catalog{
            MaxPlayers=1,BenchCount=1,ReserveGB=reserve,CpuLimit=cpu,
            // MaxWeb limits new pages without closing an existing login page.
            MaxWeb=small?1:2,LowRam=false,SharedForNew=false,ShowSkins=false,ManageOwnLaunch=false,
            Eco=true,SharedCpu=0,PrioritizeGame=false,QuietBackgroundTimers=true,
            EfficientBackground=logical>=6&&logical<=64,HideDuringPlay=true,
            TrimAfterStart=false,RelieveMemory=false
        };
    }

    FrameworkElement HardwareSummary(){
        var memory=meter.TotalMB>0?GB(meter.TotalMB):"—";
        var cpu=Row(Icon("\uE9D9",15,Accent),T("Логических процессоров",13,Muted),T(Environment.ProcessorCount.ToString(),14,White,true));
        var ram=Row(T("ОЗУ",13,Muted),T(memory,14,White,true));
        var strip=Framed(Split(cpu,ram),"#151720",11,10);
        strip.ToolTip="Показаны число логических процессоров и общий объём физической памяти, доступный Windows.";
        return strip;
    }

    static void FreshCatalogTests(Action<bool,string> check){
        var ramGiB=new[]{4,8,16,32,64};
        var reserves=new[]{1,1,2,4,6};
        var logical=new[]{2,4,8,12,16};
        var limits=new[]{80,82,85,87,88};
        for(int i=0;i<ramGiB.Length;i++){
            bool valid=true;
            for(int j=0;j<logical.Length;j++){
                long total=ramGiB[i]*1024L;
                var c=FreshCatalogFor(total,logical[j]);
                valid&=c.ReserveGB==reserves[i]&&c.ReserveGB*1024L<total&&c.CpuLimit==limits[j]&&
                    c.MaxPlayers==1&&c.BenchCount==1&&c.WebSlots()==(i<2||j<2?1:2)&&!c.LowRam&&
                    c.Eco&&c.QuietBackgroundTimers&&c.EfficientBackground==(logical[j]>=6)&&
                    c.SharedCpu==0&&!c.PrioritizeGame&&!c.TrimAfterStart&&!c.RelieveMemory&&!c.ShowSkins&&!c.ManageOwnLaunch&&
                    c.Profiles.Count==0&&c.Games.Count==0&&c.Extras.Length==0;
                var reserved=FreshCatalogFor(total-512,logical[j]);
                valid&=reserved.ReserveGB==c.ReserveGB&&reserved.WebSlots()==c.WebSlots();
            }
            check(valid,"Single Player defaults for "+ramGiB[i]+" GiB across five processor counts");
        }
        var unknown=FreshCatalogFor(0,0);
        check(unknown.ReserveGB==1&&unknown.WebSlots()==1&&unknown.CpuLimit==80&&!unknown.EfficientBackground,
            "Unavailable hardware data uses conservative single-site defaults");
        var large=FreshCatalogFor(256L*1024,96);
        check(large.ReserveGB==6&&large.SharedCpu==0&&!large.EfficientBackground&&large.MaxPlayers==1,
            "Large systems keep scheduler control and a bounded launch reserve");
        var old=FreshCatalogFor(8*1024,4);
        old.ReserveGB=3;old.Eco=false;
        var fresh=FreshCatalogFor(8*1024,4);
        check(old.ReserveGB==3&&!old.Eco&&fresh.ReserveGB==1&&fresh.Eco&&!ReferenceEquals(old.Profiles,fresh.Profiles),
            "Computing initial limits never changes an existing catalog");
    }
}
