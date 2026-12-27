using System;
using System.Collections.Generic;
using System.Linq;

partial class Orbit {
    void SnapshotTests(){
        var history=new WindowHistory();
        var full=Enumerable.Range(1,5).ToDictionary(i=>i+"-"+(100+i),i=>i);
        var names=full.ToDictionary(p=>p.Key,p=>"fixture"+p.Value);
        var added=new List<int>();
        var lost=new List<string>();
        Action<int,string> removed=(id,name)=>lost.Add(id+":"+name);
        history.Observe(true,full,names,removed,added.Add);
        Check(added.Count==5&&lost.Count==0,"First complete sample discovers five windows");
        added.Clear();
        var partial=new Dictionary<string,int>(full);
        partial.Remove("3-103");
        partial.Add("6-106",6);
        history.Observe(false,partial,names,removed,added.Add);
        history.Observe(false,new Dictionary<string,int>(),names,removed,added.Add);
        history.Observe(false,new Dictionary<string,int>{{"3",3}},names,removed,added.Add);
        Check(names.Count==5&&names["3-103"]=="fixture3"&&added.Count==0&&lost.Count==0,
            "Incomplete, missing and weak snapshots preserve labels without reporting transitions");
        history.Observe(true,full,names,removed,added.Add);
        Check(names.Count==5&&lost.Count==0&&added.Count==0,
            "Recovery of the same five clients does not report phantom closures or discoveries");
        history.Observe(false,partial,names,removed,added.Add);
        var replaced=new Dictionary<string,int>(full);
        replaced.Remove("3-103");replaced.Add("3-203",3);
        history.Observe(true,replaced,names,removed,added.Add);
        history.Observe(true,replaced,names,removed,added.Add);
        Check(lost.SequenceEqual(new[]{"3:fixture3"})&&added.SequenceEqual(new[]{3})&&
            names.Count==4&&!names.ContainsKey("3-103")&&!names.ContainsKey("3-203"),
            "A reused PID is a new process and never inherits an old label");
        history.Observe(false,new Dictionary<string,int>(),names,removed,added.Add);
        history.Observe(true,new Dictionary<string,int>(),names,removed,added.Add);
        Check(names.Count==0&&lost.Count==6&&added.Count==1,
            "A verified empty sample retires the five remaining windows exactly once");

        var known=full.Keys.ToArray();
        var fresh=known.Reverse().ToArray();
        Check(ConfirmProfileFocus(true,"3-103","3-103",true,known,fresh)&&
            !ConfirmProfileFocus(false,"3-103","3-103",true,known,fresh)&&
            !ConfirmProfileFocus(true,"3-103","3-103",false,known,fresh)&&
            !ConfirmProfileFocus(true,"3-103",null,true,known,fresh)&&
            !ConfirmProfileFocus(true,"3-103","3-203",true,known,fresh)&&
            !ConfirmProfileFocus(true,"3-103","3-103",true,known,replaced.Keys.ToArray()),
            "Profile focus requires a trusted sample, the exact card link and a complete new check");

        var gate=new LaunchBudget();
        const string reason="Ждём";
        gate.Track(0,512,512,99);
        gate.Track(2,8192,7168,86);
        Check(gate.WaitSummary(reason,2)==reason,"Two readings do not claim a three-sample peak");
        gate.Track(4,4096,6144,35);
        gate.Track(6,6144,2048,47);
        gate.Track(6.5,512,512,100);
        string before=gate.Hold(5,6.5),message=gate.WaitSummary(reason,6.5);
        Check(message.StartsWith(reason+"\n",StringComparison.Ordinal)&&message.Contains("86%")&&
            message.Contains(GB(4096))&&message.Contains(GB(2048))&&
            before!=""&&gate.Hold(5,6.5)==before,
            "Queue reports independent CPU peak, free RAM and commit minima from only the last three distinct samples");
        Check(gate.WaitSummary(reason,12)==reason&&gate.WaitSummary(reason,5)==reason,
            "Stale and out-of-order clock readings never show prior launch measurements");
        gate.Track(8,4096,2048,Double.NaN);
        Check(gate.WaitSummary(reason,8)==reason,"Invalid CPU does not appear in a wait message");
        gate.Track(10,4096,null,25);
        Check(gate.WaitSummary(reason,10)==reason&&gate.Hold(5,10)!="",
            "Missing commit measurements clear the summary and leave the launch gate closed");
    }
}
