namespace EliteGraphics.App;

/// <summary>One saved state of a document in the history window, or the present state when it is not saved. Summary is worked out when the row comes into view, because it reads files.</summary>
internal sealed class HistoryEntry(string id,string title,DateTimeOffset? at,string note,Func<string> summary,string warning="")
{
    string? read;
    public string Id=>id;
    /// <summary>Short, for example r003. It also names the version in the comparison.</summary>
    public string Title=>title;
    public string When=>at is {} time?time.ToLocalTime().ToString("d MMM yyyy, HH:mm",System.Globalization.CultureInfo.InvariantCulture):"";
    public string Note=>note;
    /// <summary>What the pilot should know before using this version. Mostly empty.</summary>
    public string Warning=>warning;
    public string Summary{get{if(read==null)try{read=summary();}catch(Exception ex) when(HistoryWindow.IsExpected(ex)){read="It could not be read.";}return read;}}
    public bool IsNow=>at==null;
    public string Spoken=>string.Join(", ",new[]{title,note,When,Summary,warning}.Where(x=>x.Length>0));
    public override string ToString()=>title;
}
internal sealed record HistoryChange(string What,string Where,string Before,string After){public string Spoken=>$"{What}, {Where}: {Before}, then {After}";public override string ToString()=>Spoken;}
internal sealed record RemovedEntry(string Id,string Name,string Note){public string Spoken=>Name+", "+Note;public override string ToString()=>Spoken;}

/// <summary>What the history window may do with a document. Nothing here reaches Elite: a restored version is only a new version in the console.</summary>
internal interface IHistorySource
{
    /// <summary>What the pilot calls it: preset, profile or setup.</summary>
    string Kind{get;}
    /// <summary>Empty while no document is open. Then only the removed ones are shown.</summary>
    string Name{get;}
    string About{get;}
    /// <summary>Newest first. The present state leads when it is not saved.</summary>
    IReadOnlyList<HistoryEntry> Entries();
    IReadOnlyList<HistoryChange> Between(HistoryEntry before,HistoryEntry after);
    /// <summary>Null: this version can be restored. Otherwise why not, or nothing when that needs no word.</summary>
    string? CannotRestore(HistoryEntry entry);
    /// <summary>False: the pilot thought better of it, and nothing was changed.</summary>
    bool Restore(HistoryEntry entry);
    bool Copy(HistoryEntry entry);
    /// <summary>A third thing to do with a version, such as opening it or keeping the present state. Null: there is none.</summary>
    (string Verb,Func<bool> Act)? Extra(HistoryEntry entry);
    IReadOnlyList<RemovedEntry> Removed();
    bool BringBack(RemovedEntry entry);
    /// <summary>False: this one is damaged. The others can still be used.</summary>
    bool CanRead(HistoryEntry entry);
    /// <summary>What could not be read, or nothing.</summary>
    string Damaged{get;}
}
