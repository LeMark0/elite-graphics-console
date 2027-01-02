using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    static Dictionary<string,Assignment?> Change(params (string Control,Assignment? Value)[] all)=>all.ToDictionary(x=>x.Control,x=>x.Value);
    /// <summary>Without the lock and the versions, which have tests of their own.</summary>
    static string[] Files(string root)=>Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(x=>Path.GetFileName(x)!=".lock"&&!x.Contains(Path.DirectorySeparatorChar+"history"+Path.DirectorySeparatorChar)).ToArray();

    static void Store(Action<string,Action> test)
    {
        test("Cockpit: an empty data folder is safe to read and stays empty",()=>
        {
            var root=Path.Combine(Folder(),"none");var store=new CockpitStore(root);
            Is(store.Profiles("pz55").Count,0);Is(store.Profiles("other").Count,0);Is(store.Unreadable.Count,0);True(store.Applied("pz55")==null&&store.Applied("other")==null);
            True(!store.IsConfirmed(new(scoop,"r","f")));Is(store.Joystick.Saved.Count,0);True(!Directory.Exists(root));
        });
        test("Cockpit: profiles survive a restart, one change leaves the others, null clears",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var made=store.Create("pz55","  Exploration ");Is(made.Name,"Exploration");Is(made.Revision,1);
            var both=store.Save(made.Id,1,Change(("COWL",Key(scoop,"Key_Home","Key_LeftShift")),("PITOT_HEAT",new(vision,PressMode.EveryFlip,RouteKind.Keyboard,null))));Is(both.Revision,2);
            Is(new CockpitStore(root).Profiles("pz55").Single(),both);
            var one=store.Save(made.Id,2,Change(("COWL",null)));Is(string.Join(' ',one.Assignments.Keys),"PITOT_HEAT");Is(one.Revision,3);
            Is(store.Save(made.Id,3,Change(("COWL",null))).Revision,3,"no change");Is(store.Rename(made.Id,"Deep space").Revision,3);Is(store.Profiles("pz55").Single().Name,"Deep space");
            var copy=store.Create("pz55","Copy",one);Is(copy.Revision,1);True(copy.Id!=one.Id);Is(copy.Assignments,one.Assignments);
            store.Delete(made.Id);Is(store.Profiles("pz55").Single().Id,copy.Id);Throws<InvalidOperationException>(()=>store.Rename(made.Id,"Gone"));
        });
        test("Cockpit: a stale revision throws and writes nothing",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;var second=new CockpitStore(root);
            second.Save(id,1,Change(("BAT",Key(gear,"Key_L"))));var before=store.Profiles("pz55").Single();
            Throws<StaleProfileException>(()=>store.Save(id,1,Change(("COWL",Key(scoop,"Key_Home")))));Throws<StaleProfileException>(()=>store.Apply(id,1));Throws<StaleProfileException>(()=>store.Save(id,3,Change()));
            Is(store.Profiles("pz55").Single(),before);True(store.Applied("pz55")==null);Is(store.Save(id,2,Change(("COWL",Key(scoop,"Key_Home")))).Revision,3);
        });
        test("Cockpit: an action stays on one control, and can move in one save",()=>
        {
            var store=new CockpitStore(Folder());var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_Home"))));
            Throws<ArgumentException>(()=>store.Save(id,2,Change(("BAT",Key(scoop,"Key_Home")))));Is(string.Join(' ',store.Save(id,2,Change(("BAT",Key(scoop,"Key_Home")),("COWL",null))).Assignments.Keys),"BAT");
        });
        test("Cockpit: invalid input is refused before anything is written",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;var before=File.ReadAllText(Files(root).Single());
            Throws<ArgumentException>(()=>store.Create("x56","A"));Throws<ArgumentException>(()=>store.Create("pz55"," "));Throws<ArgumentException>(()=>store.Rename(id,new string('x',101)));Throws<ArgumentException>(()=>store.Delete("../../x"));
            Throws<ArgumentException>(()=>store.Save(id,1,Change(("NOPE",Joy(scoop)))));Throws<ArgumentException>(()=>store.Save(id,1,Change(("COWL",Joy("bad id/..")))));Throws<ArgumentException>(()=>store.Save(id,1,Change(("COWL",Joy(scoop,(PressMode)9)))));
            Throws<ArgumentException>(()=>store.Save(id,1,Change(("IGNITION.L",Joy(vision)))));Is(File.ReadAllText(Files(root).Single()),before);
            Is(store.Save(id,1,Change(("IGNITION.L",Joy(vision,PressMode.EveryFlip)))).Revision,2);
        });
        test("Cockpit: an applied version stays exact until it is applied again, cleared or deleted",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;var old=store.Save(id,1,Change(("COWL",Key(scoop,"Key_Home"))));
            store.Apply(id,2);store.Save(id,2,Change(("COWL",null)));Is(new CockpitStore(root).Applied("pz55")!.Profile,old);
            store.Apply(id,3);Is(store.Applied("pz55")!.Profile.Assignments.Count,0);store.ClearApplied("pz55");True(store.Applied("pz55")==null);store.ClearApplied("pz55");
            var other=store.Create("pz55","B").Id;store.Apply(id,3);store.Delete(other);True(store.Applied("pz55")!=null);store.Delete(id);True(store.Applied("pz55")==null);
        });
        test("Cockpit: damaged and newer files are listed, kept and never overwritten",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var good=store.Create("pz55","Good");var bad=store.Create("pz55","Bad");
            store.Apply(good.Id,1);store.Confirm(new(scoop,"keys:Key_A","print"));
            string At(string name)=>Path.Combine(root,"cockpit",name);var profile=At($"profiles/{bad.Id}.json");var whole=File.ReadAllText(profile);
            foreach(var text in new[]{"","{","[]","null",whole.Replace("\"Schema\": 1","\"Schema\": 2"),whole.Replace("\"Schema\": 1","\"Schema\": \"1\""),whole.Replace("\"Name\"","\"Future\": 1, \"Name\""),whole.Replace("pz55","x56"),whole.Replace(bad.Id,good.Id),whole.Replace("\"Assignments\": {}","\"Assignments\": {\"COWL\": null}"),whole.Replace("\"Revision\": 1","\"Revision\": 0")})
            {
                True(text!=whole,"fixture changed nothing");File.WriteAllText(profile,text);
                Is(string.Join(' ',store.Unreadable),$"profiles/{bad.Id}.json",text);Is(store.Profiles("pz55").Single().Id,good.Id);
                Throws<InvalidDataException>(()=>store.Save(bad.Id,1,Change(("COWL",Joy(scoop)))));Throws<InvalidDataException>(()=>store.Rename(bad.Id,"X"));Throws<InvalidDataException>(()=>store.Delete(bad.Id));Throws<InvalidDataException>(()=>store.Apply(bad.Id,1));
                Is(File.ReadAllText(profile),text);
            }
            File.WriteAllText(profile,whole);Is(store.Unreadable.Count,0);
            var read=Snapshot(Pair(scoop),Pair(vision));Is(store.Joystick.ButtonFor(scoop,read,vjoy),new(1,1));
            foreach(var name in new[]{"applied/pz55.json","confirmed.json","joystick.json"})File.WriteAllText(At(name),"{\"Schema\":2}");
            Is(string.Join(' ',store.Unreadable),"applied/pz55.json joystick.json confirmed.json");True(store.Applied("pz55")==null);True(!store.IsConfirmed(new(scoop,"keys:Key_A","print")));
            Throws<InvalidDataException>(()=>store.Apply(good.Id,1));Throws<InvalidDataException>(()=>store.ClearApplied("pz55"));Throws<InvalidDataException>(()=>store.Confirm(new(scoop,"keys:Key_A","print")));
            var reopened=new CockpitStore(root);True(reopened.Joystick.ButtonFor(scoop,read,vjoy)==null,"unknown saved numbers");
            True(store.Joystick.ButtonFor(vision,read,vjoy)==null,"no new offer either");Throws<InvalidDataException>(()=>store.Save(good.Id,1,Change(("COWL",Joy(scoop)))));Is(store.Profiles("pz55").Single(x=>x.Id==good.Id).Revision,1);
            foreach(var name in new[]{"applied/pz55.json","confirmed.json","joystick.json"})Is(File.ReadAllText(At(name)),"{\"Schema\":2}");
        });
        test("Cockpit: every truncated profile is listed as unreadable",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Key(scoop,"Key_Home","Key_LeftShift"))));
            var file=Files(root).Single();var whole=File.ReadAllText(file);
            for(var i=0;i<whole.Length;i++){File.WriteAllText(file,whole[..i]);Is(store.Unreadable.Count,1,"cut at "+i);Is(store.Profiles("pz55").Count,0);}
        });
        test("Cockpit: a joystick number is written with the profile and then shared by every profile",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var read=Snapshot(Pair(scoop),Pair(vision),Pair(heat));var a=store.Create("pz55","A").Id;var b=store.Create("pz55","B").Id;
            Is(store.Joystick.ButtonFor(vision,read,vjoy),new(1,1));Is(store.Joystick.ButtonFor(scoop,read,vjoy),new(1,2));Is(Files(root).Length,2,"drafts write nothing");
            store.Save(a,1,Change(("COWL",Joy(scoop))));Is(string.Join(' ',store.Joystick.Saved.Select(x=>$"{x.Key} {x.Value.Button}")),scoop+" 2");
            store.Joystick.Release(scoop);store.Joystick.Release(vision);var again=new CockpitStore(root);Is(again.Joystick.ButtonFor(scoop,read,vjoy),new(1,2));Is(again.Joystick.ButtonFor(heat,read,vjoy),new(1,1));
            again.Save(b,1,Change(("BAT",Joy(scoop))));Is(again.Joystick.Saved.Count,1);again.Delete(a);again.Delete(b);Is(new CockpitStore(root).Joystick.Saved[scoop],new(1,2));
        });
        test("Cockpit: two running copies cannot save one number for two actions",()=>
        {
            var root=Folder();var first=new CockpitStore(root);var second=new CockpitStore(root);var read=Snapshot(Pair(scoop),Pair(vision));var id=first.Create("pz55","A").Id;
            Is(first.Joystick.ButtonFor(scoop,read,vjoy),new(1,1));Is(second.Joystick.ButtonFor(vision,read,vjoy),new(1,1),"both offered before either was saved");first.Save(id,1,Change(("COWL",Joy(scoop))));
            Throws<InvalidOperationException>(()=>second.Save(id,2,Change(("BAT",Joy(vision)))));Is(new CockpitStore(root).Joystick.Saved.Count,1);Is(first.Profiles("pz55").Single().Revision,2);
            Is(second.Joystick.ButtonFor(vision,read,vjoy),new(1,2),"the next offer is free");second.Save(id,2,Change(("BAT",Joy(vision))));Is(first.Joystick.ButtonFor(heat,Snapshot(Pair(heat)),vjoy),new(1,3),"a new offer reads the file again");
        });
        test("Cockpit: applying keeps a number that was chosen after the profile was saved",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var id=store.Create("pz55","A").Id;store.Save(id,1,Change(("COWL",Joy(scoop))));Is(store.Joystick.Saved.Count,0);
            Is(store.Joystick.ButtonFor(scoop,Snapshot(Pair(scoop)),vjoy),new(1,1));store.Apply(id,2);Is(new CockpitStore(root).Joystick.Saved[scoop],new(1,1));
        });
        test("Cockpit: a confirmation counts for one action, route and set of bindings",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var read=Snapshot(Pair(scoop));var value=Key(scoop,"Key_Home","Key_LeftShift");
            var route=RouteConfirmation.For(value,read,store.Joystick)!;Is(route,new(scoop,"keys:Key_LeftShift+Key_Home",read.Fingerprint));
            store.Confirm(route);store.Confirm(route);store=new(root);True(store.IsConfirmed(route));
            True(!store.IsConfirmed(route with{BindingsFingerprint="other"})&&!store.IsConfirmed(route with{Route="keys:Key_Home"})&&!store.IsConfirmed(route with{ActionId=vision}));
            True(RouteConfirmation.For(value,new(),store.Joystick)==null&&RouteConfirmation.For(value with{Keys=null},read,store.Joystick)==null&&RouteConfirmation.For(Joy(scoop),read,store.Joystick)==null);
            store.Joystick.ButtonFor(scoop,read,vjoy);store.Save(store.Create("pz55","A").Id,1,Change(("COWL",Joy(scoop))));Is(RouteConfirmation.For(Joy(scoop),read,store.Joystick)!.Route,"vjoy:1:1");
            Throws<ArgumentException>(()=>store.Confirm(route with{BindingsFingerprint=""}));
        });
    }
}
