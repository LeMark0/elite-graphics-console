using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using EliteGraphics.Core;

namespace EliteGraphics.App;
public partial class MainWindow
{
    bool ReviewApply(IReadOnlyList<SettingDiff> changes,FileSet before,FileSet after)
    {
        var window=CreateApplyReview(changes,before,after);return window.ShowDialog()==true;
    }
    Window CreateApplyReview(IReadOnlyList<SettingDiff> changes,FileSet before,FileSet after)
        =>CreateChangeReview(changes,"REVIEW / APPLY SETTINGS",selected?.Name??"Current settings","CURRENT GAME","DISPLAYED VALUES","Apply","Target: "+settings.Paths.Graphics+"\nApplies the displayed values without creating or updating a preset. A verified rollback snapshot is saved before replacement. Restart Elite to use the applied settings.",evidence:CreateRunReview(before,after));

    /// <summary>Past runs for the files being replaced and the files replacing them.</summary>
    UIElement CreateRunReview(FileSet before,FileSet after)
    {
        var now=EvidenceFor(before.Hashes());var next=EvidenceFor(after.Hashes());
        var places=now.Concat(next).Select(x=>x.Scenario).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var panel=new StackPanel{Name="RunReview",Margin=new Thickness(0,14,0,0)};
        if(places.Length==0){panel.Children.Add(new TextBlock{Text=runsError.Length>0?runsError:"No past runs with either set of values. Performance is unknown until you test them.",Style=(Style)FindResource("Muted")});return panel;}
        var grid=new Grid();foreach(var width in new[]{2d,1d,1d})grid.ColumnDefinitions.Add(new(){Width=new GridLength(width,GridUnitType.Star)});
        void Cell(int row,int column,string text,string? unit=null,bool heading=false)
        {
            var block=new TextBlock{Margin=new Thickness(8,4,8,4),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};block.Inlines.Add(text);
            if(heading)block.Style=(Style)FindResource("Label");else if(!string.IsNullOrEmpty(unit))block.Inlines.Add(new System.Windows.Documents.Run("  "+unit){Foreground=Tone("TextMuted")});
            Grid.SetRow(block,row);Grid.SetColumn(block,column);grid.Children.Add(block);
        }
        var shown=places.Take(4).ToArray();
        for(var i=0;i<=shown.Length;i++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        Cell(0,0,"PAST RUNS",heading:true);Cell(0,1,"CURRENT GAME",heading:true);Cell(0,2,"DISPLAYED VALUES",heading:true);
        foreach(var (place,index) in shown.Select((x,i)=>(x,i+1)))
        {
            var a=RunEvidence.At(now,place);var b=RunEvidence.At(next,place);Cell(index,0,place);Cell(index,1,a.Headline,a.Unit);Cell(index,2,b.Headline,b.Unit);
        }
        panel.Children.Add(grid);
        var note=((now.Concat(next).Any(x=>x.Run!.Mode!="FLAT")?"Headset FPS is not measured. GPU memory is for the whole GPU. ":"")+BuildNote(now.Concat(next))).Trim();
        if(note.Length>0)panel.Children.Add(new TextBlock{Text=note,Style=(Style)FindResource("Muted"),Margin=new Thickness(8,4,0,0)});
        if(places.Length>shown.Length)panel.Children.Add(new TextBlock{Text=$"{places.Length-shown.Length} more in Performance.",Style=(Style)FindResource("Muted"),Margin=new Thickness(8,4,0,0)});
        return panel;
    }

    bool ReviewSave(FileSet before,FileSet after,string name,string mode,string notes,string baseline,bool update=false,byte[]? definitions=null)
    {
        var changes=ChangeReview.Between(before,after).ToList();
        foreach(var (field,oldValue,newValue) in new[]{("Name",update?selected?.Name??"":"— new preset",name),("Mode",update?selected?.Mode??"":"",mode),("Notes",update?selected?.Notes??"":"",notes)})
            if(oldValue!=newValue)changes.Add(new("Preset metadata",field,oldValue,newValue));
        return CreateChangeReview(changes,"REVIEW / SAVE PRESET",name,baseline,"TO SAVE",update?"Update preset":"Save preset","Saves to your preset library only. Game settings are unchanged. Cancel returns to your draft.",definitions).ShowDialog()==true;
    }

    static string Readable(SettingDiff change,string value,byte[] defs)=>SettingsInventory.FormatValue(SettingReference.Field(change.Path),value,defs.Length>0?XmlIO.Read(defs).Root:null,change.File.EndsWith(".fxcfg")||change.File is "Settings.xml" or "DisplaySettings.xml");
    Window CreateChangeReview(IReadOnlyList<SettingDiff> changes,string heading,string name,string beforeLabel,string afterLabel,string action,string explanation,byte[]? definitions=null,UIElement? evidence=null)
    {
        var window=Dialog("Review changes",1040,650);window.Name="ChangeReviewWindow";var panel=new DockPanel{Margin=new Thickness(24)};window.Content=panel;
        var header=new StackPanel{Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        header.Children.Add(new TextBlock{Text=heading,Foreground=(System.Windows.Media.Brush)FindResource("Amber"),FontSize=20});
        header.Children.Add(new TextBlock{Text=name,Margin=new Thickness(0,8,0,8)});
        var fileChanges=changes.Count(c=>c.File!="Preset metadata");
        header.Children.Add(new TextBlock{Text=(fileChanges==0?"No graphics file changes. ":$"{fileChanges} file/setting changes across {changes.Where(c=>c.File!="Preset metadata").Select(c=>c.File).Distinct().Count()} file(s). ")+explanation,Style=(Style)FindResource("Muted")});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
        actions.Children.Add(new Button{Content="Cancel",IsCancel=true,IsDefault=true});var applyButton=new Button{Name="ConfirmChanges",Content=action,Style=(Style)FindResource("Primary")};applyButton.Click+=(_,_)=>window.DialogResult=true;actions.Children.Add(applyButton);
        if(evidence!=null){DockPanel.SetDock(evidence,Dock.Bottom);panel.Children.Add(evidence);}
        string Display(SettingDiff change,string value)
        {
            if(change.File=="Preset metadata")return value;
            var readable=Readable(change,value,definitions??selectedDefinitions);return readable==value?value:readable+"\nRaw: "+value;
        }
        var table=new DataGrid{IsReadOnly=true,ItemsSource=changes.Select(c=>new{Setting=SettingsInventory.Label(SettingReference.Field(c.Path))+"\n"+c.File+"\n"+c.Path,Current=Display(c,c.Before),Preset=Display(c,c.After)}),CanUserReorderColumns=false};panel.Children.Add(table);
        foreach(var (label,field,width) in new[]{("SETTING / FILE","Setting",2d),(beforeLabel,"Current",1d),(afterLabel,"Preset",1d)})table.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(field),Width=new DataGridLength(width,DataGridLengthUnitType.Star),ElementStyle=(Style)FindResource("CellText")});
        return window;
    }
}
