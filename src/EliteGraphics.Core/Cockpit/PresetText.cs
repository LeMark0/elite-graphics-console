using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;

[assembly: InternalsVisibleTo("EliteGraphics.Tests")]

namespace EliteGraphics.Core.Cockpit;

/// <summary>Changes a preset's name and chosen slots in the file's own text, so every other byte stays as Elite wrote it.</summary>
static class PresetText
{
    static readonly UTF8Encoding utf8=new(false,true);

    /// <summary>What a slot gets. Moved is as in SlotChange. Everything else in the slot stays: the form of a long press, and what this app does not know.</summary>
    internal readonly record struct Value(BindingSlot Slot,IReadOnlyList<ModifierMove>? Moved=null);

    public static byte[] Rewrite(byte[] source,string presetName,IReadOnlyDictionary<string,BindingSlot> secondaries)=>Rewrite(source,presetName,secondaries.ToDictionary(x=>new SlotId(x.Key,SlotKind.Secondary),x=>new Value(x.Value)));
    public static byte[] Rewrite(byte[] source,string presetName,IReadOnlyDictionary<SlotId,Value> slots)
    {
        if(slots.Values.Any(x=>x.Slot.Modifiers.Append(x.Slot.Main).Any(y=>y.IsPlanned)))throw new InvalidDataException("A planned device has no name to write.");
        var mark=source.AsSpan().StartsWith(Encoding.UTF8.Preamble)?Encoding.UTF8.Preamble.Length:0;
        string text;
        try{text=utf8.GetString(source,mark,source.Length-mark);}catch(DecoderFallbackException ex){throw new InvalidDataException("This preset is not UTF-8.",ex);}
        var edits=Find(text,presetName,slots);
        var result=new StringBuilder();var from=0;
        foreach(var (start,end,value) in edits.OrderBy(x=>x.Start)){result.Append(text,from,start-from).Append(value);from=end;}
        result.Append(text,from,text.Length-from);
        byte[] bytes=[..source.AsSpan(0,mark),..utf8.GetBytes(result.ToString())];
        Verify(source,bytes,presetName,slots);
        return bytes;
    }

    static string Name(SlotKind kind)=>kind==SlotKind.Axis?"Binding":kind.ToString();
    static List<(int Start,int End,string Value)> Find(string text,string presetName,IReadOnlyDictionary<SlotId,Value> slots)
    {
        var lines=LineStarts(text);var edits=new List<(int,int,string)>();var action="";var found=new HashSet<SlotId>();
        using var reader=XmlReader.Create(new StringReader(text),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
        var place=(IXmlLineInfo)reader;
        int At()=>lines[place.LineNumber-1]+place.LinePosition-1;
        while(reader.Read())
        {
            if(reader.NodeType==XmlNodeType.XmlDeclaration&&reader.GetAttribute("encoding") is {} encoding&&!encoding.Equals("utf-8",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("This preset is not UTF-8.");
            if(reader.NodeType!=XmlNodeType.Element)continue;
            if(reader.Depth==0)
            {
                if(!reader.MoveToAttribute("PresetName"))throw new InvalidDataException("This preset has no name.");
                var quote=text.IndexOfAny(['"','\''],At());edits.Add((quote+1,text.IndexOf(text[quote],quote+1),presetName));reader.MoveToElement();
            }
            else if(reader.Depth==1)action=reader.LocalName;
            else if(reader.Depth==2&&reader.LocalName is "Primary" or "Secondary" or "Binding"&&new SlotId(action,reader.LocalName switch{"Primary"=>SlotKind.Primary,"Secondary"=>SlotKind.Secondary,_=>SlotKind.Axis}) is var id&&slots.TryGetValue(id,out var value))
            {
                if(!found.Add(id))throw new InvalidDataException("An action appears twice in this preset.");
                var start=At()-1;
                if(!reader.IsEmptyElement)while(reader.Read()&&!(reader.NodeType==XmlNodeType.EndElement&&reader.Depth==2)){}
                var end=TagEnd(text,At());edits.Add((start,end,Changed(text[start..end],value)));
            }
        }
        return found.Count==slots.Count?edits:throw new InvalidDataException("An action is missing from this preset.");
    }

    /// <summary>The same element with another input in it.</summary>
    static string Changed(string old,Value value)
    {
        var slot=value.Slot;var x=XElement.Parse(old,LoadOptions.PreserveWhitespace);
        static void Put(XElement x,BindingKey key)
        {
            if(key.DeviceIndex is {} index&&x.Attribute("DeviceIndex")==null){var rest=x.Attributes().Where(y=>y.Name!="Device").ToArray();x.ReplaceAttributes(new XAttribute("Device",key.Device),new XAttribute("DeviceIndex",index),rest);}
            x.SetAttributeValue("Device",key.Device);x.SetAttributeValue("DeviceIndex",key.DeviceIndex);x.SetAttributeValue("Key",key.Key);
        }
        static void Drop(XElement x){if(x.PreviousNode is XText text&&string.IsNullOrWhiteSpace(text.Value))text.Remove();x.Remove();}
        if(BindingsReader.Slot(x).Hold!=slot.Hold){x.Attribute("Hold")?.Remove();foreach(var hold in x.Elements("Hold").ToArray())Drop(hold);if(slot.Hold)x.Add(new XElement("Hold",new XAttribute("Value","1")));}
        // A modifier keeps its element through a move. One that goes takes its element along, and a new one gets a new one.
        var open=slot.Modifiers.ToList();
        foreach(var held in x.Elements("Modifier").ToArray())if(MapEditor.Goes(BindingsReader.Key(held),value.Moved,slot) is {} key&&open.Remove(key))Put(held,key);else Drop(held);
        foreach(var key in open)x.Add(new XElement("Modifier",Attributes(key)));
        Put(x,slot.Main);if(x.Nodes().All(y=>y is XText text&&string.IsNullOrWhiteSpace(text.Value)))x.RemoveNodes();
        // The writer ends lines as the system does, not as the file does.
        var line=old.Contains("\r\n")?"\r\n":old.Contains('\r')?"\r":"\n";return x.ToString(SaveOptions.DisableFormatting).Replace("\r\n","\n").Replace("\n",line);
    }

    /// <summary>Counts line ends the way XmlReader does: CR LF, LF or a lone CR.</summary>
    static List<int> LineStarts(string text)
    {
        var starts=new List<int>{0};
        for(var i=0;i<text.Length;i++)if(text[i]=='\n'||text[i]=='\r'&&(i+1==text.Length||text[i+1]!='\n'))starts.Add(i+1);
        return starts;
    }
    static int TagEnd(string text,int from)
    {
        var quote='\0';
        for(var i=from;i<text.Length;i++)
            if(quote!='\0'){if(text[i]==quote)quote='\0';}
            else if(text[i] is '"' or '\'')quote=text[i];
            else if(text[i]=='>')return i+1;
        throw new InvalidDataException("Unfinished element.");
    }

    static IEnumerable<XAttribute> Attributes(BindingKey key)
    {
        yield return new("Device",key.Device);
        if(key.DeviceIndex is {} index)yield return new("DeviceIndex",index);
        yield return new("Key",key.Key);
    }

    /// <summary>Undoes the intended changes in the result and compares the whole document with the source.</summary>
    static void Verify(byte[] source,byte[] result,string presetName,IReadOnlyDictionary<SlotId,Value> slots)
    {
        var before=XmlIO.Read(source);var after=XmlIO.Read(result);
        var good=after.Root?.Attribute("PresetName")?.Value==presetName;
        if(good)after.Root!.SetAttributeValue("PresetName",before.Root!.Attribute("PresetName")!.Value);
        foreach(var (id,value) in slots)
        {
            var written=after.Root!.Element(id.ActionId)?.Element(Name(id.Slot));
            var old=before.Root!.Element(id.ActionId)!.Element(Name(id.Slot))!;
            if(written==null||!BindingsReader.Slot(written).Equals(value.Slot)||!Kept(old,written,value)){good=false;break;}
            written.ReplaceWith(new XElement(old));
        }
        if(!good||!XNode.DeepEquals(before,after))throw new InvalidDataException("The prepared preset differs in more than the intended slots.");
    }
    /// <summary>Everything in the slot besides its input, its modifiers and a changed long press is what it was, and every modifier that stayed still has its own.</summary>
    static bool Kept(XElement old,XElement now,Value value)
    {
        var hold=BindingsReader.Slot(old).Hold==value.Slot.Hold;var had=old.Elements("Modifier").Select(x=>(To:MapEditor.Goes(BindingsReader.Key(x),value.Moved,value.Slot),Own:Rest(x,true))).Where(x=>x.To!=null).ToList();
        foreach(var x in now.Elements("Modifier"))
        {
            var (key,rest)=(BindingsReader.Key(x),Rest(x,true));var at=had.FindIndex(y=>y.To==key);
            if(at>=0?had[at].Own!=rest:rest!=Rest(new XElement("Modifier"),true))return false;
            if(at>=0)had.RemoveAt(at);
        }
        return had.Count==0&&Rest(old,hold)==Rest(now,hold);
    }
    /// <summary>An element as text, without its input and modifiers. White space between elements does not count.</summary>
    static string Rest(XElement x,bool hold)
    {
        var copy=new XElement(x.Name,x.Attributes().Where(y=>y.Name!="Device"&&y.Name!="DeviceIndex"&&y.Name!="Key"&&(hold||y.Name!="Hold")).OrderBy(y=>y.Name.ToString(),StringComparer.Ordinal));
        var text=string.Concat(x.Nodes().OfType<XText>().Select(y=>y.Value).SelectMany(y=>y).Where(y=>!char.IsWhiteSpace(y)));
        return string.Join('\n',[copy.ToString(),..x.Nodes().Where(y=>y is not XText&&!(y is XElement{Name:{LocalName:"Modifier"}})&&(hold||!(y is XElement{Name:{LocalName:"Hold"}}))).Select(y=>y.ToString(SaveOptions.DisableFormatting)),text]);
    }
}
