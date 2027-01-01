using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;

[assembly: InternalsVisibleTo("EliteGraphics.Tests")]

namespace EliteGraphics.Core.Cockpit;

/// <summary>Changes a preset's name and chosen secondary slots in the file's own text, so every other byte stays as Elite wrote it.</summary>
static class PresetText
{
    static readonly UTF8Encoding utf8=new(false,true);

    public static byte[] Rewrite(byte[] source,string presetName,IReadOnlyDictionary<string,BindingSlot> secondaries)
    {
        var mark=source.AsSpan().StartsWith(Encoding.UTF8.Preamble)?Encoding.UTF8.Preamble.Length:0;
        string text;
        try{text=utf8.GetString(source,mark,source.Length-mark);}catch(DecoderFallbackException ex){throw new InvalidDataException("This preset is not UTF-8.",ex);}
        var edits=Find(text,presetName,secondaries);
        var result=new StringBuilder();var from=0;
        foreach(var (start,end,value) in edits.OrderBy(x=>x.Start)){result.Append(text,from,start-from).Append(value);from=end;}
        result.Append(text,from,text.Length-from);
        byte[] bytes=[..source.AsSpan(0,mark),..utf8.GetBytes(result.ToString())];
        Verify(source,bytes,presetName,secondaries);
        return bytes;
    }

    static List<(int Start,int End,string Value)> Find(string text,string presetName,IReadOnlyDictionary<string,BindingSlot> secondaries)
    {
        var lines=LineStarts(text);var edits=new List<(int,int,string)>();var action="";var found=new HashSet<string>();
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
            else if(reader.Depth==2&&reader.LocalName=="Secondary"&&secondaries.TryGetValue(action,out var slot))
            {
                if(!found.Add(action))throw new InvalidDataException("An action appears twice in this preset.");
                var start=At()-1;
                if(!reader.IsEmptyElement)while(reader.Read()&&!(reader.NodeType==XmlNodeType.EndElement&&reader.Depth==2)){}
                edits.Add((start,TagEnd(text,At()),Element(slot).ToString(SaveOptions.DisableFormatting)));
            }
        }
        return found.Count==secondaries.Count?edits:throw new InvalidDataException("An action is missing from this preset.");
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

    static XElement Element(BindingSlot slot)=>new("Secondary",Attributes(slot.Main),slot.Modifiers.Select(x=>new XElement("Modifier",Attributes(x))));
    static IEnumerable<XAttribute> Attributes(BindingKey key)
    {
        yield return new("Device",key.Device);
        if(key.DeviceIndex is {} index)yield return new("DeviceIndex",index);
        yield return new("Key",key.Key);
    }

    /// <summary>Undoes the intended changes in the result and compares the whole document with the source.</summary>
    static void Verify(byte[] source,byte[] result,string presetName,IReadOnlyDictionary<string,BindingSlot> secondaries)
    {
        var before=XmlIO.Read(source);var after=XmlIO.Read(result);
        var good=after.Root?.Attribute("PresetName")?.Value==presetName;
        if(good)after.Root!.SetAttributeValue("PresetName",before.Root!.Attribute("PresetName")!.Value);
        foreach(var (action,slot) in secondaries)
        {
            var written=after.Root!.Element(action)?.Element("Secondary");
            if(written==null||!BindingsReader.Slot(written).Equals(slot)){good=false;break;}
            written.ReplaceWith(new XElement(before.Root!.Element(action)!.Element("Secondary")!));
        }
        if(!good||!XNode.DeepEquals(before,after))throw new InvalidDataException("The prepared preset differs in more than the intended slots.");
    }
}
