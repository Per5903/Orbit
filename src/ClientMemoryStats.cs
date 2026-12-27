using System;
using System.Collections.Generic;
using System.Diagnostics;

partial class Orbit {
    static void ClientMemoryTests(Action<bool,string> check){
        const long mib=1048576;
        var a=new ResourceRead.Bytes{Resident=7*mib+17,Private=2*mib+20,Commit=11*mib,KnownPrivate=true};
        var b=new ResourceRead.Bytes{Resident=3*mib+24,Private=mib+7,Commit=5*mib,KnownPrivate=true};
        var first=new ResourceRead.Snapshot{Complete=true};
        first.IncludeGame(42,123,true,a);
        first.IncludeGame(56,345,true,b);
        ResourceRead.Bytes value;
        check(first.TryGame("42-123",out value)&&value.KnownPrivate&&value.Private==a.Private&&
              value.Resident==a.Resident&&value.Commit==a.Commit&&first.TryGame("56-345",out value)&&
              value.Private==b.Private&&first.Game.Count==2&&first.Game.ReadCount==2&&
              first.Game.WS==10&&first.Game.Private==3&&first.Game.Commit==16,
              "Per-game bytes and aggregate MiB use the same samples");
        check(!first.TryGame("42",out value)&&!first.TryGame(null,out value)&&!first.TryGame("42-124",out value)&&
              !value.KnownPrivate&&value.Private==0&&value.Resident==0&&value.Commit==0,
              "Unknown and recycled identities yield no readings");
        var next=new ResourceRead.Snapshot{Complete=true};
        next.IncludeGame(42,124,true,b);
        next.IncludeGame(56,345,false,a);
        check(!next.TryGame("42-123",out value)&&!next.TryGame("56-345",out value)&&value.Resident==0&&
              next.TryGame("42-124",out value)&&value.Resident==b.Resident&&next.Game.ReadCount==1&&
              next.Game.Count==2&&!next.Game.Complete&&!next.Game.Private.HasValue&&!next.Game.WS.HasValue&&!next.Game.Commit.HasValue,
              "A skipped read never carries bytes forward and does not hide another client's reading");
        var legacy=new ResourceRead.Snapshot{Complete=true};
        legacy.IncludeGame(42,123,true,new ResourceRead.Bytes{Resident=4*mib,Commit=8*mib});
        legacy.IncludeGame(56,0,true,b);
        check(legacy.TryGame("42-123",out value)&&!value.KnownPrivate&&value.Commit==8*mib&&value.Resident==4*mib&&
              !legacy.TryGame("56-0",out value)&&legacy.Game.Complete&&!legacy.Game.Private.HasValue&&
              legacy.Game.WS==7&&legacy.Game.Commit==13,
              "Unknown private residency and missing identity preserve usable totals");
        // Exercise the real read path on this test executable only, without process enumeration.
        using(var self=Process.GetCurrentProcess()){
            var batch=new Players.Batch{Windows=new[]{self},WithoutWindow=new Process[0]};
            var snapshot=ResourceRead.Snapshot.Take(batch,new HashSet<int>(),new int[0],true,42,"test");
            string key=LoadMeter.Key(self);
            check(snapshot.TryGame(key,out value)&&value.Resident>0&&value.Commit>0&&
                  snapshot.Game.WS==value.Resident/mib&&snapshot.Game.Commit==value.Commit/mib&&
                  (value.KnownPrivate?value.Private<=value.Resident&&snapshot.Game.Private==value.Private/mib:!snapshot.Game.Private.HasValue),
                  "The Windows memory sample matches the process key and displayed totals");
            var dialog=ResourceRead.Snapshot.Take(batch,new HashSet<int>{self.Id},new int[0],true,43,"dialog");
            check(!dialog.TryGame(key,out value)&&dialog.Game.Count==0&&dialog.Dialog.Count==1&&dialog.Dialog.Complete,
                  "Dialogs do not publish per-game memory");
        }
    }
}
