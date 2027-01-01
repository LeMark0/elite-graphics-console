using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

/// <summary>A key with its modifiers, in Elite's own IDs. Modifier order does not matter.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record KeyChord(string Key,IReadOnlyList<string> Modifiers)
{
    public IReadOnlyList<string> Modifiers{get;init=>field=EliteKeys.Ordered(value);}=EliteKeys.Ordered(Modifiers);
    [JsonIgnore] public string Label=>string.Join("+",Modifiers.Append(Key).Select(EliteKeys.Label));
    internal string Id=>string.Join("+",Modifiers.Append(Key));
}

/// <summary>The keyboard IDs this app can name and send.</summary>
static class EliteKeys
{
    static readonly string[] modifiers=["Key_LeftControl","Key_RightControl","Key_LeftShift","Key_RightShift","Key_LeftAlt","Key_RightAlt"];
    static readonly Dictionary<string,string> labels=Build();

    static Dictionary<string,string> Build()
    {
        var keys=new Dictionary<string,string>
        {
            ["Key_LeftControl"]="Ctrl",["Key_RightControl"]="Right Ctrl",["Key_LeftShift"]="Shift",["Key_RightShift"]="Right Shift",["Key_LeftAlt"]="Alt",["Key_RightAlt"]="Right Alt",
            ["Key_Space"]="Space",["Key_Enter"]="Enter",["Key_Tab"]="Tab",["Key_Backspace"]="Backspace",["Key_Escape"]="Esc",
            ["Key_Insert"]="Insert",["Key_Delete"]="Delete",["Key_Home"]="Home",["Key_End"]="End",["Key_PageUp"]="Page Up",["Key_PageDown"]="Page Down",
            ["Key_UpArrow"]="Up",["Key_DownArrow"]="Down",["Key_LeftArrow"]="Left",["Key_RightArrow"]="Right",
            ["Key_Minus"]="-",["Key_Equals"]="=",["Key_LeftBracket"]="[",["Key_RightBracket"]="]",["Key_SemiColon"]=";",["Key_Apostrophe"]="'",
            ["Key_Grave"]="`",["Key_BackSlash"]="\\",["Key_Comma"]=",",["Key_Period"]=".",["Key_Slash"]="/",
            ["Key_Numpad_Add"]="Num +",["Key_Numpad_Subtract"]="Num -",["Key_Numpad_Multiply"]="Num *",["Key_Numpad_Divide"]="Num /",["Key_Numpad_Decimal"]="Num .",["Key_Numpad_Enter"]="Num Enter"
        };
        for(var c='A';c<='Z';c++)keys["Key_"+c]=c.ToString();
        for(var i=0;i<=9;i++){keys["Key_"+i]=i.ToString();keys["Key_Numpad_"+i]="Num "+i;}
        for(var i=1;i<=12;i++)keys["Key_F"+i]="F"+i;
        return keys;
    }

    /// <summary>Set 1 scan codes by key position, which is what the game reads. 0xE000 marks the extended keys.</summary>
    static readonly Dictionary<string,ushort> scans=BuildScans();
    static Dictionary<string,ushort> BuildScans()
    {
        var codes=new Dictionary<string,ushort>
        {
            ["LeftControl"]=0x1D,["RightControl"]=0xE01D,["LeftShift"]=0x2A,["RightShift"]=0x36,["LeftAlt"]=0x38,["RightAlt"]=0xE038,
            ["Space"]=0x39,["Enter"]=0x1C,["Tab"]=0x0F,["Backspace"]=0x0E,["Escape"]=0x01,
            ["Insert"]=0xE052,["Delete"]=0xE053,["Home"]=0xE047,["End"]=0xE04F,["PageUp"]=0xE049,["PageDown"]=0xE051,["UpArrow"]=0xE048,["DownArrow"]=0xE050,["LeftArrow"]=0xE04B,["RightArrow"]=0xE04D,
            ["Minus"]=0x0C,["Equals"]=0x0D,["LeftBracket"]=0x1A,["RightBracket"]=0x1B,["SemiColon"]=0x27,["Apostrophe"]=0x28,["Grave"]=0x29,["BackSlash"]=0x2B,["Comma"]=0x33,["Period"]=0x34,["Slash"]=0x35,
            ["Numpad_Add"]=0x4E,["Numpad_Subtract"]=0x4A,["Numpad_Multiply"]=0x37,["Numpad_Divide"]=0xE035,["Numpad_Decimal"]=0x53,["Numpad_Enter"]=0xE01C,["F11"]=0x57,["F12"]=0x58
        };
        void Row(string names,int first){foreach(var name in names.Split(' '))codes[name]=(ushort)first++;}
        Row("1 2 3 4 5 6 7 8 9 0",0x02);Row("Q W E R T Y U I O P",0x10);Row("A S D F G H J K L",0x1E);Row("Z X C V B N M",0x2C);Row("F1 F2 F3 F4 F5 F6 F7 F8 F9 F10",0x3B);
        Row("Numpad_7 Numpad_8 Numpad_9",0x47);Row("Numpad_4 Numpad_5 Numpad_6",0x4B);Row("Numpad_1 Numpad_2 Numpad_3 Numpad_0",0x4F);
        return codes.ToDictionary(x=>"Key_"+x.Key,x=>x.Value);
    }
    public static ushort Scan(string id)=>scans[id];
    internal static IReadOnlyCollection<string> Known=>labels.Keys;

    public static string Label(string id)=>labels.TryGetValue(id,out var label)?label:id.StartsWith("Key_",StringComparison.Ordinal)?id[4..].Replace('_',' '):id.Replace('_',' ');
    public static IReadOnlyList<string> Ordered(IEnumerable<string>? keys)=>ValueList<string>.Of((keys??[]).Distinct().OrderBy(x=>Array.IndexOf(modifiers,x) is var i&&i<0?modifiers.Length:i).ThenBy(x=>x,StringComparer.Ordinal));

    public static bool Supported(KeyChord chord)=>labels.ContainsKey(chord.Key)&&chord.Modifiers.All(x=>modifiers.Contains(x)&&x!=chord.Key)&&!TakenByWindows(chord);

    /// <summary>Alt+F4, task switching and the Start menu act on Windows before the game sees them.</summary>
    static bool TakenByWindows(KeyChord chord)
    {
        bool Held(string side)=>chord.Modifiers.Any(x=>x.EndsWith(side,StringComparison.Ordinal));
        return Held("Alt")&&chord.Key is "Key_F4" or "Key_Tab" or "Key_Escape" or "Key_Space" or "Key_Enter" or "Key_Delete"||Held("Control")&&chord.Key=="Key_Escape";
    }

    // F10 opens the window menu and F12 is Steam's screenshot key.
    public static IEnumerable<KeyChord> Suggestions=>
        from held in new string[][]{["Key_LeftControl","Key_LeftShift"],["Key_RightControl","Key_RightShift"],["Key_LeftControl"],["Key_LeftShift"]}
        from number in new[]{1,2,3,4,5,6,7,8,9,11}
        select new KeyChord("Key_F"+number,held);
}
