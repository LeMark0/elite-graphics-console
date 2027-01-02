using System.Globalization;
using System.Windows;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>Undo, redo and versions of a stick and throttle setup. A step is everything one Keep changed, so a whole stick moves back at once.</summary>
public partial class HotasView
{
    readonly Dictionary<string,EditHistory<MapDraft>> setupSteps=[];
    EditHistory<MapDraft> SetupSteps=>setupSteps.TryGetValue(link.Setup(map).Id,out var steps)?steps:setupSteps[link.Setup(map).Id]=new();
    /// <summary>The one way a kept change gets in, apart from a step back or forward.</summary>
    void Change(string title,MapDraft next)=>Change(title,()=>link.Keep(map,kept,next));
    void Change(string title,Func<MapDraft> keep){var before=link.Stored(map);kept=keep();Ours();SetupSteps.Did(title,before,link.Stored(map));}
    /// <summary>The steps were made under these placed signals. When the pilot says where one belongs, here or in another window, the plans in them stay with their controls.</summary>
    IReadOnlyList<PlacedInput> places=[];
    void FollowPlaces(){var (was,now)=(places,link.Placed);if(now.Equals(was))return;places=now;foreach(var steps in setupSteps.Values)steps.Map(x=>InputDevices.Reseat(x,was,now));}
    /// <summary>What was kept here can have given the setup its ID.</summary>
    void Ours()=>answered[map.PresetName]=link.Setup(map).Id;
    string StepName(InputDraft draft)=>draft.Task switch
    {
        InputTask.Move when IsSwap(draft)=>$"Move {(draft.Pairs.Count==1?"1 control":$"{draft.Pairs.Count} controls")} to the X56 stick",
        InputTask.Move=>$"Move {Says(draft.Pairs[0].From)} to {Says(draft.Pairs[0].To)}",
        InputTask.Clear=>$"Take {TitleOf(draft.Slots[0].ActionId)} off {Says(draft.Spot)}",
        _=>$"{TitleOf(draft.ActionId!)} on {Says(draft.Spot)}"
    };
    void RenderSteps()=>SetupTools.Show(SetupSteps.CanUndo(link.Stored(map)),SetupSteps.CanRedo(link.Stored(map)));

    internal bool Step(bool back)
    {
        if(map.State!=ReadState.Ready)return false;
        var steps=SetupSteps;var stored=link.Stored(map);if((back?steps.CanUndo(stored):steps.CanRedo(stored)) is not {} title)return true;
        Try(()=>
        {
            // Saved first: when that fails, the steps stand where they stood.
            var was=kept;var next=link.KeepStored(map,back?steps.Undo!.Before:steps.Redo!.After);_=back?steps.StepBack(stored):steps.StepForward(stored);kept=next;
            var spots=VersionDiff.Between(was,kept).SelectMany(x=>new[]{x.After,x.Before}).Where(x=>!x.IsEmpty&&Known(x.Device)!=null).Select(x=>SpotOf(new InputRef(new(x.Device,x.DeviceIndex),x.Key))).ToArray();
            if(!reviewing&&pick==null&&spots.Length>0&&!spots.Any(IsHere)){Turn(spots[0]);at=null;opened=others=false;}
            Recall();if(reviewing||CanUndo)MakePlan();Render();host.Changed();Changed?.Invoke();Tell((back?"Undone: ":"Done again: ")+title+". Elite’s files are as they were.");
        });
        return true;
    }

    internal IReadOnlyList<HotasSetup> Setups=>map.State==ReadState.Ready?link.Setups(map):[];
    /// <summary>A version file of a setup, not of a panel profile.</summary>
    internal bool Owns(string file)=>link.Owns(file);
    internal string SetupId=>link.Setup(map).Id;
    internal static string NameOf(HotasSetup setup)=>setup.Name.Length>0?setup.Name:"First setup";
    internal void UseSetup(string id)=>Try(()=>{link.UseSetup(id);Fresh();});
    internal void RemoveSetup()=>Try(()=>
    {
        var setup=link.Setup(map);if(!host.Confirm("Remove this setup",$"Remove {NameOf(setup)}? It leaves with its versions, and History brings it back under Removed. Elite’s files stay as they are.","Remove setup"))return;
        link.RemoveSetup(setup.Id);Fresh();Tell($"{NameOf(setup)} is removed. History brings it back under Removed.");
    });
    /// <summary>Another draft is there now, so open questions about the one before go.</summary>
    void Fresh(string why=OtherSetup){var some=open.Values.Any(IsAnswer);answers.Remove(map.PresetName);answered.Remove(map.PresetName);pick=null;at=null;apart=null;choosing=false;opened=false;StopPressing();Again();ended=some?why:"";if(some)host.Say(ended);}
    /// <summary>The list of setups changed, and the one on the page did not.</summary>
    void Again(){Read();host.Changed();Changed?.Invoke();}
    void OpenHistory()=>Try(()=>HistoryWindow.Open(this,new SetupVersions(this)));

    sealed class SetupVersions(HotasView view) : IHistorySource
    {
        const string now="now";IReadOnlyList<HotasVersion> versions=[];
        /// <summary>The setup this window was opened for. Another copy of the console may have switched to a different one.</summary>
        readonly string opened=view.SetupId;
        HotasSetup Setup=>view.link.Setup(view.map);
        MapDraft Of(string id)=>id==now?Now:versions.First(x=>CockpitView.RowId(x.Info)==id).Draft;
        MapDraft Now=>view.link.Stored(view.map);
        HotasVersion? Last=>versions.FirstOrDefault(x=>!x.Info.Unproven);

        public string Kind=>"setup";
        public string Name=>view.SetupId!=opened?"":view.map.PresetName+(view.Setups.Count>1||Setup.Name.Length>0?" / "+NameOf(Setup):"");
        public string About=>"Changes are kept as you make them. A version is made when you keep one here, and when a copy for Elite is written.";
        public string Damaged=>view.link.DamagedVersions switch{0=>"",1=>"1 saved version could not be read. It was left as it is.",var n=>$"{n} saved versions could not be read. They were left as they are."};
        public IReadOnlyList<HistoryEntry> Entries()
        {
            versions=view.link.Versions(Setup.Id);var rows=new List<HistoryEntry>();
            if(Last==null?Now.Changes.Count>0:!Same(Last.Draft,Now))rows.Add(new(now,"Now",null,"Not kept as a version",()=>Last==null?Count(Now):HistoryText.Summary(Between(Last.Draft,Now))));
            for(var i=0;i<versions.Count;i++)
            {
                var mine=versions[i];var before=versions.Skip(i+1).FirstOrDefault(x=>!x.Info.Unproven);
                rows.Add(new(CockpitView.RowId(mine.Info),CockpitView.Short(mine.Info),mine.Info.At,string.Join("  ·  ",new[]{mine.Info.Name,CockpitView.Origin(mine.Info)}.Where(x=>x.Length>0)),()=>before==null?Count(mine.Draft):HistoryText.Summary(Between(before.Draft,mine.Draft)),mine.Info.Unproven?CockpitView.CutOff:""));
            }
            return rows;
        }
        /// <summary>When another copy of the console was faster, the page behind this window has to show its state as well.</summary>
        void Write(Action act){try{act();}catch{view.Again();throw;}}
        static string Count(MapDraft draft)=>draft.Changes.Count switch{0=>"As the preset is",1=>"1 change to the preset",var n=>$"{n} changes to the preset"};
        public IReadOnlyList<HistoryChange> Between(HistoryEntry before,HistoryEntry after)=>Between(Of(before.Id),Of(after.Id));
        /// <summary>A plan for a control and the same change on its number look alike today, but the plan follows the control later. So what is stored decides.</summary>
        static bool Same(MapDraft a,MapDraft b)=>a.Changes.Equals(b.Changes);
        HistoryChange[] Between(MapDraft before,MapDraft after)
        {
            var seen=VersionDiff.Between(view.link.Shown(view.map,before),view.link.Shown(view.map,after)).ToDictionary(x=>x.Id);
            // The same press today, but one of them follows its control to another number and the other does not.
            string Meant(BindingSlot slot)=>view.Says(slot)+(slot.Modifiers.Select(x=>x.Device).Append(slot.Device).Any(x=>new DeviceKey(x,null).IsPlanned)?", wherever this control is":", this number for good");
            // The same slots, but in one of them the change only makes room for another action.
            (string Action,SlotKind? Slot)? For(MapDraft draft,SlotId id)=>draft.Changes.FirstOrDefault(x=>x.Id==id) is {For:{} action} change?(action,change.ForSlot):null;
            string Room(MapDraft draft,SlotChange x)=>view.Says(x.After)+(For(draft,x.Id) is {} other?$", while {view.TitleOf(other.Action)} needs the control{(other.Slot is SlotKind.Primary or SlotKind.Secondary?" in its "+InputWords.Slot(other.Slot.Value).ToLowerInvariant()+" slot":"")}":", in any case");
            var room=after.Changes.Where(x=>!seen.ContainsKey(x.Id)&&before.Changes.FirstOrDefault(y=>y.Id==x.Id) is {} y&&y.After.Equals(x.After)&&(y.For,y.ForSlot)!=(x.For,x.ForSlot)).Select(x=>new HistoryChange(view.TitleOf(x.Id.ActionId),view.Where(x.Id),Room(before,x),Room(after,x)));
            return [..room,..seen.Values.Concat(VersionDiff.Between(before,after).Where(x=>!seen.ContainsKey(x.Id))).OrderBy(x=>view.TitleOf(x.Id.ActionId),StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id.Slot)
                .Select(x=>seen.ContainsKey(x.Id)?new HistoryChange(view.TitleOf(x.Id.ActionId),view.Where(x.Id),view.Says(x.Before),view.Says(x.After)):new(view.TitleOf(x.Id.ActionId),view.Where(x.Id),Meant(x.Before),Meant(x.After)))];
        }
        public string? CannotRestore(HistoryEntry entry)=>entry.Id==now?"":Same(Of(entry.Id),Now)?"This is what you have now.":null;
        public bool Restore(HistoryEntry entry)
        {
            var before=Now;var (number,unproven)=CockpitView.Version(entry);Write(()=>view.link.RestoreVersion(Setup.Id,number,unproven));view.Fresh("Another version is on the page now, so the open answers are closed.");view.SetupSteps.Did("Restore "+entry.Title,before,Now);view.Render();
            view.Tell($"{entry.Title} is restored. Elite’s files are as they were.");return true;
        }
        public bool Copy(HistoryEntry entry)
        {
            if(view.host.Prompt("Copy to a new setup","Setup name",$"{NameOf(Setup)} {entry.Title}") is not {} name)return false;
            var (number,unproven)=CockpitView.Version(entry);Write(()=>view.link.ForkVersion(Setup.Id,number,name.Trim(),unproven));view.Fresh();view.Tell($"{name.Trim()} is a setup of its own, with its own history. You are editing it now.");return true;
        }
        public (string,Func<bool>)? Extra(HistoryEntry entry)=>entry.Id!=now?null:("Keep as a version…",()=>
        {
            if(view.host.Prompt("Keep as a version","Version name","Kept on "+DateTime.Now.ToString("d MMM yyyy",CultureInfo.InvariantCulture)) is not {} name)return false;
            Write(()=>view.link.KeepVersion(view.map,name.Trim(),VersionOrigin.Saved));view.Ours();view.Render();view.Tell($"{name.Trim()} is kept as a version.");return true;
        });
        /// <summary>The store lists only what it could read.</summary>
        public bool CanRead(HistoryEntry entry)=>true;
        public IReadOnlyList<RemovedEntry> Removed()=>view.link.Removed(view.map).Select(x=>new RemovedEntry(x.Id,NameOf(x),Count(x.Draft)+"  ·  "+(view.link.Versions(x.Id).Count is var n&&n==1?"1 version":n+" versions"))).ToArray();
        public bool BringBack(RemovedEntry entry){Write(()=>view.link.BringBackSetup(entry.Id));view.ended="";view.Again();view.Tell($"{entry.Name} is back with its versions. Choose it under Setup to edit it.");return true;}
    }
}
