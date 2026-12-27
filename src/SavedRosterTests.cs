using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

partial class Orbit {
    void SavedRosterTests(){
        var json=new JavaScriptSerializer();
        var db=json.Deserialize<Catalog>("{\"Profiles\":[],\"FiveKeys\":[]}");
        Check(db.SavedRosters.Count==0&&db.CopyProfiles().SavedRosters.Count==0,
            "An older catalog starts with an empty roster library and preserves the active selection");
        for(int i=1;i<=7;i++)db.Profiles.Add(new Profile{
            Key=i.ToString("x32"),Name="Fixture_"+i,Note="SyntheticNote",Group="SyntheticGroup"
        });
        db.FivePlace=Bee;
        var keys=db.Profiles.Take(6).Reverse().Select(p=>p.Key).ToList();
        var draft=new SavedRoster{Name="Вечерняя группа",Place=GpoPlace,Keys=keys.ToList()};
        int writes=0;
        string snapshot="";
        Action<Catalog> commit=next=>{snapshot=json.Serialize(next);writes++;};
        StoreRoster(db,null,draft,commit);
        var entry=db.SavedRosters.Single();
        draft.Keys.Clear();
        Check(entry.Keys.SequenceEqual(keys)&&db.FiveKeys.Count==0&&db.FivePlace==Bee&&writes==1,
            "Saving six ordered members detaches the draft without changing the current game or starting a selection");
        var fields=json.Deserialize<Dictionary<string,object>>(json.Serialize(entry));
        Check(fields.Count==3&&fields.ContainsKey("Name")&&fields.ContainsKey("Place")&&fields.ContainsKey("Keys")&&
            !json.Serialize(entry).Contains("Fixture_")&&!json.Serialize(entry).Contains("Synthetic"),
            "A saved roster contains only a name, numeric place and profile keys");
        var restored=json.Deserialize<Catalog>(snapshot);
        Check(restored.SavedRosters.Single().Keys.SequenceEqual(keys)&&restored.SavedRosters[0].Place==GpoPlace&&
            restored.SavedRosters[0].Name==entry.Name,"Roster metadata and leader order survive catalog serialization");
        var unsafeEntry=entry.Copy();unsafeEntry.Place="1818?privateServerLinkCode=example";
        restored.SavedRosters=new List<SavedRoster>{null,unsafeEntry,entry.Copy(),entry.Copy()};
        Check(restored.SavedRosters.Single().Name==entry.Name&&!json.Serialize(restored).Contains("privateServerLinkCode"),
            "Malformed saved fields or duplicate names are excluded when a catalog is read");
        var copy=db.CopyProfiles();
        copy.SavedRosters[0].Keys.Reverse();copy.SavedRosters[0].Name="Изменённая копия";
        Check(entry.Keys.SequenceEqual(keys)&&entry.Name=="Вечерняя группа",
            "Independent catalog transactions cannot mutate an existing roster or its key order");

        foreach(var invalid in new[]{new List<string>(),keys.Take(1).ToList(),keys.Concat(new[]{db.Profiles[6].Key}).ToList(),
            new List<string>{keys[0],keys[0]},new List<string>{keys[0],"@Fixture_1"},new List<string>{keys[0],Guid.Empty.ToString("N")}}){
            var change=new SavedRoster{Name="Проверка",Place=Bee,Keys=invalid};
            Check(FailsInput(()=>StoreRoster(db,null,change,commit)),"Malformed, repeated or out-of-range roster entries fail before writing");
        }
        foreach(string value in new[]{"","  ","ВЕЧЕРНЯЯ ГРУППА","Demo:placeholder","https://www.roblox.com/share?code=example&type=Server",
            "Пример\nвторая строка","privateServerLinkCode=demo",new string('a',32),new string('Я',49)}){
            var change=entry.Copy();change.Name=value;
            Check(FailsInput(()=>StoreRoster(db,null,change,commit)),"A duplicate, sensitive or malformed roster title cannot be persisted");
        }
        foreach(string value in new[]{"","0","https://www.roblox.com/games/1818/demo?privateServerLinkCode=example",
            "https://www.roblox.com/games/1818","1818?accessCode=example","1818#demo"}){
            var change=entry.Copy();change.Place=value;
            Check(FailsInput(()=>StoreRoster(db,entry,change,commit)),"Roster places accept only the canonical numeric ID");
        }
        Check(writes==1&&db.SavedRosters.Single()==entry,"Rejected edits do not write or replace live references");

        var duplicate=entry.Copy();duplicate.Name="Группа (копия)";duplicate.Keys=keys.Take(2).ToList();duplicate.Place=Bee;
        StoreRoster(db,null,duplicate,commit);
        var original=db.SavedRosters[1];
        var rename=original.Copy();rename.Name="Утро";
        StoreRoster(db,original,rename,commit);
        Check(db.SavedRosters.Count==2&&db.SavedRosters[0].Keys.SequenceEqual(keys)&&db.SavedRosters[1].Name=="Утро"&&
            db.SavedRosters[1].Keys.SequenceEqual(keys.Take(2))&&db.SavedRosters[1].Place==Bee,
            "A two-member duplicate can be renamed independently");
        Check(FailsInput(()=>StoreRoster(db,original,null,commit)),"Stale editor references cannot delete a replacement");

        var full=db.SavedRosters[0];
        string before=json.Serialize(db);
        Action<Catalog> fail=delegate{throw new IOException("Synthetic failure");};
        int failures=0;
        try{StoreRoster(db,full,null,fail);}catch(IOException){failures++;}
        try{StoreRoster(db,full,full.Copy(),fail);}catch(IOException){failures++;}
        try{ApplyRoster(db,full,fail);}catch(IOException){failures++;}
        Check(failures==3&&json.Serialize(db)==before&&db.SavedRosters[0]==full,
            "Write failures preserve the previous library and game selection");
        ApplyRoster(db,full,commit);
        Check(db.FivePlace==GpoPlace&&db.FiveKeys.SequenceEqual(keys)&&Roster(db).First().Key==keys[0]&&
            !Object.ReferenceEquals(db.FiveKeys,full.Keys),"Selecting a saved roster restores the exact order, leader and place");
        var first=db.Profiles.Single(p=>p.Key==keys[0]);
        db.Profiles.Remove(first);
        db.Profiles.Add(new Profile{Name=first.Name,Key=(99).ToString("x32")});
        int prior=writes;
        Check(RosterSlots(db,full.Keys).First()==null&&FailsInput(()=>ApplyRoster(db,full,commit))&&writes==prior,
            "A removed leader stays missing even when a new card uses the old name");
        var repaired=full.Copy();
        repaired.Keys[0]=db.Profiles.Last().Key;
        StoreRoster(db,full,repaired,commit);
        ApplyRoster(db,db.SavedRosters[0],commit);
        var active=db.FiveKeys.ToArray();
        StoreRoster(db,db.SavedRosters[0],null,commit);
        Check(db.SavedRosters.Single().Name=="Утро"&&active[0]==db.Profiles.Last().Key&&
            db.FiveKeys.SequenceEqual(active)&&db.Profiles.Count==7&&db.FivePlace==GpoPlace,
            "Explicit repairs work and deleting a template keeps the selected profiles and game");
    }
}
