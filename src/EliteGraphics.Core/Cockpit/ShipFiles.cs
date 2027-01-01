using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EliteGraphics.Core.Cockpit;

/// <summary>Reads the ship's flags and whether a session is open. Takes nothing else from these files and never passes their text on.</summary>
public sealed partial class ShipFiles(string journalFolder,TimeProvider? clock=null) : IShipPort
{
    const int statusLimit=65_536,headLimit=4_096,tailLimit=65_536;
    const long inMainShip=1L<<24,inFighterOrVehicle=3L<<25,onFootTaxiOrCrew=7;
    sealed record Status(DateTimeOffset At,long Flags,bool InMainShip,int? GuiFocus,DateTimeOffset? SavedAt=null);

    byte[] statusBytes=[];
    Status? status;
    long sequence;
    DateTime folderChanged;
    string? journal;
    DateTimeOffset? started;
    long journalLength=-1;
    bool open,statusGood,journalGood;

    [GeneratedRegex(@"\AJournal\.\d{4}-\d{2}-\d{2}T\d{6}\.\d{2}\.log\z",RegexOptions.CultureInvariant)]
    private static partial Regex JournalName();

    /// <summary>For tests that change the file between its content and its time.</summary>
    internal Action? WhileReading{get;set;}

    public ShipReport Read()
    {
        // Elite rewrites Status.json in place, so a read can meet it half-written. A moment later it is whole.
        for(var attempt=0;attempt<3&&!ReadStatus()&&File.Exists(Path.Combine(journalFolder,"Status.json"));attempt++)Thread.Sleep(5);
        try{journalGood=ReadJournal();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){journalGood=false;}
        return new(sequence,status?.At,started,open,status?.Flags,status?.InMainShip==true,status?.GuiFocus,statusGood&&journalGood,status?.SavedAt);
    }

    bool ReadStatus()
    {
        statusGood=false;byte[] bytes;DateTimeOffset? saved;
        try
        {
            using var stream=Shared(Path.Combine(journalFolder,"Status.json"));
            // The time before and after must agree, or the content could be older than its time.
            saved=SavedAt(stream);bytes=ReadPart(stream,0,statusLimit+1);WhileReading?.Invoke();
            if(SavedAt(stream)!=saved)return false;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
        if(status==null||!bytes.AsSpan().SequenceEqual(statusBytes))
        {
            if(bytes.Length>statusLimit||Parse(bytes) is not {} next)return false;
            statusBytes=bytes;sequence++;
            status=next with{SavedAt=saved<=(clock??TimeProvider.System).GetUtcNow()?saved:null};
        }
        return statusGood=true;
    }

    static Status? Parse(byte[] bytes)
    {
        try
        {
            using var json=JsonDocument.Parse(bytes);var root=json.RootElement;
            if(Event(root)!="Status"||Time(root) is not {} at||!root.TryGetProperty("Flags",out var raw)||!raw.TryGetInt64(out var flags)||flags is <0 or >uint.MaxValue)return null;
            long other=0;if(root.TryGetProperty("Flags2",out var second)&&!second.TryGetInt64(out other))return null;
            int? focus=root.TryGetProperty("GuiFocus",out var gui)&&gui.TryGetInt32(out var number)?number:null;
            return new(at,flags,(flags&inMainShip)!=0&&(flags&inFighterOrVehicle)==0&&(other&onFootTaxiOrCrew)==0,focus);
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException){return null;}
    }
    static string? Event(JsonElement root)=>root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("event",out var name)&&name.ValueKind==JsonValueKind.String?name.GetString():null;
    static DateTimeOffset? Time(JsonElement root)=>root.TryGetProperty("timestamp",out var text)&&text.ValueKind==JsonValueKind.String&&
        DateTimeOffset.TryParse(text.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var at)?at:null;

    /// <summary>False when nothing certain can be said about the session.</summary>
    bool ReadJournal()
    {
        var changed=Directory.GetLastWriteTimeUtc(journalFolder);
        if(changed!=folderChanged||journal==null)
        {
            var newest=Directory.EnumerateFiles(journalFolder,"Journal.*.log").Where(x=>JournalName().IsMatch(Path.GetFileName(x))).Max(StringComparer.Ordinal);
            if(newest!=journal){journal=newest;started=null;journalLength=-1;open=false;}
            folderChanged=changed;
        }
        if(journal==null)return false;
        var length=Length(journal);
        // Only a read that went well leaves its length here. One that failed since changes nothing about these lines.
        if(length==journalLength)return true;
        if(started==null&&Lines(ReadPart(journal,0,headLimit)).FirstOrDefault() is {} first&&Line(first) is {Name:"Fileheader"} header)started=header.At;
        // Shutdown is the last line of a finished session.
        var last=Lines(ReadPart(journal,Math.Max(0,length-tailLimit),tailLimit)).LastOrDefault();
        if(started==null||last==null||Line(last) is not{Name:{} name})return false;
        open=name!="Shutdown";journalLength=length;return true;
    }
    /// <summary>Finished lines only. Elite may be writing the last one.</summary>
    static IEnumerable<string> Lines(byte[] bytes)=>Encoding.UTF8.GetString(bytes).Split('\n').SkipLast(1).Select(x=>x.Trim()).Where(x=>x.Length>0);
    static (string? Name,DateTimeOffset? At)? Line(string text)
    {
        try{using var json=JsonDocument.Parse(text);return (Event(json.RootElement),Time(json.RootElement));}catch(Exception ex) when(ex is JsonException or InvalidOperationException){return null;}
    }

    static FileStream Shared(string path)=>new(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
    static long Length(string path){using var stream=Shared(path);return stream.Length;}
    /// <summary>Asked of the open file, not of its name. Windows answers with the year 1601 when it does not know.</summary>
    static DateTimeOffset? SavedAt(FileStream stream)
    {
        try{return File.GetLastWriteTimeUtc(stream.SafeFileHandle) is{Year:>1601} time?new(time,TimeSpan.Zero):null;}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException){return null;}
    }
    static byte[] ReadPart(string path,long from,int limit){using var stream=Shared(path);return ReadPart(stream,from,limit);}
    static byte[] ReadPart(FileStream stream,long from,int limit)
    {
        stream.Position=from;
        var bytes=new byte[(int)Math.Clamp(stream.Length-from,0,limit)];
        return bytes[..stream.ReadAtLeast(bytes,bytes.Length,false)];
    }
}
