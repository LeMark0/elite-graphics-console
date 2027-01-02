using System.IO;
using System.Windows;
using System.Windows.Controls;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App;

/// <summary>Versions of one document: see what changed, compare any two, restore one as the newest or copy it. Each editor gives its own source.</summary>
public partial class HistoryWindow : Window
{
    readonly IHistorySource source;IReadOnlyList<HistoryEntry> entries=[];bool filling;
    internal HistoryWindow(IHistorySource source){this.source=source;InitializeComponent();Fill();Loaded+=(_,_)=>FocusRow(VersionsPart.IsChecked==true?VersionList:RemovedList);}
    internal static void Open(DependencyObject from,IHistorySource source,bool removed=false)
    {
        var window=new HistoryWindow(source){Owner=GetWindow(from)};if(removed)window.ShowPart(false);window.ShowDialog();
    }
    /// <summary>A version that is damaged, gone or changed by another copy of the app. It is said and left alone.</summary>
    internal static bool IsExpected(Exception ex)=>ex is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or KeyNotFoundException or System.Xml.XmlException or System.Text.Json.JsonException;

    HistoryEntry? Chosen=>VersionList.SelectedItem as HistoryEntry;
    void Fill()
    {
        filling=true;
        entries=source.Name.Length==0?[]:source.Entries();var removed=source.Removed();
        DocumentName.Text=source.Name.Length>0?source.Name:"Removed "+source.Kind+"s";About.Text=source.Name.Length>0?source.About:"";DamagedText.Text=source.Damaged;
        VersionList.ItemsSource=entries;RemovedList.ItemsSource=removed;RemovedPart.Content=removed.Count==0?"Removed":$"Removed  {removed.Count}";
        CopyButton.Content=$"Copy to a new {source.Kind}…";filling=false;VersionList.SelectedIndex=entries.Count>0?0:-1;RemovedList.SelectedIndex=removed.Count>0?0:-1;Parts.Visibility=Shown(source.Name.Length>0);ShowPart(source.Name.Length>0);
    }
    static Visibility Shown(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    void FocusRow(ListBox list){list.UpdateLayout();if(list.SelectedItem!=null&&list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListBoxItem row)row.Focus();else CloseButton.Focus();}
    void Part_Click(object sender,RoutedEventArgs e)=>ShowPart(ReferenceEquals(sender,VersionsPart));
    void ShowPart(bool versions)
    {
        VersionsPart.IsChecked=versions;RemovedPart.IsChecked=!versions;VersionList.Visibility=Shown(versions&&entries.Count>0);RemovedList.Visibility=Shown(!versions&&RemovedList.Items.Count>0);
        EmptyText.Text=versions?entries.Count==0?"Nothing has been saved yet.":"":RemovedList.Items.Count==0?$"No {source.Kind} was removed.":"";
        Against.Visibility=Changes.Visibility=CopyButton.Visibility=RestoreButton.Visibility=ExtraButton.Visibility=Shown(versions);BringBackButton.Visibility=Shown(!versions&&RemovedList.Items.Count>0);SameText.Text="";
        if(versions)ShowVersion();else ShowRemoved();
    }

    void Version_Selected(object sender,SelectionChangedEventArgs e){if(!filling)ShowVersion();}
    void ShowVersion()
    {
        if(VersionsPart.IsChecked!=true)return;
        if(Chosen is not {} entry){Against.Visibility=Changes.Visibility=CopyButton.Visibility=RestoreButton.Visibility=ExtraButton.Visibility=Visibility.Collapsed;Consequence.Text="";return;}
        // An older version stands against the newest state, which is what restoring would change. The newest stands against the one before.
        var others=entries.Where(x=>x!=entry).ToArray();filling=true;AgainstBox.ItemsSource=others;AgainstBox.SelectedItem=others.FirstOrDefault(source.CanRead)??others.FirstOrDefault();filling=false;var whole=source.CanRead(entry);
        Against.Visibility=Shown(others.Length>0);AgainstText.Text=$"{entry.Title} compared with";
        var why=source.CannotRestore(entry);RestoreButton.Content="Restore "+entry.Title;RestoreButton.Visibility=Shown(!entry.IsNow);RestoreButton.IsEnabled=whole&&why==null;CopyButton.Visibility=Shown(!entry.IsNow);CopyButton.IsEnabled=ExtraButton.IsEnabled=whole;
        var extra=source.Extra(entry);ExtraButton.Visibility=Shown(extra!=null);ExtraButton.Content=extra?.Verb;ExtraButton.Style=(Style)FindResource(entry.IsNow?"Primary":typeof(Button));
        Consequence.Text=!whole?"This version is damaged. It was left as it is, and the others can still be used.":why??(entry.IsNow?"":(entry.Warning.Length>0?entry.Warning+" ":"")+$"Restoring makes a new version with these values. The later ones stay, and Elite’s files are not touched.");
        ShowChanges();
    }
    void Against_Changed(object sender,SelectionChangedEventArgs e){if(!filling)ShowChanges();}
    void ShowChanges()
    {
        SameText.Text="";Changes.ItemsSource=null;Changes.Visibility=Visibility.Collapsed;
        if(Chosen is not {} entry)return;
        if(AgainstBox.SelectedItem is not HistoryEntry other){SameText.Text="There is no other version to compare with yet.";return;}
        try
        {
            var rows=source.Between(other,entry);Changes.Columns[1].Header=other.Title;Changes.Columns[2].Header=entry.Title;Changes.ItemsSource=rows;
            Changes.Visibility=Shown(rows.Count>0);if(rows.Count==0)SameText.Text="Both have the same values.";
        }
        catch(Exception ex) when(IsExpected(ex)){SameText.Text=$"{(source.CanRead(entry)?other.Title:entry.Title)} is damaged, so there is nothing to compare. {ex.Message}";}
    }
    void Removed_Selected(object sender,SelectionChangedEventArgs e){if(!filling)ShowRemoved();}
    void ShowRemoved(){if(RemovedPart.IsChecked==true)Consequence.Text=RemovedList.SelectedItem is RemovedEntry entry?$"{entry.Name} comes back with all its versions. It is not put to use, and Elite’s files are not touched.":"";}

    void Restore_Click(object sender,RoutedEventArgs e){if(Chosen is {} entry)Do(()=>source.Restore(entry));}
    void Copy_Click(object sender,RoutedEventArgs e){if(Chosen is {} entry)Do(()=>source.Copy(entry));}
    void Extra_Click(object sender,RoutedEventArgs e){if(Chosen is {} entry&&source.Extra(entry) is {} extra)Do(extra.Act);}
    void BringBack_Click(object sender,RoutedEventArgs e){if(RemovedList.SelectedItem is RemovedEntry entry)Do(()=>source.BringBack(entry));}
    /// <summary>Done: back to the editor, which shows the result. A failure stays here with its reason, over a list read again.</summary>
    void Do(Func<bool> act)
    {
        try{if(act()&&IsVisible)DialogResult=true;}
        catch(Exception ex) when(IsExpected(ex)){var versions=VersionsPart.IsChecked==true;var at=versions?VersionList.SelectedIndex:0;Fill();if(!versions)ShowPart(false);else if(at>=0&&at<entries.Count)VersionList.SelectedIndex=at;Consequence.Text="Nothing was changed. "+(ex is StaleProfileException?"Another copy of this console changed it. It was read again.":ex.Message);}
    }
}
