using System.Collections.Generic;
using System.Linq;

partial class Orbit {
    void GpoWatchTests(){
        var players=Enumerable.Range(1,5).Select(i=>new Profile{Key="slot"+i,Name="Sample_"+i}).ToList();
        var g=new GpoGroup();
        g.SetTarget(GpoTarget.FirstSea);
        const string leader="slot1",main="slot3";
        Check(!g.SetWatch(players,true,main)&&!g.Watching,"A watch belongs to an active GPO group only");
        for(int i=1;i<=5;i++)g.Add("slot"+i,i+"-101");
        Check(!g.SetWatch(players,true,leader)&&!g.SetWatch(players,true,"outside")&&g.SetWatch(players,true,main)&&
            g.Missing(players).Single().Key==main,"Only a selected follower can be the sole invitation target");
        Check(!g.NoteInvite(leader,main,"3-101")&&!g.Invited(main),"No invitation mark when the server is unknown");
        for(int i=1;i<=5;i++)g.MarkServer("slot"+i,i+"-101",leader);
        Check(!g.NoteInvite(leader,"slot2","2-101")&&!g.NoteInvite(leader,main,"3-102")&&
            g.NoteInvite(leader,main,"3-101")&&!g.NoteInvite(leader,main,"3-101")&&g.PartyCount==0,
            "The first invitation is separate from membership and requires the selected window binding");
        Check(g.MarkTeam(leader,"1-101",leader)&&g.Invited(main)&&!g.InTeam(main),
            "Marking the leader does not clear pending invites or confirm a recipient");
        g.SetWatch(players,false,null);
        g.SetWatch(players,true,main);
        Check(g.Invited(main)&&!g.InTeam(main)&&g.Missing(players).Count()==1&&WatchHint(players,g).Contains("Sample_3"),
            "Changing filters preserves outstanding invitations without inferring membership");
        Check(g.EndInvite(leader,main,"3-101")&&!g.EndInvite(leader,main,"3-101")&&g.NoteInvite(leader,main,"3-101"),
            "A confirmed decline allows a fresh manual invitation mark");
        g.MarkTeam(main,"3-101",leader);
        Check(!g.Invited(main)&&!g.Missing(players).Any()&&!g.NoteInvite(leader,main,"3-101"),
            "Confirmed membership leaves the queue in both manual and lobby flows");
        g.MarkTeam(main,"3-101",leader);
        Check(g.Missing(players).Single().Key==main&&!g.Invited(main),"Confirmed exit returns only the missing target");
        g.SetWatch(players,true,null);g.MarkTeam("slot2","2-101",leader);
        Check(g.Missing(players).Select(p=>p.Key).SequenceEqual(new[]{main,"slot4","slot5"}),
            "Watching everyone excludes the leader and existing members");
        g.NoteInvite(leader,main,"3-101");g.MarkServer(main,"3-101",leader);
        Check(!g.Invited(main)&&!g.NoteInvite(leader,main,"3-101"),"Server departure clears the invitation and blocks a new mark");
        Check(g.NoteInvite(leader,"slot4","4-101")&&g.MarkTeam(leader,"1-101",leader)&&
            !g.Invited("slot4")&&g.PartyCount==0,"Removing the leader clears party marks and pending invites");
        g.NoteInvite(leader,"slot4","4-101");
        g.Prune(new Dictionary<string,int>{{"1-101",1}},new Dictionary<string,string>{{"1-101",leader}},leader);
        Check(!g.Invited("slot4")&&!g.NoteInvite(leader,"slot4","4-101"),"A removed binding cannot inherit a pending invite");
        int generation=g.WatchGeneration;
        g.SetTarget(GpoTarget.TradeHub);
        Check(!g.Watching&&g.WatchGeneration!=generation&&!g.SetWatch(players,true,null),
            "A world change clears the watch and Trade Hub has no party actions");
        g.SetTarget(GpoTarget.SecondSea);g.SetWatch(players,true,main);g.Start();
        Check(!g.Watching&&g.WatchTarget==null&&!g.Missing(players).Any(),"A new group never inherits watch choices");
    }
}
