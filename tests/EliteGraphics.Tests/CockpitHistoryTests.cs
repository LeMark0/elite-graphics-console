using System.Text;
using System.Text.RegularExpressions;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Steps back and forward, and saved versions of every document.</summary>
static partial class CockpitTests
{
    static string Tell(IEnumerable<VersionInfo> all)=>string.Join(' ',all.Select(x=>$"{x.Number}{x.Origin}{(x.From==null?"":"<"+x.From)}{(x.Unproven?"?":"")}"));
    static string Tell(IReadOnlyList<ProfileVersion> all)=>Tell(all.Select(x=>x.Info));
    static string Tell(IReadOnlyList<HotasVersion> all)=>Tell(all.Select(x=>x.Info));
    static string Held(CockpitProfile x)=>string.Join(' ',x.Assignments.OrderBy(y=>y.Key,StringComparer.Ordinal).Select(y=>y.Key+"="+y.Value.Keys?.Key));
    /// <summary>Every file with its bytes, the lock left out.</summary>
    static string Whole(string root)=>string.Join('\n',Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(x=>Path.GetFileName(x)!=".lock").Order(StringComparer.Ordinal).Select(x=>Path.GetRelativePath(root,x).Replace('\\','/')+" "+FileSet.Hash(File.ReadAllBytes(x))));
    static string At(string root,params string[] parts)=>Path.Combine([root,"cockpit",..parts]);
    static MapDraft Moves(int token,string preset="Pilot")=>new(){Preset=preset,Changes=token==0?[]:[new(First(gear),new("{NoDevice}",null,"",[]),new(x56,null,"Joy_"+token,[]))]};
    static int Token(MapDraft x)=>x.Changes.Count==0?0:x.Changes[0].After.JoystickButton!.Value;

    static void History(Action<string,Action> test){Steps(test);PanelVersions(test);SetupVersions(test);Removals(test);GraphicsVersions(test);RandomHistory(test);}

    static void Steps(Action<string,Action> test)
    {
        test("History: one edit is one step, back and forward, and a new edit ends what was taken back",()=>
        {
            var steps=new EditHistory<string>();True(steps.Undo==null&&steps.Redo==null&&steps.StepBack("a")==null&&steps.StepForward("a")==null);
            steps.Did("one","a","b");steps.Did("nothing","b","b");steps.Did("two","b","c");Is(steps.Undo,new("two","b","c"));Is(steps.StepBack("c"),"b");Is(steps.Redo!.Title,"two");Is(steps.StepBack("b"),"a");True(steps.Undo==null&&steps.StepBack("a")==null);Is(steps.Redo!.Title,"one","reaching the end changes nothing");
            Is(steps.StepForward("a"),"b");Is(steps.StepForward("b"),"c");True(steps.StepForward("c")==null);Is(steps.StepBack("c"),"b");steps.Did("three","b","d");True(steps.Redo==null&&steps.StepForward("d")==null,"two is gone");Is(steps.StepBack("d"),"b");Is(steps.StepBack("b"),"a");
            steps.Clear();True(steps.Undo==null&&steps.Redo==null);
        });
        test("History: a state that changed behind the steps ends them, and nothing is replayed onto it",()=>
        {
            EditHistory<string> Made(){var steps=new EditHistory<string>();steps.Did("one","a","b");steps.Did("two","b","c");steps.StepBack("c");return steps;}
            var back=Made();True(back.StepBack("x")==null);True(back.Undo==null&&back.Redo==null&&back.StepBack("b")==null,"also when the old state returns");var forward=Made();True(forward.StepForward("x")==null&&forward.Redo==null&&forward.Undo==null);
            var on=Made();on.Did("three","x","y");Is(on.StepBack("y"),"x");True(on.Undo==null&&on.StepBack("x")==null,"nothing from before it is even offered");var all=Made();all.StepBack("b");all.Did("four","x","y");Is(all.Undo!.Title,"four");Is(all.StepBack("y"),"x");True(all.Undo==null);
        });
        test("History: the oldest steps go first, and states compare by what they hold",()=>
        {
            var steps=new EditHistory<string>(3);for(var i=0;i<10;i++)steps.Did("",""+i,""+(i+1));Is(steps.StepBack("10"),"9");Is(steps.StepBack("9"),"8");Is(steps.StepBack("8"),"7");True(steps.StepBack("7")==null);Is(steps.StepForward("7"),"8");
            static FileSet Set(string text){var all=new FileSet{["Settings.xml"]=Encoding.UTF8.GetBytes(text),["A.fxcfg"]=[1]};return all;}var same=FileSet.ByContent;
            True(same.Equals(Set("a"),Set("a"))&&same.GetHashCode(Set("a"))==same.GetHashCode(Set("a"))&&!same.Equals(Set("a"),Set("b"))&&!same.Equals(Set("a"),null));var fewer=Set("a");fewer.Remove("A.fxcfg");True(!same.Equals(Set("a"),fewer)&&!same.Equals(fewer,Set("a")));var other=new FileSet{["SETTINGS.XML"]=Encoding.UTF8.GetBytes("a"),["a.fxcfg"]=[1]};True(same.Equals(Set("a"),other)&&same.GetHashCode(Set("a"))==same.GetHashCode(other));
            // A file set changes in place, so the steps keep and give copies.
            var files=new EditHistory<FileSet>(same:same,copy:x=>x.Clone());var (before,after)=(Set("a"),Set("b"));files.Did("text",before,after);before["Settings.xml"]=[9];after["Settings.xml"][0]=9;var back=files.StepBack(Set("b"))!;True(same.Equals(back,Set("a")));back["Settings.xml"][0]=9;files.Redo!.After.Clear();True(same.Equals(files.StepForward(Set("a")),Set("b")));True(same.Equals(files.StepBack(Set("b")),Set("a")));
        });
        test("History: a move of many slots with its fix is one step",()=>
        {
            var map=Map([..new[]{gear,scoop,heat,vision}.Select(x=>Pair(x,On(pro,"Joy_7"))),Pair("UseBoostJuice",On(x56,"Joy_9"))]);var empty=new MapDraft{Preset="Pilot"};var moved=Done(MapEditor.Move(map,empty,In(pro,"Joy_7"),In(x56,"Joy_9")));
            var draft=Done(MapEditor.Clear(map,moved,[First("UseBoostJuice")]));var steps=new EditHistory<MapDraft>();steps.Did("move",empty,draft);Is(draft.Changes.Count,5);Is(steps.StepBack(draft),empty);Is(steps.StepForward(empty),draft);Is(steps.StepBack(draft with{Changes=[..draft.Changes.Reverse()]}),empty,"the order of making it does not matter");
        });
    }

    static void PanelVersions(Action<string,Action> test)
    {
        test("History: every save of a profile is a version, and nothing else is",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;Is(Tell(store.Versions(id)),"1Saved");
            store.Save(id,1,Change(("COWL",Key(scoop,"Key_1"))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2")),("GEAR",Key(gear,"Key_L"))));store.Save(id,3,Change(("GEAR",Key(gear,"Key_L"))));store.Rename(id,"B");store.Apply(id,3);store.ClearApplied("pz55");
            var all=new CockpitStore(root).Versions(id);Is(Tell(all),"3Saved 2Saved 1Saved");Is(string.Join('|',all.Select(x=>Held(x.Profile))),"COWL=Key_2 GEAR=Key_L|COWL=Key_1|");Is(string.Join(' ',all.Select(x=>x.Info.Name)),"A A A");Is(all[0].Info.At,all[1].Profile.Updated<=all[0].Profile.Updated?all[0].Info.At:default);
            Is(string.Join(' ',Directory.GetFiles(At(root,"history",id)).Select(x=>Path.GetFileName(x)).Order()),"1.json 2.json 3.json");Is(store.Versions("nope").Count,0);Is(store.Versions(Guid.Empty.ToString("N")).Count,0);Is(store.Unreadable.Count,0);
        });
        test("History: restoring makes a new version on top and keeps the later ones",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Joy(scoop))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));store.Apply(id,3);store.Confirm(new(scoop,"keys:Key_2","print"));store.Rename(id,"B");
            string Around()=>string.Join('\n',Whole(root).Split('\n').Where(x=>x.Contains("applied")||x.Contains("confirmed")||x.Contains("joystick")));var around=Around();
            var back=store.Restore(id,3,2);Is(back.Revision,4);Is(back.Name,"B");Is(back.Assignments["COWL"],Joy(scoop));Is(Tell(store.Versions(id)),"4Restored<2 3Saved 2Saved 1Saved");Is(Held(store.Versions(id)[1].Profile),"COWL=Key_2");Is(Around(),around,"what is in use stays");Is(store.Applied("pz55")!.Profile.Revision,3);
            var all=Whole(root);Is(store.Restore(id,4,4),back);Is(store.Restore(id,4,2),back,"the same content makes no version");Is(Whole(root),all);
            Throws<StaleProfileException>(()=>store.Restore(id,3,1));foreach(var number in new[]{0,-1,5,99})Throws<InvalidOperationException>(()=>store.Restore(id,4,number));Is(Whole(root),all);Is(store.Restore(id,4,1).Assignments.Count,0);
        });
        test("History: a fork is another profile with a history of its own",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_1"))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));var fork=store.Fork(id,2," Other ");
            True(fork.Id!=id);Is(fork.Revision,1);Is(fork.Name,"Other");Is(Held(fork),"COWL=Key_1");Is(Tell(store.Versions(fork.Id)),"1Forked<2");Is(store.Versions(fork.Id)[0].Info.FromName,"A");store.Save(fork.Id,1,Change(("BAT",Key(vision,"Key_N"))));Is(Tell(store.Versions(id)),"3Saved 2Saved 1Saved");Is(Held(store.Profiles("pz55").Single(x=>x.Id==id)),"COWL=Key_2");
            Is(Tell(store.Versions(store.Create("pz55","Copy",fork).Id)),"1Forked<1");Is(store.Fork(id,3,"Now").Assignments.Count,1);var all=Whole(root);Throws<ArgumentException>(()=>store.Fork(id,2," "));Throws<InvalidOperationException>(()=>store.Fork(id,9,"X"));Is(Whole(root),all);
        });
        test("History: a data folder of 1.9.5 stays byte for byte until the first save, and its present state becomes the first version",()=>
        {
            // Written by the 1.9.5 store itself on made-up input.
            const string id="3a1566c14fe04e87bd30fb1d1a3c2b66",value="""
                {"Id":"3a1566c14fe04e87bd30fb1d1a3c2b66","DeviceTypeId":"pz55","Name":"Synthetic","Revision":3,"Updated":"2027-01-01T16:59:17.693808+00:00","Assignments":{"COWL":{"ActionId":"ToggleCargoScoop","Mode":"WhenNeeded","Route":"Keyboard","Keys":{"Key":"Key_Home","Modifiers":["Key_LeftShift"]}},"GEAR":{"ActionId":"LandingGearToggle","Mode":"WhenNeeded","Route":"Keyboard","Keys":{"Key":"Key_L","Modifiers":["Key_LeftShift"]}}}}
                """;
            var root=Folder();void Old(string name,string text){var file=At(root,name.Split('/'));Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file,text);}
            Old("profiles/"+id+".json","{\"Schema\":1,\"Value\":"+value+"}");Old("applied/pz55.json","{\"Schema\":1,\"Value\":{\"Profile\":"+value+",\"At\":\"2027-01-01T16:59:17.694343+00:00\"}}");Old("confirmed.json","{\"Schema\":1,\"Value\":[{\"ActionId\":\"ToggleCargoScoop\",\"Route\":\"keys:Key_LeftShift+Key_Home\",\"BindingsFingerprint\":\"print\"}]}");var all=Whole(root);
            var store=new CockpitStore(root);Is(store.Unreadable.Count,0);var old=store.Profiles("pz55").Single();Is(Tell(store.Versions(id)),"3Earlier");Is(store.Versions(id)[0].Info.At,old.Updated);Is(store.Applied("pz55")!.Profile,old);Is(store.Hotas,new());Is(store.Removed("pz55").Count,0);Is(VersionDiff.Between(old,old).Count,0);True(store.IsConfirmed(new(scoop,"keys:Key_LeftShift+Key_Home","print")));
            Is(store.Save(id,3,Change(("GEAR",Key(gear,"Key_L","Key_LeftShift")))),old,"no change");Is(store.Restore(id,3,3),old);Throws<InvalidOperationException>(()=>store.Restore(id,3,2));Is(Whole(root),all);True(!Directory.Exists(At(root,"history"))&&!Directory.Exists(At(root,"removed")));
            store.Save(id,3,Change(("GEAR",null)));Is(Tell(store.Versions(id)),"4Saved 3Earlier");Is(store.Versions(id)[1].Profile,old);Is(Held(store.Restore(id,4,3)),"COWL=Key_Home GEAR=Key_L");
        });
        test("History: numbers an older app saved in between show as missing, and its last state is kept",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;var two=store.Save(id,1,Change(("COWL",Key(scoop,"Key_2"))));
            // 1.9.5 writes the profile alone.
            void Older(int revision,string key)=>JsonIO.Save(At(root,"profiles",id+".json"),new{Schema=1,Value=two with{Revision=revision,Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,key)}}});
            Older(4,"Key_4");Is(Tell(store.Versions(id)),"4Earlier 2Saved 1Saved");store.Save(id,4,Change(("COWL",Key(scoop,"Key_5"))));Is(Tell(store.Versions(id)),"5Saved 4Earlier 2Saved 1Saved");Is(Held(store.Versions(id)[1].Profile),"COWL=Key_4");
            // A crash left number 6, then the older app saved its own 6.
            File.Copy(At(root,"history",id,"5.json"),At(root,"history",id,"6.pending"));Rewrite(At(root,"history",id,"6.pending"),x=>x.Replace("\"Number\": 5","\"Number\": 6").Replace("\"Revision\": 5","\"Revision\": 6"));Is(Tell(store.Versions(id)),"5Saved 4Earlier 2Saved 1Saved 6Saved?","maybe never saved");Is(store.Unreadable.Count,0);
            Older(6,"Key_6");Is(Tell(store.Versions(id)),"6Earlier 6Saved? 5Saved 4Earlier 2Saved 1Saved");Is(Held(store.Versions(id)[0].Profile),"COWL=Key_6");store.Save(id,6,Change(("COWL",null)));Is(Held(store.Versions(id)[1].Profile),"COWL=Key_6","what was in the list, not what the crash left");
        });
        // The process ends when it comes to write this: neither that nor anything after it happens.
        static void Dies(CockpitStore store,string at){var dead=false;store.BeforeWrite=x=>{if(dead|=x.EndsWith(at))throw new IOException("the process is gone");};}
        static void Older(string root,CockpitProfile last,int saves)
        {
            // 1.9.5 writes the profile alone.
            for(var i=1;i<=saves;i++)JsonIO.Save(At(root,"profiles",last.Id+".json"),new{Schema=1,Value=last with{Revision=last.Revision+i,Updated=DateTimeOffset.UtcNow,Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,"Key_Old"+i)}}});
        }
        test("History: a save cut off on either side of the profile is shown as maybe never saved, however often an older app saves after it",()=>
        {
            foreach(var what in new[]{"save","restore"})foreach(var late in new[]{false,true})foreach(var saves in new[]{0,1,2,5})
            {
                var where=$"{what} {late} {saves}";var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_1"))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));
                Dies(store,late?"/4.json":"profiles/"+id+".json");void Act(){if(what=="save")store.Save(id,3,Change(("COWL",Key(scoop,"Key_F"))));else store.Restore(id,3,2);}if(late)Act();else Throws<IOException>(Act);
                store=new(root);var now=store.Profiles("pz55").Single();Is(now.Revision,late?4:3);Older(root,now,saves);store=new(root);var mine=what=="save"?"4Saved":"4Restored<2";var content=what=="save"?"COWL=Key_F":"COWL=Key_1";var proven=late&&saves==0;var doc=now.Revision+saves;
                Is(Tell(store.Versions(id)),string.Join(' ',new[]{saves>0?$"{doc}Earlier":"",proven?mine:"",!proven&&doc>=4?mine+"?":"","3Saved 2Saved 1Saved",!proven&&doc<4?mine+"?":""}.Where(x=>x.Length>0)),where);Is(store.Unreadable.Count,0);var bytes=proven?"":File.ReadAllText(At(root,"history",id,"4.pending"));
                // It can be copied and restored, its number is not given out again, and it stays what it is.
                Is(Held(store.Fork(id,4,"Copy",!proven)),content,where);var next=store.Save(id,doc,Change(("COWL",Key(scoop,"Key_9"))));True(next.Revision>Math.Max(4,doc));var all=store.Versions(id);Is(all.Count(x=>x.Info.Unproven),proven?0:1,where);Is(all.Count(x=>!x.Info.Unproven&&x.Info.Number==4),proven||late&&saves==0||!late&&saves==1?1:0,where);if(!proven)Is(File.ReadAllText(At(root,"history",id,"4.pending")),bytes);
                var back=store.Restore(id,next.Revision,4,!proven);Is(Held(back),content);Is(Tell(store.Versions(id)).Split(' ')[0],$"{next.Revision+1}Restored<4");if(saves>0)True(store.Versions(id).Any(x=>Held(x.Profile)=="COWL=Key_Old"+saves),"what the older app had is kept");
                // Without saying which, the proven one of two is meant.
                if(!late&&saves==1)Is(Held(store.Fork(id,4,"Other")),"COWL=Key_Old1");else if(!proven)Is(Held(store.Fork(id,4,"Other")),content);
            }
        });
        test("History: an origin is told only when this very save is proven, and not when an older app saved the same",()=>
        {
            foreach(var what in new[]{"save","restore"})foreach(var same in new[]{true,false})
            {
                var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_1"))));var three=store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));Dies(store,"profiles/"+id+".json");Throws<IOException>(()=>{if(what=="save")store.Save(id,3,Change(("COWL",Key(scoop,"Key_I"))));else store.Restore(id,3,2);});
                // 1.9.5 saves number 4 itself, with the same assignments or others.
                var mine=what=="save"?"Key_I":"Key_1";var old=three with{Revision=4,Updated=DateTimeOffset.UtcNow.AddSeconds(5),Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,same?mine:"Key_X")}};void Older(CockpitProfile x)=>JsonIO.Save(At(root,"profiles",id+".json"),new{Schema=1,Value=x});Older(old);store=new(root);
                var cut=what=="save"?" 4Saved?":" 4Restored<2?";Is(Tell(store.Versions(id)),"4Earlier"+(same?"":cut)+" 3Saved 2Saved 1Saved",what);Is(store.Versions(id)[0].Info.At,old.Updated);Is(store.Versions(id)[0].Info.From,null);
                // It stays so through a rename and the next save, and the file the crash left is not touched.
                var left=File.ReadAllText(At(root,"history",id,"4.pending"));store.Rename(id,"B");Is(Tell(store.Versions(id)).Split(' ')[0],"4Earlier");store.Save(id,4,Change(("COWL",Key(scoop,"Key_9"))));Is(Tell(store.Versions(id)),"5Saved 4Earlier"+(same?"":cut)+" 3Saved 2Saved 1Saved");Is(File.ReadAllText(At(root,"history",id,"4.pending")),left);
            }
            // The app's own save, cut off after the profile, keeps its origin. An older app that only gives another name takes the proof away, and nothing else.
            var folder=Folder();var mineToo=new CockpitStore(folder);var name=mineToo.Create("pz55","A").Id;mineToo.Save(name,1,Change(("COWL",Key(scoop,"Key_1"))));mineToo.BeforeWrite=x=>{if(x.EndsWith("/3.json"))throw new IOException("held");};var now=mineToo.Restore(name,2,1);Is(Tell(mineToo.Versions(name)),"3Restored<1 2Saved 1Saved");var renamed=mineToo.Rename(name,"B");Is(renamed.Updated,now.Updated,"the time is the proof");Is(Tell(new CockpitStore(folder).Versions(name)),"3Restored<1 2Saved 1Saved");
            JsonIO.Save(At(folder,"profiles",name+".json"),new{Schema=1,Value=renamed with{Name="C",Updated=renamed.Updated.AddSeconds(1)}});Is(Tell(new CockpitStore(folder).Versions(name)),"3Earlier 2Saved 1Saved");
            // The time alone is no proof either: a file with other assignments is another save.
            JsonIO.Save(At(folder,"profiles",name+".json"),new{Schema=1,Value=renamed with{Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,"Key_X")}}});Is(Tell(new CockpitStore(folder).Versions(name)),"3Earlier 3Restored<1? 2Saved 1Saved");
        });
        test("History: a save that fails while the app goes on leaves nothing behind",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.BeforeWrite=x=>{if(x.StartsWith("profiles/"))throw new IOException("full");};var all=Whole(root);Throws<IOException>(()=>store.Save(id,1,Change(("COWL",Key(scoop,"Key_1")))));Is(Whole(root),all);
            store.BeforeWrite=null;var now=store.SaveHotas(store.Hotas.With(Moves(1)));var setup=now.Setup("Pilot").Id;now=store.KeepVersion(now,setup,"",VersionOrigin.Saved);now=store.SaveHotas(now.With(Moves(2)));all=Whole(root);store.BeforeWrite=x=>{if(x=="hotas.json")throw new IOException("full");};Throws<IOException>(()=>store.RestoreVersion(now,setup,1));Is(Whole(root),all,"two versions were on their way");
        });
        test("History: a version whose own name could not be given keeps its place and origin through everything but a crash",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;void Cut(params string[] numbers)=>store.BeforeWrite=x=>{if(numbers.Any(y=>x.EndsWith($"/{y}.json")))throw new IOException("held");};string Said()=>Tell(new CockpitStore(root).Versions(id));
            Cut("2","3","4");var two=store.Save(id,1,Change(("COWL",Key(scoop,"Key_2"))));Is(two.Revision,2);Is(Said(),"2Saved 1Saved");
            // No proof, no new save: the version before it would turn into one that was maybe never saved.
            var all=Whole(root);Throws<IOException>(()=>store.Save(id,2,Change(("COWL",Key(scoop,"Key_3")))));Throws<IOException>(()=>store.Restore(id,2,1));Is(Whole(root),all);
            store.Rename(id,"B");store.Rename(id,"C");store.Apply(id,2);store.Delete(id);Is(Said(),"2Saved 1Saved");store.BringBack(id);store.ClearApplied("pz55");Is(Said(),"2Saved 1Saved","none of these is a new version");Is(store.Versions(id)[0].Info.Name,"A");Is(store.Profiles("pz55").Single().Name,"C");
            Cut("3","4");store.Restore(id,2,1);Is(Said(),"3Restored<1 2Saved 1Saved");store.Rename(id,"D");Is(Said(),"3Restored<1 2Saved 1Saved");
            // The file itself is held, so it cannot be renamed. A second one with the same says the same.
            var held=At(root,"history",id,"3.pending");var refusals=0;store.BeforeWrite=x=>{if(x.EndsWith("/3.json")&&refusals++==0||x.EndsWith("3.pending"))throw new IOException("held");};store.Save(id,3,Change(("COWL",Key(scoop,"Key_4"))));True(File.Exists(held)&&File.Exists(At(root,"history",id,"3.json")));Is(Said(),"4Saved 3Restored<1 2Saved 1Saved","one, and not two");store.BeforeWrite=null;
            store.Save(id,4,Change(("COWL",null)));Is(Said(),"5Saved 4Saved 3Restored<1 2Saved 1Saved");Is(store.Unreadable.Count,0);
        });
        test("History: a setup's versions are proven by the memory that was saved with them, and by nothing else",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var now=store.SaveHotas(store.Hotas.With(Moves(1)));var id=now.Setup("Pilot").Id;string Said()=>Tell(new CockpitStore(root).HotasVersions(id));void Cut()=>store.BeforeWrite=x=>{if(x.StartsWith("history/")&&x.EndsWith(".json"))throw new IOException("held");};
            now=store.KeepVersion(now,id,"",VersionOrigin.Saved);now=store.SaveHotas(now.With(Moves(7)));
            // A restore writes two versions. Neither could get its name, and both were saved.
            Cut();now=store.RestoreVersion(now,id,1);Is(Said(),"3Restored<1 2SetAside 1Saved");now=store.SaveHotas(now.With(Moves(8)));now=store.KeepVersion(now,id,"x",VersionOrigin.Saved);Is(Said(),"4Saved 3Restored<1 2SetAside 1Saved");Is(Directory.GetFiles(At(root,"history",id),"*.pending").Length,3);
            // A crash before the memory: two that nothing proves. They keep their numbers below later ones.
            store.BeforeWrite=null;now=store.SaveHotas(now.With(Moves(9)));Is(Directory.GetFiles(At(root,"history",id),"*.pending").Length,0,"named with the next save");Dies(store,"hotas.json");Throws<IOException>(()=>store.RestoreVersion(now,id,2));store=new(root);Is(Said(),"4Saved 3Restored<1 2SetAside 1Saved 6Restored<2? 5SetAside?");now=store.Hotas;
            Cut();now=store.KeepVersion(now,id,"",VersionOrigin.Saved);Is(Said(),"7Saved 6Restored<2? 5SetAside? 4Saved 3Restored<1 2SetAside 1Saved","proven and unproven side by side, all with the first name");Is(store.Unreadable.Count,0);Is(now.Setup("Pilot").Versions,7);
            // An unproven one does not count as kept, and can be used.
            store.BeforeWrite=null;Is(Token(store.ForkVersion(now,id,6,"F").Setup("Pilot").Draft),7);now=store.Hotas;now=store.SaveHotas(now.Use(id));now=store.RestoreVersion(now,id,6,true);Is(Token(now.Draft("Pilot")),7);Is(Said().Split(' ')[0],"8Restored<6");
            // The present draft stands only in an unproven one, so a restore still sets it aside.
            now=store.SaveHotas(now.With(Moves(4)));Dies(store,"hotas.json");Throws<IOException>(()=>store.KeepVersion(now,id,"",VersionOrigin.Saved));store=new(root);now=store.RestoreVersion(store.Hotas,id,1);Is(Said(),"11Restored<1 10SetAside 9Saved? 8Restored<6 7Saved 6Restored<2? 5SetAside? 4Saved 3Restored<1 2SetAside 1Saved");
            // What a caller says about it does not count.
            var claimed=store.SaveHotas(now.With(now.Setup("Pilot") with{Unpublished=[5,6],Draft=Moves(3)}));Is(Said().Count(x=>x=='?'),3);True(claimed.Setup("Pilot").Unpublished.All(x=>x>9));
        });
        test("History: an unfinished version that is damaged or of a newer app is passed over, named and left alone, for profiles and setups",()=>
        {
            foreach(var text in new[]{"","{","{\"Schema\":100,\"Value\":{}}"})foreach(var number in new[]{2,3})
            {
                var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;if(number==3)store.Save(id,1,Change(("COWL",Key(scoop,"Key_0"))));var file=At(root,"history",id,number+".pending");File.WriteAllText(file,text);string[] Bad()=>[..new CockpitStore(root).Unreadable];
                Is(string.Join(' ',Bad()),$"history/{id}/{number}.pending");store.Rename(id,"B");var made=store.Save(id,number-1,Change(("COWL",Key(scoop,"Key_1"))));Is(made.Revision,number+1);made=store.Restore(id,made.Revision,1);Is(made.Revision,number+2);store.Rename(id,"C");Is(File.ReadAllText(file),text);Is(string.Join(' ',Bad()),$"history/{id}/{number}.pending");Throws<InvalidDataException>(()=>store.Restore(id,made.Revision,number));True(store.Versions(id).All(x=>x.Info.Number!=number));
                // It may even be the present one of a newer app. Then the profile is kept under a number of its own, and the file stays.
                File.WriteAllText(At(root,"history",id,made.Revision+".pending"),text);File.Delete(At(root,"history",id,made.Revision+".json"));Is(Tell(store.Versions(id)).Split(' ')[0],made.Revision+"Earlier");store.Save(id,made.Revision,Change(("COWL",Key(scoop,"Key_7"))));Is(Bad().Length,2);
                var now=store.SaveHotas(store.Hotas.With(Moves(1)));var setup=now.Setup("Pilot").Id;now=store.KeepVersion(now,setup,"",VersionOrigin.Saved);file=At(root,"history",setup,number+".pending");File.WriteAllText(file,text);for(var i=2;i<5;i++)now=store.KeepVersion(now.With(Moves(i)),setup,"",VersionOrigin.Saved);now=store.RestoreVersion(now,setup,1);
                Is(string.Join(' ',store.HotasVersions(setup).Select(x=>x.Info.Number)),number==2?"6 5 4 3 1":"6 5 4 2 1");Is(File.ReadAllText(file),text);True(Bad().Contains($"history/{setup}/{number}.pending"));Throws<InvalidDataException>(()=>store.ForkVersion(now,setup,number,"X"));
            }
        });
        test("History: while a store is held it reads and nobody saves",()=>
        {
            var root=Folder();var (here,there)=(new CockpitStore(root),new CockpitStore(root));var id=here.Create("pz55","A").Id;
            using(here.Hold())
            {
                Is(here.Profiles("pz55").Single().Id,id);Is(here.Hotas,new());here.ReloadButtons();Is(here.Versions(id).Count,1);Throws<InvalidOperationException>(()=>here.Rename(id,"X"));Throws<InvalidOperationException>(()=>here.Hold());
                foreach(var store in new[]{here,there}){var watch=System.Diagnostics.Stopwatch.StartNew();Task.Run(()=>Throws<IOException>(()=>store.Rename(id,"X"))).Wait(8000);True(watch.ElapsedMilliseconds is >1000 and <7000,"waits a little");}
                // A writer of the same store waits for the file, and reading does not wait for it.
                var writer=Task.Run(()=>{try{here.Rename(id,"Y");}catch(IOException){}});Thread.Sleep(50);var read=System.Diagnostics.Stopwatch.StartNew();Is(here.Profiles("pz55").Single().Name,"A");True(read.ElapsedMilliseconds<500);writer.Wait(5000);
            }
            there.Rename(id,"B");here.Rename(id,"C");var twice=here.Hold();twice.Dispose();twice.Dispose();Is(there.Rename(id,"D").Name,"D");
            // Released in time, the waiting save goes through.
            var hold=here.Hold();var late=Task.Run(()=>there.Rename(id,"E"));Thread.Sleep(100);hold.Dispose();True(late.Wait(5000));Is(here.Profiles("pz55").Single().Name,"E");
        });
        test("History: a number that another history holds is not taken over, and nothing of either is lost",()=>
        {
            // The pilot put back an older copy of the profile, and the version files went on without it.
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;var two=store.Save(id,1,Change(("COWL",Key(scoop,"Key_2"))));var old=File.ReadAllText(At(root,"profiles",id+".json"));store.Save(id,2,Change(("COWL",Key(scoop,"Key_3"))));store.Save(id,3,Change(("COWL",Key(scoop,"Key_4"))));
            File.WriteAllText(At(root,"profiles",id+".json"),old.Replace("Key_2","Key_Other"));Is(Tell(store.Versions(id)),"2Earlier 1Saved 4Saved 3Saved","what stands above it comes last");store.Save(id,2,Change(("COWL",Key(scoop,"Key_9"))));Is(string.Join(' ',store.Versions(id).Select(x=>x.Info.Number+Held(x.Profile).Replace("COWL=",""))),"6Key_9 5Key_Other 4Key_4 3Key_3 2Key_2 1");
        });
        test("History: damaged and newer versions are named and left alone, and the others stay usable",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;for(var i=1;i<5;i++)store.Save(id,i,Change(("COWL",Key(scoop,"Key_"+i))));var file=At(root,"history",id,"3.json");var whole=File.ReadAllText(file);
            foreach(var text in new[]{"","{","null",whole.Replace("\"Schema\": 1","\"Schema\": 2"),whole.Replace("\"Number\": 3","\"Number\": 2"),whole.Replace("\"Revision\": 3","\"Revision\": 2"),whole.Replace(id,Guid.NewGuid().ToString("N")),whole.Replace("\"Saved\"","\"Later\""),whole.Replace("\"Saved\"","99"),whole.Replace("\"FromName\"","\"Future\": 1, \"FromName\""),whole.Replace("\"COWL\"","\"NOPE\""),whole.Replace("\"Info\": {","\"Info\": null, \"Gone\": {")})
            {
                True(text!=whole);File.WriteAllText(file,text);Is(string.Join(' ',store.Unreadable),$"history/{id}/3.json",text);Is(Tell(store.Versions(id)),"5Saved 4Saved 2Saved 1Saved");Throws<InvalidDataException>(()=>store.Restore(id,5,3));Is(Held(store.Fork(id,2,"Other")),"COWL=Key_1");Is(File.ReadAllText(file),text);
            }
            // The next number is taken by a file nobody can read: it is passed over.
            File.WriteAllText(file,whole);File.WriteAllText(At(root,"history",id,"6.json"),"{\"Schema\":2}");Is(string.Join(' ',store.Unreadable),$"history/{id}/6.json");var next=store.Restore(id,5,2);Is(next.Revision,7);Is(File.ReadAllText(At(root,"history",id,"6.json")),"{\"Schema\":2}");Is(Tell(store.Versions(id)),"7Restored<2 5Saved 4Saved 3Saved 2Saved 1Saved");Is(string.Join(' ',store.Unreadable),$"history/{id}/6.json");
            File.WriteAllText(At(root,"history",id,"7.json"),"{");Is(Tell(store.Versions(id)),"7Earlier 5Saved 4Saved 3Saved 2Saved 1Saved");store.Save(id,7,Change(("COWL",null)));Is(File.ReadAllText(At(root,"history",id,"7.json")),"{");Is(Tell(store.Versions(id)),"9Saved 8Earlier 5Saved 4Saved 3Saved 2Saved 1Saved","its own number is taken, so the state that had no record gets the next one");
        });
        test("History: a write that fails at any step leaves the profile and its versions as they were",()=>
        {
            foreach(var what in new[]{"save","restore","fork","create"})for(var step=1;step<9;step++)
            {
                var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_1"))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));Directory.Delete(At(root,"history",id),true);
                store.Save(id,3,Change(("COWL",Key(scoop,"Key_3"))));File.Delete(At(root,"history",id,"4.json"));var told=Tell(store.Versions(id));var live=Whole(root).Split('\n').Where(x=>x.Contains("profiles")).ToArray();var left=step;store.BeforeWrite=_=>{if(--left==0)throw new IOException("full");};
                void Act(){if(what=="save")store.Save(id,4,Change(("COWL",Key(scoop,"Key_9"))));else if(what=="restore")store.Restore(id,4,3);else if(what=="fork")store.Fork(id,3,"B");else store.Create("pz55","B");}
                var failed=false;try{Act();}catch(IOException){failed=true;}if(!failed){True(step>1);break;}True(step<8,"never gets through");
                Is(string.Join('|',Whole(root).Split('\n').Where(x=>x.Contains("profiles"))),string.Join('|',live),what+step);Is(Tell(store.Versions(id)),told,what+step);Is(store.Profiles("pz55").Count,1);Is(store.Unreadable.Count,0);store.BeforeWrite=null;Act();Is(new CockpitStore(root).Profiles("pz55").Count,what is "fork" or "create"?2:1);if(what is "save" or "restore")Is(Tell(store.Versions(id)),(what=="save"?"5Saved":"5Restored<3")+" 4Earlier 3Earlier");
            }
        });
        test("History: what changed between two versions, control by control and slot by slot",()=>
        {
            CockpitProfile With(params (string,Assignment)[] all)=>new(){DeviceTypeId="pz55",Assignments=all.ToDictionary(x=>x.Item1,x=>x.Item2)};var (a,b)=(With(("GEAR",Key(gear,"Key_L")),("COWL",Key(scoop,"Key_1")),("BAT",Key(heat,"Key_H"))),With(("BAT",Key(heat,"Key_H")),("COWL",Key(scoop,"Key_2")),("NAV",Key(vision,"Key_N"))));
            static string Show(IEnumerable<ControlChange> all)=>string.Join(' ',all.Select(x=>$"{x.ControlId}:{x.Before?.Keys!.Key}>{x.After?.Keys!.Key}"));Is(Show(VersionDiff.Between(a,b)),"COWL:Key_1>Key_2 NAV:>Key_N GEAR:Key_L>","in the order of the panel");Is(Show(VersionDiff.Between(b,a)),"COWL:Key_2>Key_1 NAV:Key_N> GEAR:>Key_L");Is(VersionDiff.Between(a,a).Count,0);
            var map=Map(Pair(gear,On(pro,"Joy_7")),Pair(scoop),Pair(heat));MapDraft Draft(params (string Action,int Token)[] all)=>all.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(map,x,In(x56,"Joy_"+y.Token),y.Action,SlotKind.Primary)));static string Tells(IEnumerable<SlotChange> all)=>string.Join(' ',all.Select(x=>$"{x.Id.ActionId}:{x.Before.Key}>{x.After.Key}"));
            var (one,two)=(Draft((gear,1),(scoop,2)),Draft((scoop,3),(heat,4)));Is(Tells(VersionDiff.Between(one,two)),$"{heat}:>Joy_4 {gear}:Joy_1>Joy_7 {scoop}:Joy_2>Joy_3","back to what the preset has");Is(Tells(VersionDiff.Between(two,one)),$"{heat}:Joy_4> {gear}:Joy_7>Joy_1 {scoop}:Joy_3>Joy_2");Is(VersionDiff.Between(one,one).Count,0);Is(Tells(VersionDiff.Between(new MapDraft(),one)),$"{gear}:Joy_7>Joy_1 {scoop}:>Joy_2");
        });
    }
    /// <summary>A present draft that is not kept as a version, saved around a store that cannot write its memory.</summary>
    static HotasMemory SaveHotasOr(this CockpitStore store,HotasMemory now,MapDraft draft){var hook=store.BeforeWrite;store.BeforeWrite=null;now=store.SaveHotas(now.With(draft));store.BeforeWrite=hook;return now;}
    static void Rewrite(string file,Func<string,string> change){var text=File.ReadAllText(file);True(change(text)!=text,"fixture changed nothing");File.WriteAllText(file,change(text));}

    static void SetupVersions(Action<string,Action> test)
    {
        // A store with one setup and versions of Joy_1 and Joy_2. The present draft is Joy_3 and not kept.
        static (string Root,CockpitStore Store,string Id) Flown()
        {
            var root=Folder();var store=new CockpitStore(root);var now=store.SaveHotas(store.Hotas.With(Moves(1)));var id=now.Setup("Pilot").Id;now=store.KeepVersion(now,id," First ",VersionOrigin.Saved);now=store.KeepVersion(now.With(Moves(2)),id,"",VersionOrigin.Written);store.SaveHotas(now.With(Moves(3)));return (root,store,id);
        }
        test("History: a setup's draft is saved without a version, and a version is made on purpose and never twice in a row",()=>
        {
            var (root,store,id)=Flown();Is(Tell(store.HotasVersions(id)),"2Written 1Saved");Is(store.HotasVersions(id)[1].Info.Name,"First");Is(string.Join(' ',store.HotasVersions(id).Select(x=>Token(x.Draft))),"2 1");Is(Token(store.Hotas.Draft("pilot")),3);
            var now=store.KeepVersion(store.Hotas,id,"",VersionOrigin.Saved);Is(now.Revision,5);var all=Whole(root);Is(store.KeepVersion(now,id,"again",VersionOrigin.Saved),now);Is(Whole(root),all);
            now=store.KeepVersion(now.With(Moves(0)),id,"as the preset is",VersionOrigin.Saved);Is(Tell(store.HotasVersions(id)),"4Saved 3Saved 2Written 1Saved");Is(store.HotasVersions(id)[0].Draft,Moves(0));
            // What the caller claims about counts and removals does not count.
            var claimed=store.SaveHotas(now.With(now.Setup("Pilot") with{Versions=1,RemovedAt=DateTimeOffset.UtcNow,Draft=Moves(5)}) );Is(claimed.Setup("Pilot") with{Draft=Moves(0)},now.Setup("Pilot"));Throws<ArgumentException>(()=>store.SaveHotas(claimed with{Setups=[]}));
            Throws<ArgumentException>(()=>store.KeepVersion(claimed,id,new string('x',101),VersionOrigin.Saved));Throws<InvalidOperationException>(()=>store.KeepVersion(claimed,"nope","",VersionOrigin.Saved));Is(store.Hotas,claimed);
            // A new preset's first setup can be kept in the same call.
            var fresh=claimed.With(Moves(8,"Other"));fresh=store.KeepVersion(fresh,fresh.Setup("Other").Id,"",VersionOrigin.Saved);Is(Tell(store.HotasVersions(fresh.Setup("other").Id)),"1Saved");
        });
        test("History: restoring sets an unkept draft aside first, and keeps every later version",()=>
        {
            var (root,store,id)=Flown();var now=store.RestoreVersion(store.Hotas,id,1);Is(Tell(store.HotasVersions(id)),"4Restored<1 3SetAside 2Written 1Saved");Is(string.Join(' ',store.HotasVersions(id).Select(x=>Token(x.Draft))),"1 3 2 1");Is(Token(now.Draft("Pilot")),1);Is(new CockpitStore(root).Hotas,now);
            now=store.RestoreVersion(now,id,2);Is(Tell(store.HotasVersions(id)).Split(' ')[0],"5Restored<2","a kept draft needs no second keeping");var all=Whole(root);Is(store.RestoreVersion(now,id,5),now);Is(store.RestoreVersion(now,id,2),now);Is(Whole(root),all);
            // The draft went back to what version 1 holds, by hand. Nothing is lost, and the latest version comes back without a copy of itself.
            now=store.RestoreVersion(store.SaveHotas(now.With(Moves(1))),id,2);Is(Token(now.Draft("Pilot")),2);Is(store.HotasVersions(id).Count,5);
            now=store.RestoreVersion(store.SaveHotas(now.With(Moves(0))),id,2);Is(Tell(store.HotasVersions(id)).Split(' ')[1],"6SetAside","also when every change was taken out");Is(Token(now.Draft("Pilot")),2);
            foreach(var number in new[]{0,8,99})Throws<InvalidOperationException>(()=>store.RestoreVersion(now,id,number));
        });
        test("History: a fork of a setup is another one, active, with its own versions",()=>
        {
            var (_,store,id)=Flown();var now=store.ForkVersion(store.Hotas,id,1," Mining ");var made=now.Setup("Pilot");True(made.Id!=id);Is(made.Name,"Mining");Is(Token(made.Draft),1);Is(Tell(store.HotasVersions(made.Id)),"1Forked<1");Is(Tell(store.HotasVersions(id)),"2Written 1Saved");Is(Token(now.Setups.Single(x=>x.Id==id).Draft),3,"the other one keeps its draft");
            now=store.SaveHotas(now.With(Moves(7)));Is(Token(now.Setups.Single(x=>x.Id==id).Draft),3);now=store.SaveHotas(now.Use(id));Is(Token(now.Draft("Pilot")),3);Is(now.Of("PILOT").Count,2);Throws<ArgumentException>(()=>store.ForkVersion(now,id,1," "));Throws<InvalidOperationException>(()=>store.ForkVersion(now,id,9,"X"));Is(store.Hotas,now);
        });
        test("History: a second window cannot keep, restore, fork or remove on old ground",()=>
        {
            var (root,store,id)=Flown();var old=store.Hotas;var other=new CockpitStore(root);other.SaveHotas(other.Hotas.With(Moves(6)));var all=Whole(root);
            foreach(var act in new Action[]{()=>store.KeepVersion(old,id,"",VersionOrigin.Saved),()=>store.RestoreVersion(old,id,1),()=>store.ForkVersion(old,id,1,"X"),()=>store.RemoveSetup(old,id),()=>store.BringBackSetup(old,id)})Throws<StaleProfileException>(act);Is(Whole(root),all);
        });
        test("History: a failed write leaves a setup and its versions as they were",()=>
        {
            foreach(var what in new[]{"keep","restore","fork","remove","return"})for(var step=1;step<9;step++)
            {
                var (root,store,id)=Flown();var second=store.ForkVersion(store.Hotas,id,1,"B").Setup("Pilot").Id;if(what=="return")store.RemoveSetup(store.Hotas,second);var now=store.Hotas;var told=Tell(store.HotasVersions(id));var left=step;store.BeforeWrite=_=>{if(--left==0)throw new IOException("full");};
                HotasMemory Act()=>what switch{"keep"=>store.KeepVersion(now,id,"",VersionOrigin.Saved),"restore"=>store.RestoreVersion(now,id,1),"fork"=>store.ForkVersion(now,id,1,"C"),"remove"=>store.RemoveSetup(now,second),_=>store.BringBackSetup(now,second)};
                var failed=false;try{Act();}catch(IOException){failed=true;}if(!failed){True(step>1);break;}True(step<8);Is(store.Hotas,now,what+step);Is(Tell(store.HotasVersions(id)),told,what+step);Is(store.Unreadable.Count,0);
                store.BeforeWrite=null;Act();if(what=="restore")Is(Tell(store.HotasVersions(id)),"4Restored<1 3SetAside 2Written 1Saved");if(what=="keep")Is(store.HotasVersions(id)[0].Info.Number,3);
            }
        });
        test("History: a damaged version of a setup is named, and the others stay usable",()=>
        {
            var (root,store,id)=Flown();store.KeepVersion(store.Hotas,id,"",VersionOrigin.Saved);var file=At(root,"history",id,"2.json");var whole=File.ReadAllText(file);
            foreach(var text in new[]{"","{",whole.Replace("\"Schema\": 1","\"Schema\": 2"),whole.Replace("\"Number\": 2","\"Number\": 1"),whole.Replace("\"Pilot\"","\"Other\""),whole.Replace("\"Joy_2\"","null"),whole.Replace("\"Changes\": [","\"Changes\": [null,")})
            {
                True(text!=whole);File.WriteAllText(file,text);Is(string.Join(' ',store.Unreadable),$"history/{id}/2.json",text);Is(Tell(store.HotasVersions(id)),"3Saved 1Saved");Throws<InvalidDataException>(()=>store.RestoreVersion(store.Hotas,id,2));Is(File.ReadAllText(file),text);
            }
            File.WriteAllText(At(root,"history",id,"4.json"),"{");var now=store.RestoreVersion(store.Hotas,id,1);Is(now.Setup("Pilot").Versions,5,"passed over");Is(File.ReadAllText(At(root,"history",id,"4.json")),"{");Is(Tell(store.HotasVersions(id)),"5Restored<1 3Saved 1Saved");
        });
        test("History: an old version meets today's preset through the usual rules",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var elite=Listed(new Elite()).Start("Pilot");ControlMap Pilot(string body){elite.Own("Pilot.4.2.binds",Preset("Pilot",body));return Ready(Map(elite));}
            var before=Pilot(Pair(gear)+Pair(scoop)+Pair(heat));var draft=new[]{gear,scoop,heat}.Select((x,i)=>(x,i)).Aggregate(new MapDraft(),(x,y)=>Done(MapEditor.Assign(before,x,In(x56,"Joy_"+(y.i+1)),y.x)));var now=store.SaveHotas(store.Hotas.With(draft));var id=now.Setup("Pilot").Id;now=store.KeepVersion(now,id,"",VersionOrigin.Saved);now=store.SaveHotas(now.With(Moves(0)));
            var today=Pilot(Pair(gear,On(x56,"Joy_1"))+Pair(scoop,Keyboard("Key_C"))+Pair(heat));now=store.RestoreVersion(now,id,1);var open=MapEditor.Open(today,now.Draft("Pilot"));Is(string.Join(' ',open.Changes.Select(x=>x.Id.ActionId)),$"{heat} {scoop}","what the preset has is done");Is(Say(today,open),$"Stale! {scoop}.Primary*");
        });
    }

    static void Removals(Action<string,Action> test)
    {
        test("History: a removed profile leaves the list and can come back with everything, and with nothing more",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Joy(scoop))));store.Save(id,2,Change(("COWL",Key(scoop,"Key_2"))));var other=store.Create("pz55","A");store.Apply(id,3);store.Confirm(new(scoop,"keys:Key_2","print"));
            var mine=store.Profiles("pz55").Single(x=>x.Id==id);var bytes=File.ReadAllBytes(At(root,"profiles",id+".json"));string Rest()=>string.Join('\n',Whole(root).Split('\n').Where(x=>!x.Contains(id+".json")&&!x.Contains("applied")));var rest=Rest();
            store.Delete(id);Is(store.Profiles("pz55").Single(),other);True(store.Applied("pz55")==null);Is(store.Removed("pz55").Single(),mine);Is(store.Removed("other").Count,0);Is(Tell(store.Versions(id)),"3Saved 2Saved 1Saved");Is(Rest(),rest);True(File.ReadAllBytes(At(root,"removed",id+".json")).SequenceEqual(bytes));
            foreach(var act in new Action[]{()=>store.Save(id,3,Change(("COWL",null))),()=>store.Rename(id,"X"),()=>store.Apply(id,3),()=>store.Restore(id,3,1),()=>store.Delete(id)})Throws<InvalidOperationException>(act);
            var again=new CockpitStore(root);Is(again.BringBack(id),mine);Is(again.Removed("pz55").Count,0);Is(again.Profiles("pz55").Count,2,"beside the one with the same name");True(again.Applied("pz55")==null,"not applied");Is(Rest(),rest);Is(Tell(again.Versions(id)),"3Saved 2Saved 1Saved");True(File.ReadAllBytes(At(root,"profiles",id+".json")).SequenceEqual(bytes));
            Is(again.Restore(id,3,2).Revision,4);Throws<InvalidOperationException>(()=>again.BringBack(id));Throws<InvalidOperationException>(()=>again.BringBack(Guid.NewGuid().ToString("N")));Throws<ArgumentException>(()=>again.BringBack("../x"));
        });
        test("History: a removal ends only its own profile's use, whatever this window saw last",()=>
        {
            var root=Folder();var (here,there)=(new CockpitStore(root),new CockpitStore(root));var (a,b)=(here.Create("pz55","A").Id,here.Create("pz55","B").Id);here.Apply(a,1);Is(here.Applied("pz55")!.Profile.Id,a);there.Apply(b,1);here.Delete(a);Is(here.Applied("pz55")!.Profile.Id,b,"applied in the other window since");here.Delete(b);True(there.Applied("pz55")==null);
            // Joystick numbers saved by the other window are seen after asking for them.
            var bindings=Snapshot(Pair(scoop),Pair(vision));there.Joystick.ButtonFor(scoop,bindings,vjoy);there.Create("pz55","C",there.Create("pz55","D") with{Assignments=new Dictionary<string,Assignment>{["COWL"]=Joy(scoop)}});Is(here.Joystick.Saved.Count,0);here.ReloadButtons();Is(here.Joystick.Saved[scoop],there.Joystick.Saved[scoop]);File.WriteAllText(At(root,"joystick.json"),"{");here.ReloadButtons();Is(here.Joystick.Saved.Count,0);
        });
        test("History: another applied profile stays applied through a removal and a return",()=>
        {
            var store=new CockpitStore(Folder());var used=store.Create("pz55","Used");var id=store.Create("pz55","A").Id;store.Apply(used.Id,1);var applied=store.Applied("pz55");store.Delete(id);Is(store.Applied("pz55"),applied);store.BringBack(id);Is(store.Applied("pz55"),applied);
        });
        test("History: the latest removal comes first, and a damaged one is named and left alone",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var ids=new[]{"A","B","C"}.Select(x=>store.Create("pz55",x).Id).ToArray();foreach(var (id,i) in ids.Select((x,i)=>(x,i))){store.Delete(id);File.SetLastWriteTimeUtc(At(root,"removed",id+".json"),new DateTime(2026,1,1+i,0,0,0,DateTimeKind.Utc));}Is(string.Concat(store.Removed("pz55").Select(x=>x.Name)),"CBA");
            var file=At(root,"removed",ids[1]+".json");File.WriteAllText(file,"{\"Schema\":2}");Is(string.Join(' ',store.Unreadable),$"removed/{ids[1]}.json");Is(string.Concat(store.Removed("pz55").Select(x=>x.Name)),"CA");Throws<InvalidDataException>(()=>store.BringBack(ids[1]));Is(File.ReadAllText(file),"{\"Schema\":2}");store.BringBack(ids[0]);
            File.WriteAllText(At(root,"history",ids[2],"1.json"),"{");True(store.Unreadable.Contains($"history/{ids[2]}/1.json"),"versions of a removed one too");
        });
        test("History: a move that fails leaves the profile in one place, and a live one is never replaced",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Apply(id,1);bool Live()=>File.Exists(At(root,"profiles",id+".json"));bool Gone()=>File.Exists(At(root,"removed",id+".json"));
            store.BeforeWrite=x=>{if(x.StartsWith("removed/")||x.StartsWith("profiles/"))throw new IOException("held");};Throws<IOException>(()=>store.Delete(id));True(Live()&&!Gone());store.BeforeWrite=null;store.Delete(id);True(!Live()&&Gone());store.BeforeWrite=x=>throw new IOException("held");Throws<IOException>(()=>store.BringBack(id));True(!Live()&&Gone());store.BeforeWrite=null;
            // The same identity is in the list again, for example from a backup.
            File.Copy(At(root,"removed",id+".json"),At(root,"profiles",id+".json"));store.Apply(id,1);var all=Whole(root);Throws<InvalidOperationException>(()=>store.BringBack(id));Throws<InvalidOperationException>(()=>store.Delete(id));Is(Whole(root),all,"neither copy goes, and it stays applied");
        });
        test("History: a removed setup keeps its draft and versions, and returns without becoming active",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var now=store.SaveHotas(store.Hotas.With(Moves(1)));var first=now.Setup("Pilot").Id;now=store.KeepVersion(now,first,"",VersionOrigin.Saved);Throws<InvalidOperationException>(()=>store.RemoveSetup(now,first));now=store.ForkVersion(now,first,1,"Mining");var second=now.Setup("Pilot").Id;
            // The unnamed first one would be found first again. The one in use stays in use all the same.
            now=store.RemoveSetup(now,first);Is(now.Setup("Pilot").Id,second);Is(now.Of("Pilot").Count,1);Is(now.Removed("pilot").Single().Id,first);Is(Tell(store.HotasVersions(first)),"1Saved");Throws<InvalidOperationException>(()=>store.RemoveSetup(now,second));foreach(var act in new Action[]{()=>store.KeepVersion(now,first,"",VersionOrigin.Saved),()=>store.RestoreVersion(now,first,1),()=>store.ForkVersion(now,first,1,"X"),()=>store.RemoveSetup(now,first),()=>now.Use(first),()=>store.BringBackSetup(now,second)})ThrowsAny(act);
            store=new(root);now=store.BringBackSetup(store.Hotas,first);Is(now.Setup("Pilot").Id,second);Is(Token(now.Of("Pilot").Single(x=>x.Id==first).Draft),1);Is(now.Removed("Pilot").Count,0);now=store.RemoveSetup(now,second);Is(now.Setup("Pilot").Id,first,"the one in use was removed");now=store.BringBackSetup(now,second);Is(now.Setup("Pilot").Id,first);
        });
        static void ThrowsAny(Action act){try{act();}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){return;}throw new Exception("Expected a refusal");}
    }

    static void GraphicsVersions(Action<string,Action> test)
    {
        static FileSet Files_(string gamma)=>new(){["Settings.xml"]=Encoding.UTF8.GetBytes($"<GraphicsOptions><PresetName>Custom</PresetName><Gamma>{gamma}</Gamma></GraphicsOptions>"),["Custom.4.4.fxcfg"]=Encoding.UTF8.GetBytes("<Root MajorVersion='4' MinorVersion='4'/>")};var defs=Encoding.UTF8.GetBytes("<GraphicsConfig/>");var later=Encoding.UTF8.GetBytes("<GraphicsConfig><New/></GraphicsConfig>");
        static string Gamma(ProfileStore store,ProfileRevision x)=>Regex.Match(Encoding.UTF8.GetString(store.Files(x.Id)["Settings.xml"]),"<Gamma>(.*)</Gamma>").Groups[1].Value;
        test("History: restoring a graphics revision puts its files on top and keeps the ones between",()=>
        {
            var store=new ProfileStore(Folder());var one=store.Fork("Pilot","VR",Files_("1"),defs,"old build","first");var two=store.Update(one.Id,"FLAT",Files_("2"),later,"new build","");var three=store.Update(two.Id,"FLAT",Files_("3"),later,"new build","");
            var back=store.Restore(three.Id,one.Id);Is($"{back.Number} {back.Mode} {back.GameBuild} {back.Notes} {back.Name} {Gamma(store,back)}","4 VR old build Restored from r001. Pilot 1");True(store.Definitions(back.Id).SequenceEqual(defs));Is(back.ParentId,three.Id);Is(store.Identity(back),store.Identity(one));Is(store.Heads().Single().Id,back.Id);Is(string.Concat(store.History(back.Id).Select(x=>Gamma(store,x)).Order()),"1123");
            Is(store.Restore(back.Id,one.Id).Id,back.Id,"the same files and mode");Is(store.Restore(back.Id,back.Id).Id,back.Id);Is(store.History(back.Id).Count,4);Throws<InvalidOperationException>(()=>store.Restore(three.Id,one.Id));
            var other=store.Fork("Other","VR",Files_("1"),defs,"b","",one.Id);Throws<InvalidOperationException>(()=>store.Restore(back.Id,other.Id));Throws<InvalidOperationException>(()=>store.Restore(other.Id,one.Id));Is(store.Heads().Count,2);
        });
        test("History: protected, historical and damaged graphics revisions are not restored",()=>
        {
            var store=new ProfileStore(Folder());var safe=store.Save("Base","VR",Files_("1"),defs,"b",protect:true);var child=store.Save("Base","VR",Files_("2"),defs,"b",parentId:safe.Id);Is(store.Identity(child),store.Identity(safe));Throws<InvalidOperationException>(()=>store.Restore(child.Id,safe.Id));
            var old=store.Fork("Old","VR",Files_("1"),defs,"b","",historical:true);var next=store.Update(old.Id,"VR",Files_("2"),defs,"b","");Throws<InvalidOperationException>(()=>store.Restore(next.Id,old.Id));
            var one=store.Fork("A","VR",Files_("1"),defs,"b","");var two=store.Update(one.Id,"VR",Files_("2"),defs,"b","");File.AppendAllText(Path.Combine(store.Profiles,one.Id,"Graphics","Settings.xml")," ");Throws<InvalidDataException>(()=>store.Restore(two.Id,one.Id));Is(store.History(two.Id).Count,2);Is(store.Heads().Single(x=>x.Name=="A").Id,two.Id);
        });
        test("History: a graphics write that fails leaves the head and the list as they were",()=>
        {
            for(var step=1;step<9;step++)
            {
                var store=new ProfileStore(Folder());var one=store.Fork("A","VR",Files_("1"),defs,"b","");var two=store.Update(one.Id,"VR",Files_("2"),defs,"b","");var left=step;store.BeforeWrite=_=>{if(--left==0)throw new IOException("full");};var failed=false;try{store.Restore(two.Id,one.Id);}catch(IOException){failed=true;}if(!failed){True(step==5,"four files");break;}
                store.BeforeWrite=null;Is(store.Heads().Single().Id,two.Id);Is(store.History(two.Id).Count,2);Is(store.Restore(two.Id,one.Id).Number,3);
            }
        });
        test("History: two windows cannot put two graphics revisions on one head",()=>
        {
            foreach(var first in new[]{"restore","update","delete","bring back"})foreach(var second in new[]{"restore","update","fork","delete"})
            {
                var root=Folder();var (here,there)=(new ProfileStore(root),new ProfileStore(root));var one=here.Fork("A","VR",Files_("1"),defs,"b","");var two=here.Update(one.Id,"VR",Files_("2"),defs,"b","");if(first=="bring back")here.Delete(two.Id);
                void Act(ProfileStore store,string what,string gamma){if(what=="restore")store.Restore(two.Id,one.Id);else if(what=="update")store.Update(two.Id,"VR",Files_(gamma),defs,"b","");else if(what=="fork")store.Fork("B","VR",Files_(gamma),defs,"b","",two.Id);else if(what=="delete")store.Delete(two.Id);else store.RestoreDeleted(two.Id);}
                // The first one stops after its look at the head, just before it writes.
                using var inside=new ManualResetEventSlim();using var go=new ManualResetEventSlim();here.BeforeWrite=_=>{inside.Set();go.Wait(10_000);};var slow=Task.Run(()=>Act(here,first,"8"));True(inside.Wait(5000));var quick=Task.Run(()=>{try{Act(there,second,"9");return "";}catch(InvalidOperationException ex){return ex.Message;}});True(!quick.Wait(150),"waits");go.Set();True(slow.Wait(5000)&&quick.Wait(8000));
                var refused=second is "restore" or "update"&&first!="bring back";Is(quick.Result.Length>0,refused,$"{first}, {second}: {quick.Result}");if(refused)True(quick.Result.Contains(first=="delete"?"removed":"newer"),quick.Result);
                var all=there.History(one.Id);Is(all.Select(x=>x.Number).Distinct().Count(),all.Count);Is(all.Count(x=>x.ParentId==two.Id),all.Count-2);Is(there.List().Count(x=>x.Name=="B"),second=="fork"?1:0);Is(there.Unreadable.Count,0);
            }
        });
        test("History: the newest graphics revision is the last in order, whatever the clock said, and old libraries keep theirs",()=>
        {
            static void Edit(ProfileStore store,ProfileRevision x,Func<ProfileRevision,ProfileRevision> change)=>JsonIO.Save(Path.Combine(store.Profiles,x.Id,"revision.json"),change(x));static string Order(ProfileStore store,ProfileRevision x)=>string.Join(' ',store.History(x.Id).Select(y=>y.Number));
            var store=new ProfileStore(Folder());var one=store.Fork("A","VR",Files_("1"),defs,"b","");Edit(store,one,x=>x with{Created=x.Created.AddYears(3)});var two=store.Update(one.Id,"VR",Files_("2"),defs,"b","");Is(store.Heads().Single().Id,two.Id);Is(Order(store,one),"2 1");var three=store.Restore(two.Id,one.Id);Is(three.Number,3);Is(store.Heads().Single().Id,three.Id);
            // Two windows of an older version gave one number twice. The later one was the head, and stays it.
            var twin=three with{Id=Guid.NewGuid().ToString("N"),Created=three.Created.AddMinutes(1)};Directory.CreateDirectory(Path.Combine(store.Profiles,twin.Id));foreach(var file in Directory.GetFiles(Path.Combine(store.Profiles,three.Id),"*",SearchOption.AllDirectories)){var to=file.Replace(three.Id,twin.Id);Directory.CreateDirectory(Path.GetDirectoryName(to)!);File.Copy(file,to);}
            Edit(store,twin,x=>x);Is(store.Heads().Single().Id,twin.Id);Throws<InvalidOperationException>(()=>store.Update(three.Id,"VR",Files_("4"),defs,"b",""));Is(store.Update(twin.Id,"VR",Files_("4"),defs,"b","").Number,4);
            // The first version had no preset identity and counted by name, so a fork of the same name went on counting.
            var early=new ProfileStore(Folder());var a=early.Save("Old","VR",Files_("1"),defs,"b");var b=early.Save("Old","VR",Files_("2"),defs,"b",parentId:a.Id);var c=early.Save("Old","FLAT",Files_("3"),defs,"b",parentId:b.Id);var d=early.Save("Old","VR",Files_("4"),defs,"b",parentId:b.Id);foreach(var (x,number) in new[]{(a,1),(b,2),(c,3),(d,4)})Edit(early,x,y=>y with{PresetId="",Number=number});
            Is(string.Join(' ',early.Heads().Select(x=>x.Number).Order()),"3 4");Is(Order(early,d),"4 2 1");var next=early.Update(d.Id,"VR",Files_("5"),defs,"b","");Is(next.Number,5);Is(early.Identity(next),a.Id);Is(Order(early,a),"5 4 2 1");
            // A removed preset goes on from its own numbers.
            early.Delete(next.Id);Is(early.Save("Old","VR",Files_("6"),defs,"b",parentId:next.Id).Number,6);early.RestoreDeleted(a.Id);Is(Order(early,a),"6 5 4 2 1");
        });
        test("History: a damaged graphics revision is named and left alone, and every other one can be used",()=>
        {
            var root=Folder();var store=new ProfileStore(root);var one=store.Fork("A","VR",Files_("1"),defs,"b","");var two=store.Update(one.Id,"VR",Files_("2"),defs,"b","");var three=store.Update(two.Id,"VR",Files_("3"),defs,"b","");var other=store.Fork("B","VR",Files_("4"),defs,"b","");var file=Path.Combine(store.Profiles,one.Id,"revision.json");var whole=File.ReadAllText(file);
            foreach(var text in new[]{"","{","null","[]",whole.Replace(one.Id,other.Id),whole.Replace("\"A\"","null"),whole.Replace("\"VR\"","null"),whole.Replace("\"Number\": 1","\"Number\": 0"),whole.Replace("\"Number\": 1","\"Number\": \"x\""),whole.Replace("\"Hashes\": {","\"Hashes\": null, \"Gone\": {")})
            {
                True(text!=whole);File.WriteAllText(file,text);Is(string.Join(' ',store.Unreadable),one.Id,text);Is(string.Join(' ',store.History(three.Id).Select(x=>x.Number)),"3 2");Is(store.Heads().Count,2);Is(store.List().Count,3);Is(Gamma(store,store.Get(two.Id)),"2");Is(store.Restore(three.Id,three.Id).Id,three.Id);
                foreach(var act in new Action[]{()=>store.Get(one.Id),()=>store.Files(one.Id),()=>store.Definitions(one.Id),()=>store.Restore(three.Id,one.Id),()=>store.Delete(one.Id)})ThrowsDamaged(act);store.Delete(three.Id);Is(store.DeletedHeads().Single().Id,three.Id);store.RestoreDeleted(two.Id);Is(File.ReadAllText(file),text);
            }
            var back=store.Restore(three.Id,two.Id);Is(back.Number,4);Is(Gamma(store,back),"2");
            // Without an identity of its own a revision is told by its parents. Where that ends, it stands by itself and is still there.
            JsonIO.Save(Path.Combine(store.Profiles,two.Id,"revision.json"),two with{PresetId=""});Is(store.Heads().Count,3);Is(store.History(two.Id).Single().Id,two.Id);
            // A list of removed presets that cannot be read hides nothing and is not replaced.
            var list=Path.Combine(root,"deleted-presets.json");File.WriteAllText(list,"{");True(store.Unreadable.Contains("deleted-presets.json"));Is(store.Heads().Count,3);Throws<InvalidDataException>(()=>store.Delete(other.Id));Is(File.ReadAllText(list),"{");
            foreach(var folder in Directory.GetDirectories(store.Profiles))File.WriteAllText(Path.Combine(folder,"revision.json"),"{");True(store.HasRevisions,"no new library");Is(store.List().Count,0);
            static void ThrowsDamaged(Action act){try{act();}catch(Exception ex) when(ex is InvalidDataException or System.Text.Json.JsonException){return;}throw new Exception("Expected a refusal");}
        });
        test("History: a deleted graphics preset is listed by its latest revision and comes back whole",()=>
        {
            var root=Folder();var store=new ProfileStore(root);var one=store.Fork("A","VR",Files_("1"),defs,"b","");var two=store.Update(one.Id,"VR",Files_("2"),defs,"b","");var other=store.Fork("B","VR",Files_("3"),defs,"b","");Is(store.DeletedHeads().Count,0);store.Delete(two.Id);store=new(root);Is(store.DeletedHeads().Single().Id,two.Id);Is(store.Heads().Single().Id,other.Id);
            store.RestoreDeleted(two.Id);Is(store.DeletedHeads().Count,0);Is(store.Heads().Count,2);Is(store.Restore(two.Id,one.Id).Number,3);store.Delete(one.Id);store.Delete(other.Id);Is(store.DeletedHeads().Count,2);Is(store.List().Count,0);
        });
    }

    /// <summary>Two windows, failing writes and a book kept here of what each document must still have.</summary>
    static void RandomHistory(Action<string,Action> test)
    {
        test("History: after any random use no version is lost, changed or doubled, and nothing stands in two places",()=>
        {
            var seen=new Dictionary<string,int>();void Count(string what)=>seen[what]=seen.GetValueOrDefault(what)+1;
            for(var seed=0;seed<40;seed++)
            {
                var dice=new Random(seed);var root=Folder();CockpitStore[] windows=[new(root),new(root)];var book=new Dictionary<string,List<(int Number,string Held)>>();var removed=new HashSet<string>();string[] keys=["Key_1","Key_2","Key_3"];
                for(var step=0;step<40;step++)
                {
                    var store=windows[dice.Next(2)];var left=dice.Next(12);store.BeforeWrite=_=>{if(left-->0)return;left=99;throw new IOException("full");};if(dice.Next(3)>0)store.BeforeWrite=null;
                    var live=store.Profiles("pz55");var mine=live.Count==0?null:live[dice.Next(live.Count)];var what=mine==null?"create":new[]{"create","save","save","save","save","restore","restore","fork","delete","return"}[dice.Next(10)];
                    try
                    {
                        CockpitProfile? made=null;
                        if(what=="create")made=store.Create("pz55","P"+step);
                        else if(what=="save")made=store.Save(mine!.Id,mine.Revision,Change(("COWL",dice.Next(4) is var n&&n==3?null:Key(scoop,keys[n]))));
                        else if(what=="restore"){var all=store.Versions(mine!.Id);var pick=all[dice.Next(all.Count)];made=store.Restore(mine.Id,mine.Revision,pick.Info.Number);Is(Held(made),Held(pick.Profile));}
                        else if(what=="fork"){var all=store.Versions(mine!.Id);var pick=all[dice.Next(all.Count)];made=store.Fork(mine.Id,pick.Info.Number,"F");Is(Held(made),Held(pick.Profile));True(!book.ContainsKey(made.Id));}
                        else if(what=="delete"){store.Delete(mine!.Id);removed.Add(mine.Id);}
                        else if(removed.Count>0){var id=removed.Order().ElementAt(dice.Next(removed.Count));made=store.BringBack(id);removed.Remove(id);}
                        if(made!=null){if(!book.TryGetValue(made.Id,out var kept))book[made.Id]=kept=[];if(kept.Count==0||kept[0].Held!=Held(made))kept.Insert(0,(made.Revision,Held(made)));}Count(what);
                    }
                    catch(IOException){Count("failed");}
                    foreach(var window in windows)
                    {
                        var there=window.Profiles("pz55").Select(x=>x.Id).ToHashSet();var away=window.Removed("pz55").Select(x=>x.Id).ToHashSet();True(there.SetEquals(book.Keys.Except(removed))&&away.SetEquals(removed),$"{seed} {step} {what}");
                        foreach(var (id,kept) in book)Is(string.Join('|',window.Versions(id).Select(x=>x.Info.Number+Held(x.Profile))),string.Join('|',kept.Select(x=>x.Number+x.Held)),$"{seed} {step} {what}");Is(window.Unreadable.Count,0);
                    }
                }
            }
            foreach(var what in "create save restore fork delete return failed".Split(' '))True(seen.GetValueOrDefault(what)>=20,what+" "+seen.GetValueOrDefault(what));
        });
        test("History: after any random use of setups no kept draft is lost and the active one changes only on purpose",()=>
        {
            var counts=new Dictionary<string,int>();
            for(var seed=0;seed<40;seed++)
            {
                var dice=new Random(seed);var root=Folder();var store=new CockpitStore(root);var now=store.SaveHotas(store.Hotas.With(Moves(1)));var book=new Dictionary<string,List<int>>{[now.Setup("Pilot").Id]=[]};
                for(var step=0;step<40;step++)
                {
                    now=store.Hotas;var active=now.Setup("Pilot");var draft=Token(active.Draft);var kept=book[active.Id];var left=dice.Next(6);store.BeforeWrite=dice.Next(4)>0?null:_=>{if(left-->0)return;left=99;throw new IOException("full");};var want=active.Id;var what=new[]{"edit","edit","edit","keep","keep","restore","restore","fork","use","remove","return"}[dice.Next(11)];
                    try
                    {
                        if(what=="edit")store.SaveHotas(now.With(Moves(dice.Next(6))));
                        else if(what=="keep"){store.KeepVersion(now,active.Id,"",VersionOrigin.Saved);if(kept.Count==0||kept[0]!=draft)kept.Insert(0,draft);}
                        else if(what=="restore"&&store.HotasVersions(active.Id) is{Count:>0} all)
                        {
                            var pick=all[dice.Next(all.Count)];Is(Token(store.RestoreVersion(now,active.Id,pick.Info.Number).Draft("Pilot")),Token(pick.Draft));if(!kept.Contains(draft)){kept.Insert(0,draft);counts["aside"]=counts.GetValueOrDefault("aside")+1;}if(kept[0]!=Token(pick.Draft))kept.Insert(0,Token(pick.Draft));
                        }
                        else if(what=="fork"&&store.HotasVersions(active.Id) is{Count:>0} from){var next=store.ForkVersion(now,active.Id,from[0].Info.Number,"S"+step);want=next.Setup("Pilot").Id;True(!book.ContainsKey(want));book[want]=[Token(from[0].Draft)];}
                        else if(what=="use"){var any=now.Of("Pilot")[dice.Next(now.Of("Pilot").Count)];store.SaveHotas(now.Use(any.Id));want=any.Id;}
                        else if(what=="remove"&&now.Of("Pilot") is{Count:>1} some){var gone=some[dice.Next(some.Count)];store.RemoveSetup(now,gone.Id);if(gone.Id==want)want="";}
                        else if(what=="return"&&now.Removed("Pilot") is{Count:>0} back)store.BringBackSetup(now,back[0].Id);
                        else continue;
                        counts[what]=counts.GetValueOrDefault(what)+1;
                    }
                    catch(IOException){Is(store.Hotas,now,$"{seed} {step} {what}");counts["failed"]=counts.GetValueOrDefault("failed")+1;}
                    now=new CockpitStore(root).Hotas;if(want.Length>0)Is(now.Setup("Pilot").Id,want,$"{seed} {step} {what}");True(now.Of("Pilot").Count>0);True(now.Setups.Select(x=>x.Id).ToHashSet().SetEquals(book.Keys));foreach(var (id,drafts) in book)Is(string.Join(' ',store.HotasVersions(id).Select(x=>Token(x.Draft))),string.Join(' ',drafts),$"{seed} {step} {what}");Is(store.Unreadable.Count,0);
                }
            }
            foreach(var what in "edit keep restore fork use remove return failed aside".Split(' '))True(counts.GetValueOrDefault(what)>=15,what+" "+counts.GetValueOrDefault(what));
        });
    }
}
