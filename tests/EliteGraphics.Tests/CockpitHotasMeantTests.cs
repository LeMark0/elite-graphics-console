using System.Text;
using System.Xml.Linq;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>The pilot means one control on one controller. Its number, its index and the rest of its slot can each change without that.</summary>
static partial class CockpitTests
{
    /// <summary>A page over a store with every model, as the app keeps one.</summary>
    sealed class Page(string root,Func<ControlMap> read)
    {
        public readonly CockpitStore Store=new(root);public Page Again()=>new(root,read);public ControlMap Map=>read();public HotasMemory All=>Store.Hotas;
        public MapDraft Stored=>All.Draft(Map.PresetName);public string Id=>All.Setup(Map.PresetName).Id;
        public DeviceKey? Key(string model)=>InputDevices.Identify(Map,Stored,[model],All.Picked.GetValueOrDefault(model)).Key;
        public Dictionary<string,DeviceKey?> Keys=>InputDevices.All.ToDictionary(x=>x.Id,x=>Key(x.Id));
        public InputDevice Device(string model)=>InputDevices.With(InputDevices.Find(model)!,All.Placed);
        public MapDraft Show(MapDraft draft)=>MapEditor.Open(Map,InputDevices.All.Aggregate(draft,(x,model)=>Key(model.Id) is{IsPlanned:false} key?MapEditor.Settle(Map,x,model.Id,key,All.Placed):x));
        public MapDraft Shown=>Show(Stored);
        public InputRef At(string model,string control)=>new(Key(model)!,Device(model).Input(control)!.Token);
        public void Keep(MapDraft next)=>Store.SaveHotas(All.With(MapEditor.ToKeep(Map,Stored,Shown,next)));
        public Edit Do(Func<MapDraft,Edit> work){var edit=work(Shown);Done(edit);Keep(edit.Draft);return edit;}
        public void Put(string model,string control,string action,SlotKind? slot=null)=>Do(x=>MapEditor.Assign(Map,x,At(model,control),action,slot));
        public void Place(string model,string token,string control)=>Store.SaveHotas(All.With(new PlacedInput(model,token,control)));
        public void Pick(DeviceKey key)=>Store.SaveHotas(All with{Picked=new Dictionary<string,DeviceKey>(All.Picked){[Model(key.Device)]=key}});
        public IReadOnlyList<Finding> Said(params PanelUse[] panel)=>MapCheck.Check(Map,Shown,panel);
        public string Stops=>string.Join(' ',Said().Where(x=>x.StopsCopy).Select(x=>x.Kind));
        /// <summary>A slot of the copy, read from its bytes. "" when it is empty.</summary>
        public string Copy(string action,string side="Primary")=>Press_(XDocument.Parse(Encoding.UTF8.GetString(Written_(Map,Shown))).Root!.Element(action)!.Element(side)!);
    }
    static byte[] Written_(ControlMap map,MapDraft draft)=>PresetText.Rewrite(File.ReadAllBytes(map.File),"Copy",MapEditor.At(map,draft).Live.ToDictionary(x=>x.Id,x=>new PresetText.Value(x.After,x.Moved)));
    /// <summary>"modifier+modifier+input", each as name, number and token. A long press has ~ in front.</summary>
    static string Press_(XElement slot)
    {
        static string One(XElement x)=>(string)x.Attribute("Device")!+((string?)x.Attribute("DeviceIndex") is {} i?"#"+i:"")+" "+(string)x.Attribute("Key")!;
        return ((string?)slot.Attribute("Key")??"")==""?"":((string?)slot.Element("Hold")?.Attribute("Value")=="1"?"~":"")+string.Join('+',[..slot.Elements("Modifier").Select(One).Order(StringComparer.Ordinal),One(slot)]);
    }
    static string Named_(IEnumerable<Finding> all)=>string.Join("; ",all.Where(x=>x.Device!=null).Select(x=>$"{x.Kind} {Model(x.Device!.Device)}{(x.Device.Index is {} i?"#"+i:"")}{(x.IsModifier?" held":"")}{(x.Token==""?"":" "+x.Token)}"));
    static PanelUse Cowl(string action,string key)=>new(new CockpitProfile{DeviceTypeId="pz55",Assignments=new Dictionary<string,Assignment>{["COWL"]=new(action,PressMode.EveryFlip,RouteKind.Keyboard,new(key,[]))}},true,new Dictionary<string,JoystickButton>());

    static void HotasMeant(Action<string,Action> test)
    {
        test("HOTAS meant: a batch moves the controls of the old stick and not the numbers they have in the table",()=>
        {
            foreach(var (name,model,clutch) in new[]{(pro,proId,"Joy_31"),(x52,oldId,"Joy_30")})
            {
                // Number 3 is the throttle's D here, and the stick's A is on 50. A chord holds each of them for a button of the other part.
                var map=Map(Pair(fire,On(name,"Joy_1",0)),Pair(scoop,On(name,"Joy_3",0)),Pair(heat,On(name,"Joy_50",0)),Chorded(toggle,On(name,"Joy_1",0),On(name,"Joy_3",0)),Chorded(next,On(name,"Joy_8",0),On(name,"Joy_50",0)),Pair(gear,On(x56,"Joy_8",0)));
                var root=Folder();var page=new Page(root,()=>map);page.Place(model,"Joy_3","D");
                IReadOnlyList<MoveOffer> Offers()=>MapEditor.Offers(map,page.Shown,page.Device(model),new(name,0),page.Device(stickId),new(x56,0));string Say_()=>string.Join(' ',Offers().Select(x=>$"{x.FromInput}>{x.ToInput}:{x.From.Token}>{x.To.Token}"));
                Is(Say_(),"S.TRIGGER>TRIGGER:Joy_1>Joy_1","A has no known number now");page.Place(model,"Joy_50","S.A");page.Place(stickId,"Joy_60","A");Is(Say_(),"S.TRIGGER>TRIGGER:Joy_1>Joy_1 S.A>A:Joy_50>Joy_60");
                // Without the placed inputs the throttle's button would go.
                Is(string.Join(' ',MapEditor.Offers(map,blank,InputDevices.Find(model)!,new(name,0),InputDevices.X56Stick,new(x56,0)).Select(x=>x.From.Token)),"Joy_1 Joy_3");
                var before=page.Stored;foreach(var x in Offers())page.Do(y=>MapEditor.Move(map,y,x.From,x.To));page=new(root,()=>map);
                Is(page.Copy(fire),x56+"#0 Joy_1");Is(page.Copy(scoop),name+"#0 Joy_3","the throttle keeps its own");Is(page.Copy(heat),x56+"#0 Joy_60");Is(page.Copy(toggle),$"{name}#0 Joy_3+{x56}#0 Joy_1");Is(page.Copy(next),$"{x56}#0 Joy_60+{name}#0 Joy_8");Is(page.Stops,"");
                page.Store.SaveHotas(page.All.With(before));Is(page.Copy(fire)+page.Copy(heat),$"{name}#0 Joy_1{name}#0 Joy_50");Is(Offers().Count,2);
                Is(MapEditor.Offers(map,blank,page.Device(model),new(name,0),page.Device(stickId),new(name,1)).Count,0,"this key is not one of this model");
            }
        });
        test("HOTAS meant: a control whose number another one took has none, and its plan waits for the real one",()=>
        {
            foreach(var (taker,own) in new[]{("S.T1.UP","Joy_9"),("E","Joy_8")})foreach(var inOrder in new[]{true,false})foreach(var listed in new[]{true,false})
            {
                string where=taker+inOrder+listed,body=Pair(fire)+Pair(scoop)+Pair(heat)+Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5"))+AxisOf(throttle);var bare=listed?Map(body):Ready(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",body))));var there=Map(Pair(fire),Pair(scoop),Pair(heat),Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5")),AxisOf(throttle),Pair(gear,On(pro,"Joy_20",0)));
                var now=bare;var root=Folder();var page=new Page(root,()=>now);page.Put(proId,"D",fire);page.Put(proId,taker,scoop);page.Do(x=>MapEditor.Move(now,x,In(pad,"Joy_5"),page.At(proId,"D")));page.Store.KeepVersion(page.All,page.Id,"v",VersionOrigin.Saved);
                if(inOrder)now=there;page.Place(proId,"Joy_7",taker);now=there;
                // The input and the modifier wait. They say which control it is, and no number stands in for it.
                void Waits()
                {
                    Is(page.Stops,"SignalUnknown",where);var said=page.Said().Single(x=>x.Kind==FindingKind.SignalUnknown);Is(said.Device,DeviceKey.Planned(proId));True(said is{Blocks:false,IsModifier:true,Fixes.Count:0}||said is{Blocks:false,Fixes.Count:0}&&said.One.ActionId==fire);
                    var meant=InputDevices.Meant(InputDevices.X52ProThrottle,page.All.Placed,said.Token)!;Is(meant.Id+meant.Token,"D");Is(InputDevices.Meant(page.Device(proId),page.All.Placed,"Joy_7")!.Id,taker);
                    Is(Names(page.Shown),$"{pro}#0 {pad} planned:{proId}");Is(page.Shown.Changes.Single(x=>x.Id.ActionId==scoop).After.Key,"Joy_7");Throws<InvalidDataException>(()=>Written_(now,page.Shown));Is(Joins_(now,page.Shown),SetupProblem.SignalUnknown);
                    foreach(var one in page.Stored.Changes.Where(x=>x.Id.ActionId is fire or toggle))Is(Joins_(now,page.Show(page.Stored with{Changes=[one]})),SetupProblem.SignalUnknown,one.Id.ActionId);
                }
                Waits();page=new(root,()=>now);Waits();page.Store.RestoreVersion(page.All,page.Id,1);Waits();page.Do(x=>MapEditor.Assign(now,x,page.At(proId,"D") with{Token="Joy_16"},heat));Waits();
                // The other one's old number belongs to nobody. Found on the throttle, it is a signal like any other, and not D's.
                page.Do(x=>MapEditor.Assign(now,x,new(new(pro,0),own),heat,SlotKind.Secondary));Waits();page.Do(x=>MapEditor.Clear(now,x,[First(heat),Second(heat)]));
                Is(now.Devices.Count(x=>x.InputDeviceId==proId),1);now=bare;Is(page.Said().Count(x=>x.Kind==FindingKind.DevicePlanned),listed?0:1,"without any name one word is enough");if(!listed)Is(Joins_(now,page.Shown),SetupProblem.DevicePlanned);now=there;
                // D is found, in one go for both places, and a version from before says it too.
                page.Place(proId,"Joy_41","D");Is(page.Stops,"");foreach(var _ in new[]{1,2}){Is(page.Copy(fire),pro+"#0 Joy_41",where);Is(page.Copy(scoop),pro+"#0 Joy_7");Is(page.Copy(toggle),$"{pro}#0 Joy_41+{pad} Joy_9");page.Store.RestoreVersion(page.All,page.Id,1);}
                // A draft that was put aside meanwhile, such as a step to undo, finds its signal when it is stored, and when it is shown.
                var aside=page.Stored with{Changes=[..page.Stored.Changes.Select(x=>x.Id.ActionId==fire?x with{After=x.After with{Key="?D"}}:x)]};Is(page.Show(aside).Changes.Single(x=>x.Id.ActionId==fire).After.Key,"Joy_41");Is(page.All.With(aside).Draft("Pilot").Changes.Single(x=>x.Id.ActionId==fire).After.Key,"Joy_41");
            }
            // An axis and one direction of it. The catalogue's rotary sits on the slider's signal.
            var turn=Map(Pair(fire),AxisOf(throttle),Pair(gear,On(pro,"Joy_20",0)));var desk=new Page(Folder(),()=>Map(Pair(fire),AxisOf(throttle)));desk.Put(proId,"SLIDER",throttle);desk.Do(x=>MapEditor.Assign(desk.Map,x,Plan(proId,"Neg_Joy_UAxis"),fire));desk.Place(proId,"Joy_UAxis","ROTARY.E");
            Is(string.Join(' ',desk.Stored.Changes.Select(x=>x.After.Key)),"Neg_?SLIDERAxis ?SLIDERAxis");Is(InputDevices.Meant(InputDevices.X52ProThrottle,desk.All.Placed,"Neg_?SLIDERAxis")!.Id,"SLIDER");var all=new HotasMemory{Placed=desk.All.Placed}.With(desk.Stored);all=all.With(new PlacedInput(proId,"Joy_VAxis","SLIDER"));Is(string.Join(' ',MapEditor.Settle(turn,all.Draft("Pilot"),proId,new(pro,0),all.Placed).Changes.Select(x=>x.After.Key)),"Neg_Joy_VAxis Joy_VAxis");
            // One word is enough when only Elite's list names the controller, and not when another controller has no name at all.
            var alone=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(proId).Device,null,"?D",[]))]};Is(Say(Map(Pair(fire),Pair(scoop)),alone),$"SignalUnknown {fire}.Primary*");var unlisted=Ready(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(fire)+Pair(scoop)+Pair(gear,On(pro,"Joy_20",0))))));
            Is(Joins_(unlisted,alone),SetupProblem.SignalUnknown);var mixed=alone with{Changes=[..alone.Changes,new(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[]))]};Is(Joins_(unlisted,mixed),SetupProblem.DevicePlanned);Is(Say(unlisted,mixed),$"DevicePlanned {scoop}.Primary*; SignalUnknown {fire}.Primary*");
            // A chord of a control and a number that turns out to be that control's: it waits, and the old number is not written for it.
            var odd=new HotasMemory().With(new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[new(DeviceKey.Planned(stickId).Device,null,"Joy_50")]))]}).With(new PlacedInput(stickId,"Joy_50","TRIGGER"));Is(odd.Draft("Pilot").Changes[0].After.Key,"?TRIGGER");True(MapCheck.Check(Map(Pair(fire)),MapEditor.Settle(Map(Pair(fire)),odd.Draft("Pilot"),stickId,new(x56,null),odd.Placed),[]).Any(x=>x.StopsCopy));
            // A signal that belongs to no control is one all the same, and a control this version does not have is none.
            Is(InputDevices.Meant(InputDevices.X52ProThrottle,[],"Joy_77"),null);Is(InputDevices.Meant(InputDevices.X52ProThrottle,[],"?NOPE"),null);Is(InputDevices.Meant(InputDevices.X52ProThrottle,[new(proId,"Joy_7","E")],"Joy_8"),null);Throws<ArgumentException>(()=>desk.Store.SaveHotas(desk.All with{Setups=[desk.All.Setup("Pilot") with{Draft=new(){Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(proId).Device,null,"?NOPE",[]))]}}]}));
        });
        test("HOTAS meant: carried changes count as done only on the controller they are for",()=>
        {
            // Cargo scoop is planned for the trigger, and the trigger was taken from heat for it, once by the fix and once by hand.
            foreach(var byFix in new[]{true,false})
            {
                var old=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(x56,"Joy_6",0)),Pair(fire));var bare=Map(Pair(scoop),Pair(heat),Pair(gear),Pair(fire));var planned=Done(MapEditor.Assign(bare,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),scoop));
                var shown=MapEditor.Settle(old,planned,stickId,new(x56,0),[]);var clash=MapCheck.Check(old,shown,[]).Single(x=>x.Kind==FindingKind.Clash);var made=byFix?Done(MapCheck.Apply(old,shown,clash,clash.Fixes.Single(x=>x.Kind==FixKind.ClearOther))):Done(MapEditor.Clear(old,shown,[First(heat)]));
                made=Done(MapEditor.Clear(old,made,[First(gear)]));var source=MapEditor.ToKeep(old,planned,shown,made);Is(Names(source),"planned:"+stickId);Is(source.Changes.Count,3);
                ControlMap To(params string[] body)=>Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",string.Concat(body)+Pair(gear,On(x56,"Joy_6",0))+Pair("Pause",On(x56,"Joy_9",1))))));var taken=Pair(heat,On(x56,"Joy_1",0));
                void Says(ControlMap map,DeviceKey? picked,string comes,string stays,string why)
                {
                    var (draft,left)=MapEditor.Carry(map,source,Who(map,picked==null?[]:[picked]),[]);Is(string.Join(' ',draft.Changes.Select(x=>x.Id.ActionId+(x.After.IsEmpty?"-":"+"))),comes,why+byFix);Is(Behind(left),stays,why+byFix);
                    // Whatever is picked later, heat loses the trigger only to cargo scoop, on that very stick.
                    foreach(var key in new DeviceKey[]{new(x56,0),new(x56,1)}){var copy=MapEditor.Settle(map,draft,stickId,key,[]);var xml=XDocument.Parse(Encoding.UTF8.GetString(Written_(map,copy))).Root!;string At(string action)=>string.Join(',',xml.Element(action)?.Elements().Select(Press_)??[]);if(!At(heat).Contains(x56+"#0 Joy_1"))True(At(scoop).Contains(x56+"#0 Joy_1"),why+key);}
                }
                var zero=new DeviceKey(x56,0);var one=new DeviceKey(x56,1);
                Says(To(Pair(scoop,On(x56,"Joy_1",1)),taken),zero,$"{gear}-",$"{heat}.Primary:Together {scoop}.Primary:Taken","the report's case");
                Says(To(Pair(scoop,On(x56,"Joy_1",1)),taken),null,$"{gear}-",$"{heat}.Primary:Together {scoop}.Primary:Taken","nobody knows which one is meant");
                Says(To(Pair(scoop,On(x56,"Joy_1",1)),taken),one,$"{gear}-",$"{heat}.Primary:OtherController","done on the other one, which is the one meant, so heat can keep its own");
                Says(To(Pair(scoop,On(x56,"Joy_1",0)),taken),zero,$"{heat}- {gear}-","","done on the one that is meant");
                // The other slot of the action.
                Says(To(Pair(scoop,none,On(x56,"Joy_1",1)),taken),zero,$"{heat}- {gear}- {scoop}+","","another stick in the other slot is no reason to leave it out");Says(To(Pair(scoop,none,On(x56,"Joy_1",0)),taken),zero,$"{heat}- {gear}-","","the same stick there is");
                Says(To(Pair(scoop,none,On(x56,"Joy_1",1)),taken),null,$"{gear}- {scoop}+",$"{heat}.Primary:OtherController","open");Says(To(Pair(scoop),taken),one,$"{gear}- {scoop}+",$"{heat}.Primary:OtherController","nothing wants what heat has");Says(To(Pair(scoop),taken),zero,$"{heat}- {gear}- {scoop}+","","all of it");
                // The same with a number the pilot found, which the preset has on another control.
                var placed=new PlacedInput[]{new(stickId,"Joy_50","TRIGGER")};var moved=new HotasMemory().With(source).With(placed[0]).Draft("Pilot");var (most,rest)=MapEditor.Carry(To(Pair(scoop,On(x56,"Joy_50",0)),taken),moved,Who(To(Pair(scoop),taken),zero),placed);Is(string.Join(' ',most.Changes.Select(x=>x.Id.ActionId)),byFix?gear:$"{heat} {gear}");Is(Behind(rest),byFix?$"{heat}.Primary:OtherController":"");
            }
            // A draft from before the signal was found says the same.
            var early=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"?TRIGGER",[]))]};var known=Map(Pair(scoop,On(x56,"Joy_50",0)));Is(MapEditor.Carry(known,early,Who(known),[new(stickId,"Joy_50","TRIGGER")]).Left.Count,0);Is(Behind(MapEditor.Carry(known,early,Who(known),[]).Left),$"{scoop}.Primary:Taken");
            // Chords with both parts of an X52. The modifier sits on the other one.
            var chord=Map(Pair(scoop),Chorded(heat,On(pro,"Joy_1",0),On(pro,"Joy_7",0)));BindingKey Plan_(string token)=>new(DeviceKey.Planned(proId).Device,null,token);var wish=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(Plan_("Joy_1").Device,null,"Joy_1",[Plan_("Joy_7")])),new(First(heat),chord.Action(heat)!.Primary!,BindingSlot.Empty)]};
            foreach(var held in new[]{0,1})foreach(var main in new[]{0,1}){var map=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Chorded(scoop,On(pro,"Joy_1",main),On(pro,"Joy_7",held))+Chorded(heat,On(pro,"Joy_1",0),On(pro,"Joy_7",0))))));var (draft,left)=MapEditor.Carry(map,wish,Who(map,new DeviceKey(pro,0)),[]);var all=held+main==0;Is(draft.Changes.Count,all?1:0);Is(Behind(left),all?"":$"{heat}.Primary:Together {scoop}.Primary:Taken",$"{held} {main}");}
        });
        test("HOTAS meant: each controller that is missing in a slot has its own finding and its own fix",()=>
        {
            // The report's chord: two models, each under another number.
            var map=Map(Pair(scoop),Pair(heat,On(pro,"Joy_9",1)),Pair(fire,On(x52,"Joy_9",3)),Pair(gear));BindingSlot Chord(DeviceKey main,string token,params BindingKey[] with)=>new(main.Device,main.Index,token,with);
            var both=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,Chord(new(x52,2),"Joy_1",new BindingKey(pro,0,"Joy_7"))),new(First(gear),BindingSlot.Empty,Chord(new(pro,0),"Joy_8",new BindingKey(pad,null,"Joy_5")))]};
            Finding[] Away(ControlMap on,MapDraft x)=>[..MapCheck.Check(on,x,[]).Where(y=>y.Kind==FindingKind.DeviceElsewhere)];var said=Away(map,both);Is(Named_(said),$"DeviceElsewhere {oldId}#2; DeviceElsewhere {proId}#0 held");True(said.All(x=>x.Fixes.Single() is var y&&y.Device==x.Device&&y.Goal==new DeviceKey(x.Device!.Device,x.Device.Index==0?1:3)));
            foreach(var order in new[]{0,1})
            {
                var first=said[order];var after=Done(MapCheck.Apply(map,both,first,first.Fixes[0]));foreach(var (x,y) in both.Changes.Zip(after.Changes))foreach(var (a,b) in MapEditor.Keys(x).Zip(MapEditor.Keys(y)))Is(b,a.Device==first.Device!.Device?a with{DeviceIndex=first.Fixes[0].Goal!.Index}:a);
                var rest=Away(map,after).Single();Is(rest.Device,said[1-order].Device);Is(MapCheck.Apply(map,after,first,first.Fixes[0]).Problem,EditProblem.NothingToMove,"once");after=Done(MapCheck.Apply(map,after,rest,rest.Fixes[0]));Is(Away(map,after).Length,0);Is(Names(after),$"{x52}#3 {pro}#1 {pad}");
                Is(Press_(XDocument.Parse(Encoding.UTF8.GetString(Written_(map,after))).Root!.Element(scoop)!.Element("Primary")!),$"{pro}#1 Joy_7+{x52}#3 Joy_1");
                // A fix for one controller does not do the other one, and none does without its name.
                foreach(var wrong in new[]{said[1-order].Fixes[0],new Fix(FixKind.UseNamed,First(scoop)),first.Fixes[0] with{Goal=new(pro,7)}})Is(MapCheck.Apply(map,both,first,wrong).Problem,EditProblem.NothingToMove);
            }
            // A stick button with a throttle button held, under two numbers of one model. One is there under each, so nobody can say which is which.
            BindingSlot Two(int main,int held)=>Chord(new(pro,main),"Joy_1",new BindingKey(pro,held,"Joy_7"));MapDraft One(BindingSlot x)=>new(){Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,x)]};var single=Map(Pair(scoop),Pair(heat,On(pro,"Joy_9",1)),Pair(gear));
            Is(Named_(Away(single,One(Two(1,0)))),$"DeviceElsewhere {proId}#0 held","the input itself is there");Is(Named_(Away(single,One(Two(0,1)))),$"DeviceElsewhere {proId}#0");Is(Named_(Away(single,One(Two(0,2)))),$"DeviceElsewhere {proId}#0; DeviceElsewhere {proId}#2 held");
            var half=One(Two(0,2));var held=Away(single,half).Single(x=>x.IsModifier);half=Done(MapCheck.Apply(single,half,held,held.Fixes[0]));Is(half.Changes[0].After,Two(0,1));var left=Away(single,half).Single();Is(Done(MapCheck.Apply(single,half,left,left.Fixes[0])).Changes[0].After,Two(1,1));
            var many=Map(Pair(scoop),Pair(heat,On(pro,"Joy_9",1),On(pro,"Joy_9",3)));True(Away(many,One(Two(0,2))) is{Length:2} open&&open.All(x=>x.Fixes.Count==0),"two to choose from");Is(MapCheck.Apply(many,One(Two(0,2)),Away(many,One(Two(0,2)))[0],new(FixKind.UseNamed,First(scoop)){Device=new(pro,0),Goal=new(pro,1)}).Problem,EditProblem.NothingToMove);
            // Both would become one button: then the finding would still be there, so there is no fix.
            var same=One(Chord(new(pro,0),"Joy_1",new BindingKey(pro,1,"Joy_1")));var stuck=Away(single,same).Single();Is(stuck.Fixes.Count,0);var two=same with{Changes=[..same.Changes,new(First(gear),BindingSlot.Empty,Chord(new(pro,0),"Joy_8"))]};Is(Away(single,two).Single().Fixes.Count,0,"half of it is no answer either");Is(MapCheck.Apply(single,two,Away(single,two).Single(),new(FixKind.UseNamed,First(gear)){Device=new(pro,0),Goal=new(pro,1)}).Problem,EditProblem.NothingToMove);Is(MapCheck.Apply(single,same,stuck,new(FixKind.UseNamed,First(scoop)){Device=new(pro,0),Goal=new(pro,1)}).Problem,EditProblem.NothingToMove);
            // The other kinds name theirs as well: two planned models, and a name Elite does not know.
            var plans=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,Chord(DeviceKey.Planned(stickId),"Joy_1",new BindingKey(DeviceKey.Planned(proId).Device,null,"Joy_7"))),new(First(gear),BindingSlot.Empty,Chord(new(pad,null),"Joy_5"))]};Is(Named_(MapCheck.Check(Map(Pair(scoop),Pair(gear)),plans,[])),$"DeviceNotListed {pad}; DevicePlanned {proId} held; DevicePlanned {stickId}");
        });
        test("HOTAS meant: a fix that takes a planned control to another slot takes its plan along",()=>
        {
            // The second slot had a key that the panel presses, and the plan replaced it before the stick was there.
            foreach(var chord in new[]{false,true})foreach(var (model,name,control,token) in new[]{(stickId,x56,"TRIGGER","Joy_1"),(proId,pro,"S.TRIGGER","Joy_1"),(proId,pro,"D","Joy_7")})
            {
                ControlMap At(string more)=>Map(Pair(vision,none,Keyboard("Key_N")),Pair(fire),Pair(scoop),more);var now=At("");var there=At(Pair(gear,On(name,"Joy_8",0)));var root=Folder();var page=new Page(root,()=>now);var panel=Cowl(vision,"Key_N");
                if(chord)page.Keep(new(){Preset="Pilot",Changes=[new(Second(vision),now.Action(vision)!.Secondary!,new(DeviceKey.Planned(model).Device,null,token,[new(DeviceKey.Planned(proId).Device,null,"Joy_31")]))]});else page.Put(model,control,vision,SlotKind.Secondary);
                now=there;var stored=page.Stored;var loss=page.Said(panel).Single(x=>x.Kind==FindingKind.PanelLoses);page.Do(x=>MapCheck.Apply(now,x,loss,loss.Fixes.Single(y=>y.Kind==FixKind.UseOtherSlot)));var kept=page.Stored;
                string plan="planned:"+model;Is(kept.Changes.Single().Id,First(vision));Is(Names(kept),chord&&model!=proId?$"planned:{proId} {plan}":plan);Is(page.Said(panel).Count(x=>x.Kind==FindingKind.PanelLoses),0);
                // Back, forward, kept as a version, started again, and then the number turns out to be another one.
                page.Store.SaveHotas(page.All.With(stored));page.Store.SaveHotas(page.All.With(kept));page.Store.KeepVersion(page.All,page.Id,"v",VersionOrigin.Saved);page=new(root,()=>now);page.Place(model,"Joy_50",control);
                foreach(var _ in new[]{1,2}){if(!chord||model==proId)Is(page.Copy(vision),(chord?$"{pro}#0 Joy_31+":"")+name+"#0 Joy_50");else Is(page.Stored.Changes.Single().After.Key,"Joy_50");if(!chord||model==proId)Is(page.Copy(vision,"Secondary"),"Keyboard Key_N");page.Store.SaveHotas(page.All.With(new MapDraft{Preset="Pilot"}));page.Store.RestoreVersion(page.All,page.Id,1);}
            }
            // A swap of two planned controls, and a move of one into another action. What the pilot picks anew is a signal.
            var map=Map(Pair(fire),Pair(scoop),Pair(heat),Pair(gear,On(x56,"Joy_8",0)),AxisOf(yaw),AxisOf(throttle));var desk=new Page(Folder(),()=>map);desk.Keep(new(){Preset="Pilot",Changes=[..new[]{(First(fire),"Joy_1"),(First(scoop),"Joy_2"),(AxisSlot(yaw),"Joy_RZAxis"),(First(heat),"Pos_Joy_XAxis")}.Select(x=>new SlotChange(x.Item1,BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,x.Item2,[])))]});
            string Said()=>string.Join(' ',desk.Stored.Changes.Select(x=>x.Id.ActionId+":"+(x.After.Main.IsPlanned?"":"real ")+x.After.Key));desk.Do(x=>MapEditor.Move(map,x,In(x56,"Joy_1",0),In(x56,"Joy_2",0),null,true));Is(Said(),$"{heat}:Pos_Joy_XAxis {fire}:Joy_2 {scoop}:Joy_1 {yaw}:Joy_RZAxis");
            desk.Do(x=>MapEditor.Move(map,x,In(x56,"Joy_XAxis",0),In(x56,"Joy_RZAxis",0),null,true));Is(Said(),$"{heat}:Pos_Joy_RZAxis {fire}:Joy_2 {scoop}:Joy_1 {yaw}:Joy_XAxis","an axis and a direction of it");
            desk.Do(x=>MapEditor.Assign(map,Done(MapEditor.Clear(map,x,[First(fire)])),In(x56,"Joy_2",0),fire,SlotKind.Secondary));Is(Said(),$"{heat}:Pos_Joy_RZAxis {fire}:Joy_2 {scoop}:Joy_1 {yaw}:Joy_XAxis");Is(desk.Stored.Changes.Single(x=>x.Id.ActionId==fire).Id,Second(fire));
            desk.Do(x=>MapEditor.Assign(map,x,In(x56,"Joy_3",0),fire,SlotKind.Primary));desk.Do(x=>MapEditor.Move(map,x,In(x56,"Joy_1",0),In(x56,"Joy_4",0)));Is(Said(),$"{heat}:Pos_Joy_RZAxis {fire}:real Joy_3 {fire}:Joy_2 {scoop}:real Joy_4 {yaw}:Joy_XAxis");
            // A second use of a planned control is a choice of its own, and so is what the preset had already.
            desk.Do(x=>MapEditor.Assign(map,x,In(x56,"Joy_2",0),scoop,SlotKind.Secondary));Is(desk.Stored.Changes.Single(x=>x.Id==Second(scoop)).After.Main,new BindingKey(x56,0,"Joy_2"));
            var old=Map(Pair(fire),Chorded(toggle,On(x56,"Joy_1",0),On(pad,"Joy_5")));var mine=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[]))]};var page_=Settled(old,mine,stickId);var edited=Done(MapEditor.Move(old,Done(MapEditor.Revert(old,page_,[First(fire)])),In(pad,"Joy_5"),In(pad,"Joy_6")));Is(MapEditor.ToKeep(old,mine,page_,edited),edited);
            // A controller that the preset names without a number is no plan. One that only the list names is.
            var bare=Map(Pair(fire),Pair(gear,On(x56,"Joy_8")));var real=Done(MapEditor.Assign(bare,blank with{Preset="Pilot"},In(x56,"Joy_1"),fire));Is(MapEditor.ToKeep(bare,blank,blank,real),real);Is(Names(MapEditor.ToKeep(Map(Pair(fire)),blank,blank,real)),"planned:"+stickId);
        });
        test("HOTAS meant: room that a fix made for a control is given back when the control needs it no longer",()=>
        {
            foreach(var swap in new[]{false,true})foreach(var end in new[]{"another stick","another number","another control","taken back","nothing"})
            {
                var two=Map(Pair(scoop,Keyboard("Key_C")),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(x56,"Joy_8",1)),Pair(fire));var now=Map(Pair(scoop,Keyboard("Key_C")),Pair(heat),Pair(gear),Pair(fire));var root=Folder();var page=new Page(root,()=>now);page.Put(stickId,"TRIGGER",scoop,SlotKind.Primary);now=two;page.Pick(new(x56,0));
                var clash=page.Said().Single(x=>x.Kind==FindingKind.Clash);page.Do(x=>MapCheck.Apply(now,x,clash,clash.Fixes.Single(y=>y.Kind==(swap?FixKind.Swap:FixKind.ClearOther))));var room=swap?"Keyboard Key_C":"";page=new(root,()=>now);Is(page.Copy(heat),room);Is(page.Copy(scoop),x56+"#0 Joy_1");Is(page.Stored.Changes.Single(x=>x.Id.ActionId==heat).For,scoop);
                var here=x56+"#0 Joy_1";switch(end)
                {
                    case "another stick":page.Pick(new(x56,1));Is(page.Copy(scoop),x56+"#1 Joy_1");Is(page.Copy(heat),here,"it stands on the other stick");page.Pick(new(x56,0));Is(page.Copy(heat),room,"and back");break;
                    case "another number":page.Place(stickId,"Joy_50","TRIGGER");Is(page.Copy(scoop),x56+"#0 Joy_50");Is(page.Copy(heat),here);page.Place(stickId,"Joy_1","TRIGGER");Is(page.Copy(heat),room);page.Place(stickId,"Joy_50","TRIGGER");page.Do(x=>MapEditor.Assign(now,x,In(x56,"Joy_1",0),scoop,SlotKind.Primary));Is(page.Stored.Changes.Count,1,"a new choice asks again");break;
                    case "another control":var edit=page.Do(x=>MapEditor.Move(now,x,In(x56,"Joy_1",0),In(x56,"Joy_2",0),[First(scoop)]));Is(string.Join(' ',edit.Steps.Select(x=>x.Id.ActionId)),$"{heat} {scoop}","the step says both");Is(page.Copy(heat),here);Is(page.Stored.Changes.Count,1);break;
                    case "taken back":var back=page.Do(x=>MapEditor.Revert(now,x,[First(scoop)]));Is(string.Join(' ',back.Steps.Select(x=>x.Id.ActionId)),$"{heat} {scoop}");Is(page.Stored.Changes.Count,0);break;
                    default:page.Do(x=>MapEditor.Assign(now,x,In(x56,"Joy_3",0),fire));Is(page.Copy(heat),room);Is(page.Stored.Changes.Count,3);break;
                }
            }
            // Whoever reads a draft leaves that room out, not only the page.
            var two_=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(x56,"Joy_8",1)));var raw=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(x56,1,"Joy_1",[])),new SlotChange(First(heat),new(x56,0,"Joy_1",[]),BindingSlot.Empty){For=scoop}]};Is(Held(two_,raw,First(heat)),x56+"#0 Joy_1");Is(MapEditor.Open(two_,raw).Changes.Count,1);Is(Press_(XDocument.Parse(Encoding.UTF8.GetString(Written_(two_,raw))).Root!.Element(heat)!.Element("Primary")!),x56+"#0 Joy_1");
            // What the pilot empties by hand stays empty, and a copy says nothing of the reason.
            var map=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)));var own=Done(MapEditor.Clear(map,Done(MapEditor.Assign(map,new(){Preset="Pilot"},In(x56,"Joy_1",0),scoop)),[First(heat)]));Is(Done(MapEditor.Revert(map,own,[First(scoop)])).Changes.Single().Id,First(heat));
        });
        test("HOTAS meant: neither writer writes a control without a signal, nor empties a slot whose reason has left the copy",()=>
        {
            WindowsOnly();string Body(string scoops)=>Pair(scoop,scoops)+Pair(heat,On(x56,"Joy_1",0))+Pair(gear,On(x56,"Joy_8",0))+Pair(vision)+Pair(fire);var hangar=Joined(Body(none),("COWL",Key(vision,"Key_F5")));var bare=Map(Pair(scoop),Pair(vision));
            BindingSlot Lost(params BindingKey[] held)=>new(DeviceKey.Planned(stickId).Device,null,"?TRIGGER",held);BindingKey Held()=>new(DeviceKey.Planned(stickId).Device,null,"?TRIGGER");
            foreach(var slot in new[]{Lost(),new BindingSlot(x56,0,"Joy_2",[Held()])})
            {
                var wish=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,slot)]};var plan=Joins(hangar,wish);Is(plan.Problem,SetupProblem.SignalUnknown);var all=hangar.Everything;foreach(var problem in new[]{SetupProblem.SignalUnknown,SetupProblem.None})Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=problem,Findings=[]})),SetupProblem.SignalUnknown);Is(hangar.Everything,all);
                Throws<InvalidDataException>(()=>PresetText.Rewrite(File.ReadAllBytes(hangar.At("Pilot.4.2.binds")),"X",new Dictionary<string,BindingSlot>{[fire]=slot}));
            }
            // The trigger goes from heat to cargo scoop, and the panel's own writes keep both.
            var draft=MapEditor.Settle(MapOf(hangar),Done(MapEditor.Assign(bare,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),scoop)),stickId,new(x56,0),[]);var clash=MapCheck.Check(MapOf(hangar),draft,[]).Single(x=>x.Kind==FindingKind.Clash);draft=Done(MapCheck.Apply(MapOf(hangar),draft,clash,clash.Fixes.Single(x=>x.Kind==FixKind.ClearOther)));Put(hangar,draft);
            string Both(){var text=hangar.Text("Panel.4.2.binds");return Raw(text,scoop,"Primary")+", "+Raw(text,heat,"Primary");}Is(Both(),x56+"0 Joy_1, {NoDevice} ");hangar.Write();Is(Both(),x56+"0 Joy_1, {NoDevice} ");
            // Elite gives cargo scoop a key. Its change no longer fits and leaves, and so does the room that was made for it.
            hangar.Put("Pilot.4.2.binds",Preset("Pilot",Body(Keyboard("Key_C"))));hangar.Write();Is(Both(),$"Keyboard Key_C, {x56}0 Joy_1");Is(hangar.Setup.Last()!.MapChanges.Count,0);
        });
    }
    static SetupProblem Joins_(ControlMap map,MapDraft draft){var hangar=new Hangar("x");hangar.Game=Path.GetDirectoryName(Path.GetDirectoryName(map.File))!;File.WriteAllText(hangar.At("Pilot.4.2.binds"),File.ReadAllText(map.File));return hangar.Setup.PlanMap(MapOf(hangar),draft,[],"Panel").Problem;}
}
