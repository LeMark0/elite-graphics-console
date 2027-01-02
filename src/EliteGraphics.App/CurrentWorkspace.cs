using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EliteGraphics.Core;

namespace EliteGraphics.App;
public partial class MainWindow
{
    bool currentWorkspace;
    void NeedSavedPreset(){NeedSelection();if(currentWorkspace)throw new InvalidOperationException("Save the current workspace as a preset first.");}
    void NeedOpenPreset(){if(viewingGame)throw new InvalidOperationException("Open a preset in the list first.");NeedSavedPreset();}
    void LoadCurrentState()
    {
        NoRecording();if(GameRunning())throw new InvalidOperationException("Close Elite normally before loading its saved settings.");
        var files=FileSet.Read(settings.Paths.Graphics);files.Validate();var defs=settings.Paths.ReadDefinitions();var build=settings.Paths.Build();
        if(GameRunning()||files.Fingerprint()!=FileSet.Read(settings.Paths.Graphics).Fingerprint()||!defs.SequenceEqual(settings.Paths.ReadDefinitions())||build!=settings.Paths.Build())throw new InvalidOperationException("Settings changed while reading. Try loading again.");
        if(!ConfirmLeave())return;
        if(GameRunning()||files.Fingerprint()!=FileSet.Read(settings.Paths.Graphics).Fingerprint()||!defs.SequenceEqual(settings.Paths.ReadDefinitions())||build!=settings.Paths.Build())throw new InvalidOperationException("The game files changed while the question was open. Try again.");
        LoadProfile(new ProfileRevision{Name="Current game settings",Mode=GraphicsModel.General(files,"StereoscopicMode")=="0"?"FLAT":"VR",GameBuild=build,Hashes=files.Hashes()},files,defs);
    }
    void SaveCurrent_Click(object sender,RoutedEventArgs e)=>Guard(()=>
    {
        NoRecording();NeedSelection();if(!currentWorkspace)return;
        var name=Prompt("Save as preset","Preset name","Current game settings");if(name==null)return;
        var files=Edited();if(!ReviewSave(selectedFiles!,files,name,(string)ModeBox.SelectedItem,NotesBox.Text,"CAPTURED GAME"))return;
        var steps=GraphicsSteps;FinishSave(store.Fork(name,(string)ModeBox.SelectedItem,files,selectedDefinitions,selected!.GameBuild,NotesBox.Text));graphicsSteps[openDocument]=steps;RenderHeader();
    });
    void DeletePreset_Click(object sender,RoutedEventArgs e)=>Guard(()=>
    {
        NoRecording();NeedSavedPreset();var count=store.History(selected!.Id).Count;
        if(MessageBox.Show(this,$"Delete preset ‘{selected.Name}’ from the library?\n\nIts {(count==1?"version stays":$"{count} versions stay")} in the library, with the runs that belong to them. History, under Removed, brings the preset back. Other presets and the settings applied to the game stay unchanged."+(IsDirty?"\n\nUnsaved edits will be discarded.":""),"Delete preset",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var name=selected.Name;store.Delete(selected.Id);currentWorkspace=false;draftFiles=null;selected=null;selectedFiles=null;terminalRows=[];editorKey=EditorKey();
        RefreshLibrary();if(selected==null)ShowGameFiles();StatusText.Text=$"{name} is removed. History brings it back under Removed.";
    });
    /// <summary>One edit of the draft, whatever it changed. The title names it for undo.</summary>
    void AcceptDraft(FileSet files,string title){var before=DraftNow;ShowDraft(files);GraphicsSteps.Did(title,before,files);RenderHeader();}
    void EditSetting_Click(object sender,RoutedEventArgs e)
    {
        if((sender as FrameworkElement)?.DataContext is SettingEntry row)Guard(()=>EditSetting(row));
    }
    void Setting_DoubleClick(object sender,MouseButtonEventArgs e)
    {
        if((e.OriginalSource as FrameworkElement)?.DataContext is SettingEntry row)Guard(()=>EditSetting(row));
    }
    string Changed(SettingEntry row,string value)=>$"{row.Setting} {row.DisplayValue} → {SettingEditor.Choices(row,selectedDefinitions).Where(x=>x.Value==value).Select(x=>x.Label).FirstOrDefault()??Readable(new(row.Source,row.Path,"",""),value,selectedDefinitions)}";
    sealed record ValueChoice(string Value,string Label){public override string ToString()=>Label;}
    void EditSetting(SettingEntry row)
    {
        NoRecording();NeedSelection();if(!SettingEditor.CanEdit(row))throw new InvalidOperationException("Installed definitions and schema version metadata are reference-only. Edit a saved setting or XML override instead.");
        if(selected!.Historical)throw new InvalidOperationException("Migrate this historical preset before editing.");
        var files=Edited();var window=Dialog("Edit "+row.Setting,660,390);var panel=new StackPanel{Margin=new Thickness(24)};window.Content=panel;
        panel.Children.Add(new TextBlock{Text=row.Setting,FontSize=20});panel.Children.Add(new TextBlock{Text=row.Source+"\n"+row.Path,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,12)});
        var choices=SettingEditor.Choices(row,selectedDefinitions).Select(p=>new ValueChoice(p.Value,p.Label+" ("+p.Value+")")).ToList();
        var input=new TextBox{Text=row.Value};var combo=new ComboBox{ItemsSource=choices,DisplayMemberPath="Label",SelectedItem=choices.FirstOrDefault(p=>p.Value==row.Value)};
        panel.Children.Add(choices.Count>0?combo:input);
        panel.Children.Add(new TextBlock{Text="Current: "+row.DisplayValue+"\n"+(choices.Count>0?"Choose a value. Changes are kept in the draft.":"Enter the raw XML value shown above. Multipliers use 1.0; percentage fields use fractions (0.7 = 70%). Changes are kept in the draft."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,16)});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(buttons);buttons.Children.Add(new Button{Content="Cancel",IsCancel=true});
        var use=new Button{Content="Use value",IsDefault=true,Style=(Style)FindResource("Primary")};buttons.Children.Add(use);
        use.Click+=(_,_)=>{try{var value=choices.Count>0?(combo.SelectedItem as ValueChoice)?.Value??throw new ArgumentException("Choose a value."):input.Text;var updated=SettingEditor.Change(files,row,value);_=GraphicsModel.ActiveFile(updated);window.DialogResult=true;AcceptDraft(updated,Changed(row,value));}catch(Exception ex){MessageBox.Show(window,ex.Message,"Cannot use value");}};
        window.ShowDialog();
    }
}
