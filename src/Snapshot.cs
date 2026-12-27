using System;
using System.Collections.Generic;
using System.Linq;

partial class Orbit {
    // All keys include the process start time. UpdatePlayers publishes a new
    // dictionary on each pass and never edits a previously published sample.
    sealed class WindowHistory {
        Dictionary<string,int> previous=new Dictionary<string,int>();
        internal void Observe(bool reliable,Dictionary<string,int> current,Dictionary<string,string> labels,
                              Action<int,string> closed,Action<int> opened){
            if(!reliable)return;
            foreach(var pair in previous)if(!current.ContainsKey(pair.Key)){
                string owner;
                labels.TryGetValue(pair.Key,out owner);
                closed(pair.Value,owner);
            }
            foreach(var pair in current)if(!previous.ContainsKey(pair.Key))opened(pair.Value);
            foreach(var key in labels.Keys.Where(k=>!current.ContainsKey(k)).ToArray())labels.Remove(key);
            previous=current;
        }
    }
    readonly WindowHistory windowHistory=new WindowHistory();

    // Match the exact process captured by the card, including its creation
    // time. The user may click while Windows is replacing a Player window.
    static bool ConfirmProfileFocus(bool reliable,string expected,string linked,bool complete,string[] known,string[] fresh){
        return reliable&&complete&&expected!=null&&linked==expected&&ExactWindows(known,fresh)&&
            known.Contains(expected);
    }
}
