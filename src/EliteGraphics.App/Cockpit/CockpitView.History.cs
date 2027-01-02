using System.Windows;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>Undo, redo and versions of panel profiles. A step is what all switches of one profile would do, saved or not.</summary>
public partial class CockpitView
{
    static readonly IEqualityComparer<Assignment?[]> samePlan=EqualityComparer<Assignment?[]>.Create((a,b)=>ReferenceEquals(a,b)||a!=null&&b!=null&&a.SequenceEqual(b),x=>x.Length);
    readonly Dictionary<string,EditHistory<Assignment?[]>> panelSteps=[];
    /// <summary>What was saved when the steps of a profile were made. A step turns a whole state into unsaved changes, and those mean something else once other values are saved under them.</summary>
    readonly Dictionary<string,CockpitProfile> ground=[];
    static bool SameGround(CockpitProfile a,CockpitProfile b)=>a.Revision==b.Revision&&a.Assignments.Equals(b.Assignments);
    /// <summary>For every way a profile is read again, also after a save that came too late. Own saves set their ground first.</summary>
    void EndOldSteps(){foreach(var now in profiles){if(ground.TryGetValue(now.Id,out var was)&&!SameGround(was,now)&&panelSteps.TryGetValue(now.Id,out var steps))steps.Clear();ground[now.Id]=now;}}
    /// <summary>What was on screen last. Null while the next drawing shows something the pilot did not change here.</summary>
    (string Profile,Assignment?[] Plan)? seen;
    /// <summary>Set by Back and Reset for the next drawing.</summary>
    bool gaveUp;
    EditHistory<Assignment?[]> PanelSteps=>panelSteps.TryGetValue(profile!.Id,out var steps)?steps:panelSteps[profile.Id]=new(same:samePlan);
    Assignment?[] PlanNow=>device.Controls.Select(x=>Planned(x.Id)).ToArray();

    /// <summary>Every answer ends in a drawing, so this is the one place that notices an edit, whichever question it came from.</summary>
    void NoticeEdit()
    {
        if(profile==null){seen=null;PanelTools.Show(null,null);return;}
        var now=PlanNow;var steps=PanelSteps;
        if(seen is {} last&&last.Profile==profile.Id&&!samePlan.Equals(last.Plan,now))
        {
            // To give an answer up is to take its step back. To choose the earlier value again is an edit like any other.
            if(gaveUp&&steps.Undo is {} step&&samePlan.Equals(step.Before,now)&&samePlan.Equals(step.After,last.Plan))steps.StepBack(last.Plan);
            else steps.Did(NameOf(last.Plan,now),last.Plan,now);
        }
        gaveUp=false;seen=(profile.Id,now);PanelTools.Show(steps.CanUndo(now,samePlan),steps.CanRedo(now,samePlan));
    }
    string NameOf(Assignment?[] before,Assignment?[] after)
    {
        var changed=Enumerable.Range(0,before.Length).Where(x=>!Equals(before[x],after[x])).ToArray();string At(int x)=>CockpitWords.Name(device.Controls[x]);
        if(changed.Length==2&&changed.FirstOrDefault(x=>after[x]!=null&&changed.Any(y=>y!=x&&before[y]?.ActionId==after[x]!.ActionId),-1) is var to and >=0)return $"{Describe(after[to]!.ActionId).Title} to {At(to)}";
        if(changed.Length!=1)return $"{changed.Length} controls";
        var (was,now)=(before[changed[0]],after[changed[0]]);var control=device.Controls[changed[0]];
        return At(changed[0])+": "+(now==null?"nothing":was?.ActionId!=now.ActionId?Describe(now.ActionId).Title:was.Mode!=now.Mode?CockpitWords.Mode(control,now.Mode).ToLowerInvariant():CockpitWords.Route(now,Button(now)));
    }

    /// <summary>One step in the editor on screen. False: this page has none, so the keys are not taken.</summary>
    internal bool Step(bool back)
    {
        if(hotas!=null)return Hotas.Step(back);
        // The key box reads every key for the pilot, these two as well.
        if(profile==null||Flight.IsVisible||KeyBox.IsKeyboardFocused)return false;
        if(ChangedElsewhere()){host.Say("Another copy of this console changed this profile. It was read again, so there is nothing to take back here.");return true;}
        var now=PlanNow;var steps=PanelSteps;var title=back?steps.CanUndo(now,samePlan):steps.CanRedo(now,samePlan);
        if(title==null||(back?steps.StepBack(now):steps.StepForward(now)) is not {} next)return true;
        Plan(next);var changed=Enumerable.Range(0,now.Length).Where(x=>!Equals(now[x],next[x])).Select(x=>device.Controls[x]).ToArray();
        // The switch that can be saved comes up, and the one on screen stays if it will do.
        var show=changed.OrderBy(x=>!IsDirty(x.Id)).ThenBy(x=>x.Id!=control.Id).First();if(show.Id!=control.Id){LeaveQuestion();control=show;}
        seen=null;opened=true;Render();if(Panel.IsKeyboardFocusWithin)Panel.Keys[control.Id].Focus();host.Changed();host.Say((back?"Undone: ":"Done again: ")+title+(UnsavedHere>0?". Save to keep it.":". Nothing is unsaved."));return true;
    }
    /// <summary>Steps were made for the profile as it was read. When the store has another one, it is read again and the steps end.</summary>
    bool ChangedElsewhere()
    {
        if(profile==null||store.Profiles(device.Id).FirstOrDefault(x=>x.Id==profile.Id) is {} now&&SameGround(now,profile))return false;
        RefreshProfiles(profile.Id);return true;
    }
    int UnsavedHere=>drafts.Count(x=>x.Key.Profile==profile!.Id&&IsDirty(x.Key,x.Value));
    /// <summary>Turns a whole state into unsaved changes, or into none where it is what was saved.</summary>
    void Plan(Assignment?[] target)
    {
        var was=PlanNow;var used=drafts.Where(x=>x.Key.Profile==profile!.Id).Select(x=>x.Value.Value?.ActionId).OfType<string>().ToHashSet();
        foreach(var (item,index) in device.Controls.Select((x,i)=>(x,i)))
        {
            var want=target[index];var from=want==null||Equals(Saved(item.Id),want)?null:device.Controls.FirstOrDefault(x=>x.Id!=item.Id&&Saved(x.Id)?.ActionId==want.ActionId);
            // What this step does not touch keeps its place, an open question included.
            if(Equals(was[index],want)&&Draft(item.Id)?.TakenFrom?.Id==from?.Id)continue;
            var key=(profile!.Id,item.Id);drafts.Remove(key);
            // An action that another control gives away leaves it when this one is saved.
            var leaves=want==null&&Saved(item.Id) is {} had&&target.Any(x=>x?.ActionId==had.ActionId);if(Equals(Saved(item.Id),want)||leaves)continue;
            drafts[key]=new SwitchDraft{Step=EditStep.Keep,Origin=EditStep.Keep,Value=want,Cleared=want==null,Action=want==null?null:Describe(want.ActionId),TakenFrom=from};
        }
        foreach(var action in used.Where(x=>drafts.Values.All(y=>y.Value?.ActionId!=x)))store.Joystick.Release(action);
    }

    void OpenHistory(bool removed=false)=>Try(()=>HistoryWindow.Open(this,new PanelVersions(this),removed));
    void Removed_Click(object sender,RoutedEventArgs e)=>OpenHistory(removed:true);

    internal const string CutOff="This version was cut off while it was being saved. It may never have been the saved one.";
    /// <summary>Two versions can have one number, when one of them was cut off while saving.</summary>
    internal static string RowId(VersionInfo info)=>info.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)+(info.Unproven?"?":"");
    internal static (int Number,bool Unproven) Version(HistoryEntry entry)=>(int.Parse(entry.Id.TrimEnd('?'),System.Globalization.CultureInfo.InvariantCulture),entry.Id.EndsWith('?'));
    internal static string Short(VersionInfo info)=>$"r{info.Number:000}"+(info.Unproven?" cut off":"");
    internal static string Origin(VersionInfo info)=>info.Unproven?"Cut off while saving":info.Origin switch{VersionOrigin.Restored=>$"Restored from r{info.From:000}",VersionOrigin.Forked=>$"Copied from {info.FromName} r{info.From:000}",VersionOrigin.Written=>"Written into a copy for Elite",VersionOrigin.SetAside=>"Set aside before a restore",_=>""};
    sealed class PanelVersions(CockpitView view) : IHistorySource
    {
        const string now="now";IReadOnlyList<ProfileVersion> versions=[];
        /// <summary>The profile this window was opened for. Gone: another copy of the console removed it.</summary>
        readonly string? id=view.profile?.Id;
        CockpitProfile Current=>view.profile!;
        CockpitProfile Of(string version)=>version==now?Current with{Assignments=view.device.Controls.Zip(view.PlanNow).Where(x=>x.Second!=null).ToDictionary(x=>x.First.Id,x=>x.Second!)}:versions.First(x=>RowId(x.Info)==version).Profile;

        public string Kind=>"profile";
        public string Name=>view.profile is {} open&&open.Id==id?open.Name:"";
        public string About=>"Every save of this profile. The switches use the applied one, also while you look at others here.";
        public string Damaged=>view.store.Unreadable.Count(x=>InHistory(x)&&!view.Hotas.Owns(x)) switch{0=>"",1=>"1 saved file could not be read. It was left as it is.",var n=>$"{n} saved files could not be read. They were left as they are."};
        public IReadOnlyList<HistoryEntry> Entries()
        {
            versions=view.store.Versions(Current.Id);var rows=new List<HistoryEntry>();var used=view.applied?.Profile;
            if(view.UnsavedHere>0)rows.Add(new(now,"Now",null,"Not saved",()=>HistoryText.Summary(Between(versions[0].Profile,Of(now)))));
            for(var i=0;i<versions.Count;i++)
            {
                var (info,_)=versions[i];var mine=versions[i];var before=versions.Skip(i+1).FirstOrDefault(x=>!x.Info.Unproven);
                rows.Add(new(RowId(info),Short(info),info.At,string.Join("  ·  ",new[]{info.Number==Current.Revision&&!info.Unproven?"Newest":"",used?.Id==Current.Id&&used.Revision==info.Number&&!info.Unproven?"Applied":"",Origin(info)}.Where(x=>x.Length>0)),
                    ()=>before==null?mine.Profile.Assignments.Count switch{0=>"Nothing assigned",1=>"1 control assigned",var n=>$"{n} controls assigned"}:HistoryText.Summary(Between(before.Profile,mine.Profile)),info.Unproven?CutOff:""));
            }
            return rows;
        }
        public IReadOnlyList<HistoryChange> Between(HistoryEntry before,HistoryEntry after)=>Between(Of(before.Id),Of(after.Id));
        HistoryChange[] Between(CockpitProfile before,CockpitProfile after)
        {
            string Says(PanelControl control,Assignment? value)=>value==null?"Nothing":$"{view.Describe(value.ActionId).Title}\n{CockpitWords.Mode(control,value.Mode)}, {CockpitWords.Route(value,view.store.Joystick.Saved.GetValueOrDefault(value.ActionId))}";
            return [..VersionDiff.Between(before,after).Select(x=>{var control=view.device.Control(x.ControlId)!;return new HistoryChange(CockpitWords.Name(control),control.Place,Says(control,x.Before),Says(control,x.After));})];
        }
        public string? CannotRestore(HistoryEntry entry)=>entry.Id==now?"":entry.Id==Current.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture)?"This is the newest version.":null;
        public bool Restore(HistoryEntry entry)
        {
            var unsaved=view.UnsavedHere;if(unsaved>0&&!view.host.Confirm("Unsaved changes",(unsaved==1?"1 change of this profile is not saved. ":$"{unsaved} changes of this profile are not saved. ")+$"{entry.Title} takes {(unsaved==1?"its":"their")} place. Undo brings {(unsaved==1?"it":"them")} back while the console is open.","Restore "+entry.Title))return false;
            var before=view.PlanNow;CockpitProfile profile;var (number,unproven)=Version(entry);
            try{profile=view.store.Restore(Current.Id,Current.Revision,number,unproven);}catch(StaleProfileException){view.ChangedElsewhere();throw;}
            if(profile.Revision==Current.Revision&&unsaved==0){view.host.Say($"{entry.Title} has the same values as the newest version.");return true;}
            foreach(var key in view.drafts.Keys.Where(x=>x.Profile==profile.Id).ToArray())view.Forget(key);
            view.ground[profile.Id]=profile;view.RefreshProfiles(profile.Id);view.PanelSteps.Did("Restore "+entry.Title,before,view.PlanNow);view.NoticeEdit();
            view.host.Say($"{entry.Title} is restored as r{profile.Revision:000}. "+(view.AppliedIsOlder?"The switches keep the applied version until you apply this one.":"Nothing was sent."));return true;
        }
        public bool Copy(HistoryEntry entry)
        {
            if(view.host.Prompt("Copy to a new profile","Profile name",$"{Current.Name} {entry.Title}") is not {} name)return false;
            var (number,unproven)=Version(entry);view.LeaveQuestion();view.RefreshProfiles(view.store.Fork(Current.Id,number,name.Trim(),unproven).Id);view.host.Say($"{name.Trim()} is a profile of its own, with its own history.");return true;
        }
        public (string,Func<bool>)? Extra(HistoryEntry entry)=>null;
        /// <summary>The store lists only what it could read.</summary>
        public bool CanRead(HistoryEntry entry)=>true;
        public IReadOnlyList<RemovedEntry> Removed()=>view.store.Removed(view.device.Id).Select(x=>new RemovedEntry(x.Id,x.Name,$"r{x.Revision:000}  ·  "+(view.store.Versions(x.Id).Count is var n&&n==1?"1 version":n+" versions"))).ToArray();
        public bool BringBack(RemovedEntry entry){view.store.BringBack(entry.Id);view.RefreshProfiles(view.profile?.Id??entry.Id);view.host.Say($"{entry.Name} is back in the list with its versions. It is not applied.");return true;}
    }
}
