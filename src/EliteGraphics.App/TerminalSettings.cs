using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using EliteGraphics.Core;

namespace EliteGraphics.App;

public sealed record TerminalChoice(string Value, string Label)
{
    public override string ToString()=>Label;
}

public sealed class TerminalSetting : INotifyPropertyChanged
{
    public required SettingEntry Entry { get; init; }
    public required string Category { get; init; }
    public required string Saved { get; init; }
    public required string SavedDisplay { get; init; }
    public required string GameSource { get; init; }
    public string GameValue { get; private set; } = "";
    public bool GameDiffers { get; private set; }
    public void ShowGame(string value,bool differs) { GameValue=value;GameDiffers=differs;Changed(nameof(GameValue));Changed(nameof(GameDiffers)); }
    public string? Texture { get; init; }
    public bool IsStarCount { get; init; }
    public bool Editable { get; init; }
    public bool ReadOnly => !Editable;
    public IReadOnlyList<TerminalChoice> Choices { get; init; } = [];
    public bool HasChoices => Editable && Choices.Count > 0;
    public Visibility ArrowVisibility => HasChoices ? Visibility.Visible : Visibility.Hidden;
    public Visibility ChoiceVisibility => Choices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility TextVisibility => Choices.Count > 0 || !Editable ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ReferenceVisibility => Choices.Count == 0 && !Editable ? Visibility.Visible : Visibility.Collapsed;
    public string Title => Entry.Setting + (Entry.Value != Saved || Pending ? " *" : "");
    string? input;
    public string Input { get => input ?? Entry.Value; set { input=value; Changed(nameof(Input)); Changed(nameof(Title)); OnInput?.Invoke(this); } }
    public bool Pending => Input != Entry.Value;
    string error="";
    public string Error { get => error; set { error=value; Changed(nameof(Error)); } }
    public Action<TerminalSetting>? OnInput { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed(string name) => PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
}

public partial class MainWindow
{
    List<TerminalSetting> terminalRows=[];
    bool inlineCommitting;
    bool InlinePending => terminalRows.Any(r=>r.Pending);
    static string Category(SettingEntry row)
    {
        var key=(row.Setting+" "+row.Path).ToLowerInvariant();
        if(key.Contains("hud")||key.Contains("guicolour")||key.Contains("matrix"))return "HUD";
        if(key.Contains("planet")||key.Contains("galaxy")||key.Contains("environment quality"))return "PLANETS / GALAXY";
        if(key.Contains("terrain")||key.Contains("gpu scheduler")||key.Contains("loddistance"))return "TERRAIN";
        if(new[]{"hmd","stereo","supersampling","anti-alias","upscal","cas intensity","ipd"}.Any(key.Contains))return "VR / RENDERING";
        if(new[]{"shadow","occlusion","bloom","blur","effect","volumetric","material","reflection","depth of field"}.Any(key.Contains))return "LIGHTING / EFFECTS";
        if(row.Source=="DisplaySettings.xml"||key.Contains("fov")||key.Contains("gamma"))return "DISPLAY";
        return "ADVANCED / OTHER";
    }
    const string StarPath="GalaxyMap/StarInstanceCount";
    static readonly (string Feature,string Label)[] TextureFeatures=[("Planets","Planet texture size"),("GalaxyBackground","Galaxy background texture size")];
    /// <summary>Resolved values for the selected tiers. Their source changes with the tier, so the path alone identifies them.</summary>
    static IReadOnlyList<SettingEntry> EffectiveEntries(FileSet files,byte[] definitions)
    {
        EffectiveValue Read(string label,Func<EffectiveValue> read){try{return read();}catch(Exception ex) when(ex is InvalidDataException or KeyNotFoundException or InvalidOperationException){return new(label,"Unavailable",ex.Message);}}
        var stars=Read("Visible star count",()=>GraphicsModel.StarCount(files,definitions));
        var rows=new List<SettingEntry>{new("Visible star count",stars.Value,stars.Source,StarPath,"Effective count at the selected Galaxy map quality tier. Editing updates only this tier's star count; other overrides are preserved."){DisplayValue=stars.Value}};
        if(definitions.Length>0)rows.AddRange(TextureFeatures.Select(x=>
        {
            var texture=Read(x.Label,()=>GraphicsModel.Texture(files,definitions,x.Feature));
            return new SettingEntry(x.Label,texture.Value,texture.Source,x.Feature,"Effective texture at the selected environment tier. Edits create or update only that tier's override; dormant tiers are retained."){DisplayValue=int.TryParse(texture.Value,out _)?texture.Value+" px":texture.Value};
        }));
        return rows;
    }
    const string Resolved="(resolved)";
    (string Value,bool Differs) InGame(string source,SettingEntry entry)
    {
        if(checkedGameFiles==null)return("Unknown",false);
        if(!gameEntries.TryGetValue((source,entry.Path),out var game))return("Not in files",true);
        var differs=game.Value!=entry.Value;
        return(differs&&game.DisplayValue==entry.DisplayValue?game.Value:game.DisplayValue,differs);
    }
    TerminalSetting Row(string source,SettingEntry entry,SettingEntry original,bool editable,IReadOnlyList<TerminalChoice> choices)
    {
        var feature=source==Resolved&&entry.Path!=StarPath?entry.Path:null;
        var row=new TerminalSetting{Entry=entry,GameSource=source,Category=feature!=null||source==Resolved?"PLANETS / GALAXY":Category(entry),Saved=original.Value,SavedDisplay=original.DisplayValue,
            Texture=feature,IsStarCount=source==Resolved&&feature==null,Editable=editable,Choices=choices,OnInput=InlineInputChanged};
        ShowGameValue(row);return row;
    }
    void ShowGameValue(TerminalSetting row){var (value,differs)=InGame(row.GameSource,row.Entry);row.ShowGame(value,differs);}
    void BuildTerminalRows(FileSet files)
    {
        var saved=SettingsInventory.Build(selectedFiles!,selectedDefinitions,true,true).ToDictionary(x=>(x.Source,x.Path));var savedEffective=EffectiveEntries(selectedFiles!,selectedDefinitions);
        var editable=selected?.Historical==false;
        terminalRows=inventory.Select(entry=>Row(entry.Source,entry,saved.GetValueOrDefault((entry.Source,entry.Path),entry),entry.CanEdit&&editable,SettingEditor.Choices(entry,selectedDefinitions).Select(c=>new TerminalChoice(c.Value,c.Label)).ToArray()))
            .Concat(EffectiveEntries(files,selectedDefinitions).Select(entry=>Row(Resolved,entry,savedEffective.First(x=>x.Path==entry.Path),editable&&entry.Value!="Unavailable",entry.Path==StarPath?[]:
                new[]{512,1024,2048,2560,4096}.Select(v=>v.ToString(CultureInfo.InvariantCulture)).Append(entry.Value).Distinct().Select(v=>new TerminalChoice(v,int.TryParse(v,out _)?v+" px":v)).ToArray()))).ToList();
    }
    void BuildGameRows()
    {
        gameRows=checkedGameFiles==null?[]:SettingsInventory.Build(checkedGameFiles,installedDefinitions,InspectOlder.IsChecked==true,InspectDefaults.IsChecked==true).Select(entry=>Row(entry.Source,entry,entry,false,[]))
            .Concat(EffectiveEntries(checkedGameFiles,installedDefinitions).Select(entry=>Row(Resolved,entry,entry,false,[]))).ToList();
    }
    void ShowTerminalRows()
    {
        if(SettingsGrid==null||CategoryBox==null)return;
        var key=(SettingsGrid.SelectedItem as TerminalSetting)?.Entry;
        var query=SettingsSearch.Text.Trim();var category=(CategoryBox.SelectedItem as ComboBoxItem)?.Content as string;
        var order=new[]{"VR / RENDERING","PLANETS / GALAXY","TERRAIN","LIGHTING / EFFECTS","DISPLAY","HUD","ADVANCED / OTHER"};
        var source=viewingGame?gameRows:terminalRows;
        // A pending edit stays visible whatever the filter says: it blocks Save and Apply until it is finished.
        var rows=source.Where(r=>r.Pending||(CategoryBox.SelectedIndex<=0||r.Category==category)&&(query.Length==0||string.Join(" ",r.Entry.Setting,r.Entry.Description,r.Entry.DisplayValue,r.Entry.Value,r.Entry.Source,r.Entry.Path).Contains(query,StringComparison.OrdinalIgnoreCase))).OrderBy(r=>Array.IndexOf(order,r.Category)).ThenBy(r=>r.Texture==null?1:0).ThenBy(r=>r.Entry.Setting).ToList();
        var view=new ListCollectionView(rows);view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TerminalSetting.Category)));SettingsGrid.ItemsSource=view;
        SettingsGrid.SelectedItem=rows.FirstOrDefault(r=>key!=null&&r.Entry.Path==key.Path&&(r.Entry.Source==key.Source||r.Texture!=null||r.IsStarCount))??rows.FirstOrDefault();
        InventorySummary.Text=$"{rows.Count} of {source.Count} values";
        SettingsGrid.Columns[1].Visibility=Show(!viewingGame);SettingsGrid.Columns[2].Header=viewingGame?"GAME FILES":"EDITOR";SizeSettingColumn(SettingsGrid.ActualWidth);
        DetailEditor.Visibility=DetailActions.Visibility=Show(!viewingGame);
    }
    void InlineInputChanged(TerminalSetting row)
    {
        row.Error="";RefreshDirty();ShowSettingDetail(row);
    }
    void Category_Changed(object sender,SelectionChangedEventArgs e){if(viewingGame||!InlinePending)ShowTerminalRows();}
    void Setting_Selected(object sender,SelectionChangedEventArgs e){if(SettingsGrid.SelectedItem is TerminalSetting row)ShowSettingDetail(row);}
    void ShowSettingDetail(TerminalSetting row)
    {
        if(DetailTitle==null)return;
        DetailTitle.Text=row.Entry.Setting.ToUpperInvariant();DetailNote.Text=row.Entry.Description+"\n\n"+row.Entry.Note+(row.Editable&&row.Choices.Count==0?"\n\nEdit raw values: multipliers use 1.0; percentage fields use fractions (0.7 = 70%). Enter commits, Esc cancels.":"");
        DetailGame.Text=viewingGame?row.Entry.DisplayValue:row.GameValue;DetailSaved.Text=row.SavedDisplay;DetailDraft.Text=row.Pending?row.Input:row.Entry.DisplayValue;
        DetailSource.Text=row.Entry.Source;DetailPath.Text=row.Entry.Path+"\n"+row.Entry.Value;
        ResetSettingButton.IsEnabled=row.Editable&&(row.Pending||row.Entry.Value!=row.Saved)&&(!row.IsStarCount||int.TryParse(row.Saved,out _));
    }
    FileSet ChangeInline(TerminalSetting row,string value)
    {
        var files=Edited();
        if(row.IsStarCount)
        {
            if(!int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var count)||count<0)throw new ArgumentException("Enter a whole-number star count from 0 to 2147483647. Large counts are not performance-tested.");
            GraphicsModel.SetStarCount(files,selectedDefinitions,count);return files;
        }
        if(row.Texture==null)return SettingEditor.Change(files,row.Entry,value);
        if(!int.TryParse(value,out var size))throw new ArgumentException("Choose a texture size.");
        GraphicsModel.SetTexture(files,selectedDefinitions,row.Texture,size);return files;
    }
    bool CommitInline(TerminalSetting row)
    {
        if(!terminalRows.Contains(row)||!row.Pending)return true;
        try
        {
            NoRecording();NeedSelection();if(!row.Editable)throw new InvalidOperationException("This value is reference-only.");
            if(terminalRows.Any(r=>r!=row&&r.Pending))throw new InvalidOperationException("Finish or cancel the other pending edit first.");
            inlineCommitting=true;var updated=ChangeInline(row,row.Input);row.Error="";
            // Clear pending presentation rows before reloading the shared draft.
            var title=row.Texture!=null||row.IsStarCount?$"{row.Entry.Setting} {row.Entry.DisplayValue} → {row.Choices.FirstOrDefault(x=>x.Value==row.Input)?.Label??row.Input}":Changed(row.Entry,row.Input);AcceptDraft(updated,title);return true;
        }
        catch(Exception ex){row.Error=ex.Message;RefreshDirty();return false;}
        finally{inlineCommitting=false;RefreshDirty();}
    }
    void Inline_Focus(object sender,KeyboardFocusChangedEventArgs e){if((sender as FrameworkElement)?.DataContext is TerminalSetting row){SettingsGrid.SelectedItem=row;ShowSettingDetail(row);}}
    void Inline_LostFocus(object sender,KeyboardFocusChangedEventArgs e){if(!loading&&!inlineCommitting&&(sender as FrameworkElement)?.DataContext is TerminalSetting row)CommitInline(row);}
    void Inline_KeyDown(object sender,KeyEventArgs e)
    {
        if((sender as FrameworkElement)?.DataContext is not TerminalSetting row)return;
        if(e.Key==Key.Enter){CommitInline(row);e.Handled=true;}
        if(e.Key==Key.Escape){row.Input=row.Entry.Value;row.Error="";e.Handled=true;RefreshDirty();}
    }
    void InlineChoice_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(loading||inlineCommitting||sender is not ComboBox box||!box.IsKeyboardFocusWithin||box.DataContext is not TerminalSetting row||box.SelectedValue is not string value||value==row.Input)return;
        row.Input=value;CommitInline(row);e.Handled=true;
    }
    void InlineChoice_Wheel(object sender,MouseWheelEventArgs e){e.Handled=true;SettingsGrid.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice,e.Timestamp,e.Delta){RoutedEvent=Mouse.MouseWheelEvent,Source=SettingsGrid});}
    void StepSetting_Click(object sender,RoutedEventArgs e)
    {
        if(sender is not Button button||button.DataContext is not TerminalSetting row||!row.HasChoices)return;
        SettingsGrid.SelectedItem=row;var index=row.Choices.ToList().FindIndex(c=>c.Value==row.Input);var step=button.Tag?.ToString()=="-1"?-1:1;
        row.Input=row.Choices[Math.Clamp(index+step,0,row.Choices.Count-1)].Value;CommitInline(row);
    }
    void ResetSetting_Click(object sender,RoutedEventArgs e){if(SettingsGrid.SelectedItem is TerminalSetting row){row.Input=row.Saved;CommitInline(row);}}
    void TerminalNotes_Changed(object sender,TextChangedEventArgs e){if(NotesBox!=null&&!loading)NotesBox.Text=TerminalNotes.Text;}
    void SettingsGrid_SizeChanged(object sender,SizeChangedEventArgs e)
    {
        SizeSettingColumn(e.NewSize.Width);
    }
    void SizeSettingColumn(double width)
    {
        if(SettingsGrid.Columns.Count>2&&width>0)SettingsGrid.Columns[0].Width=new DataGridLength(Math.Max(150,width-280-(viewingGame?0:118)));
    }
}
