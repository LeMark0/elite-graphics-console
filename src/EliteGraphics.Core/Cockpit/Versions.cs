using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

/// <summary>Written: a copy for Elite was made from it. SetAside: unsaved changes, kept because a restore took their place. Earlier: was there before history was kept.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<VersionOrigin>))]
public enum VersionOrigin { Saved, Restored, Forked, Written, SetAside, Earlier }
/// <summary>From is the number of the version it was made from, and FromName the document that one belongs to. For a panel profile Name is the profile's name at that time.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record VersionInfo(int Number,DateTimeOffset At,string Name,VersionOrigin Origin,int? From=null,string FromName="")
{
    /// <summary>It was cut off while saving, and nothing shows whether it was ever the document. Another version can have the same number. Said by the store, never written.</summary>
    [JsonIgnore] public bool Unproven{get;init;}
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProfileVersion(VersionInfo Info,CockpitProfile Profile);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HotasVersion(VersionInfo Info,MapDraft Draft)
{
    /// <summary>The placed inputs this draft was made with. The store gives Draft as it is under the present ones, so planned changes stay with their controls.</summary>
    [JsonInclude] internal IReadOnlyList<PlacedInput> Placed{get;init=>field=ValueList<PlacedInput>.Of(value);}=ValueList<PlacedInput>.Of([]);
}

/// <summary>Null: the control has no action in that version.</summary>
public sealed record ControlChange(string ControlId,Assignment? Before,Assignment? After);
/// <summary>What changed from a to b.</summary>
public static class VersionDiff
{
    /// <summary>In the order of the panel.</summary>
    public static IReadOnlyList<ControlChange> Between(CockpitProfile a,CockpitProfile b)
    {
        var order=DeviceTypes.Find(b.DeviceTypeId)?.Controls.Select(x=>x.Id).ToList()??[];
        return ValueList<ControlChange>.Of(a.Assignments.Keys.Union(b.Assignments.Keys).Select(x=>new ControlChange(x,a.Assignments.GetValueOrDefault(x),b.Assignments.GetValueOrDefault(x))).Where(x=>!Equals(x.Before,x.After))
            .OrderBy(x=>order.IndexOf(x.ControlId) is var at&&at<0?int.MaxValue:at).ThenBy(x=>x.ControlId,StringComparer.Ordinal));
    }
    /// <summary>A slot that only one of them changes has, in the other, what the preset had when it was changed.</summary>
    public static IReadOnlyList<SlotChange> Between(MapDraft a,MapDraft b)
    {
        var (one,two)=(a.Changes.ToDictionary(x=>x.Id),b.Changes.ToDictionary(x=>x.Id));
        return new MapDraft{Changes=one.Keys.Union(two.Keys).Select(x=>new SlotChange(x,one.GetValueOrDefault(x)?.After??two[x].Before,two.GetValueOrDefault(x)?.After??one[x].Before)).ToArray()}.Changes;
    }
}
