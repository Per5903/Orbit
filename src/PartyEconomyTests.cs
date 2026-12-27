using System;
using System.Collections.Generic;
using System.Linq;

partial class Orbit {
    // Entirely synthetic. The callback records rollback requests without touching Windows.
    static void PartyEconomyTests(Action<bool,string> check){
        const string leader="301-401",second="302-402",third="303-403",other="300-200";
        var rights=new ManagedPlayers(300);
        var state=new PartyEconomyState();
        var restored=new List<string>();
        check(!state.Add(rights,second,"two",false,false)&&
            state.Add(rights,leader,"one",true,false)&&!rights.CanChange(leader)&&!state.Active&&
            !state.Background(leader,null,null,false)&&!state.Pending.Any(),
            "The first step records a protected leader without granting control");
        var plan=new Dictionary<string,PlayPolicy.Decision>();
        plan[leader]=new PlayPolicy.Decision("test",false,true,true,2);
        state.Protect(plan,false);
        check(plan[leader].Protected&&!plan[leader].Economize&&!plan[leader].LowerMemory,
            "A waiting leader stays protected even with a separate background policy");
        check(!state.Add(rights,other,"older",false,false)&&!rights.CanChange(other)&&
            !state.Add(rights,leader,"again",false,false)&&!rights.CanChange(leader),
            "A prior session and the leader cannot become followers");
        check(state.Add(rights,second,"two",false,false)&&state.Active&&rights.CanChange(second)&&
            state.Pending.SetEquals(new[]{second})&&state.Background(second,null,null,false)&&
            !state.Background(second,second,null,false)&&!state.Background(second,null,second,false),
            "Only an eligible follower can be parked or have memory released");
        state.Clear(rights,restored.Add);
        state.Clear(rights,restored.Add);
        check(!rights.CanChange(second)&&!state.Active&&state.Leader==null&&state.Pending.Count==0&&
            state.Members.Count==0&&restored.SequenceEqual(new[]{second}),
            "Cancellation at two of five drops pending work and rolls back only the follower once");

        restored.Clear();
        rights.Set(second,true);
        bool formed=state.Add(rights,leader,"one",true,true);
        for(int i=2;i<=5;i++){
            string key=(300+i)+"-"+(400+i);
            formed&=state.Add(rights,key,"member"+i,false,true);
            plan[key]=new PlayPolicy.Decision("test",false,true,true);
        }
        plan[other]=new PlayPolicy.Decision("test",false,true,true);
        state.Protect(plan,true);
        check(formed&&state.Active&&state.Pending.Count==0&&!state.Background(second,null,null,true)&&
            plan[leader].Protected&&plan[other].Protected&&plan.Values.Count(d=>d.Economize)==4,
            "A five-member GPO menu has no deferred or automatic minimize and protects outsiders");
        state.Remove(rights,third,restored.Add);
        check(!rights.CanChange(third)&&state.Active&&restored.SequenceEqual(new[]{third}),
            "A changed connection revokes only its own temporary grant");
        state.Remove(rights,leader,restored.Add);
        check(!state.Active&&state.Members.Count==0&&state.Pending.Count==0&&rights.CanChange(second)&&
            !rights.CanChange("304-404")&&!rights.CanChange("305-405")&&
            restored.Distinct().Count()==4&&!restored.Contains(leader)&&!restored.Contains(other),
            "Loss of the leader revokes group rights while preserving an independent grant");

        var six=Enumerable.Range(1,6).Select(i=>(500+i)+"-"+(800+i)).ToArray();
        var prior=six.Take(5).ToArray();
        check(PartySession.Matches(true,0,5,Orbit.GroupLimit,prior,prior.Reverse().ToArray())&&
            !PartySession.Matches(true,0,6,Orbit.GroupLimit,six,six)&&
            !PartySession.Matches(true,0,6,7,six,six)&&!PartySession.Matches(true,0,0,7,new string[0],new string[0])&&
            !PartySession.Matches(true,1,5,Orbit.GroupLimit,prior,prior)&&
            !PartySession.Matches(false,0,5,Orbit.GroupLimit,prior,prior),
            "Only a complete matching snapshot can authorize the sixth step and never a seventh");
        var grants=new ManagedPlayers(300);
        restored.Clear();
        for(int i=0;i<six.Length;i++)check(state.Add(grants,six[i],"slot"+i,i==0,false),"Group enrollment "+(i+1));
        check(state.Members.Count==6&&state.Pending.SetEquals(six.Skip(1))&&!grants.CanChange(six[0])&&
            six.Skip(1).All(key=>grants.CanChange(key))&&!state.Add(grants,"507-807","slot6",false,false)&&
            !grants.CanChange("507-807")&&state.Members.Count==6,
            "One protected leader and five followers receive no seventh grant");
        state.Clear(grants,restored.Add);
        check(restored.Count==5&&new HashSet<string>(restored).SetEquals(six.Skip(1))&&
            !six.Any(key=>grants.CanChange(key))&&state.Pending.Count==0,
            "Ending a full group revokes and restores precisely five temporary grants");
    }
}
