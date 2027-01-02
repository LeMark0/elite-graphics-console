using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>The device list. The panel goes through this console, a stick or throttle talks to Elite directly, so each kind has its own page and nothing else in common here.</summary>
public partial class CockpitView
{
    DeviceFamily? hotas;bool flightOpen;
    internal sealed record SetupChoice(string Id,string Name){public override string ToString()=>Name;}

    void StartHotas(){var finder=new InputFinder(sources.Inputs,TimeProvider.System);finder.Changed+=()=>Dispatcher.BeginInvoke(Hotas.ShowPressing);Hotas.Changed+=RenderHotasRail;Hotas.Start(new HotasLink(store,sources.Map,finder),host);}
    void Device_Click(object sender,RoutedEventArgs e)=>ShowDevice(ReferenceEquals(sender,X56Device)?DeviceFamily.X56:ReferenceEquals(sender,X52Device)?DeviceFamily.X52:null);
    void ShowDevice(DeviceFamily? next)
    {
        if(next==null)Hotas.StopPressing();hotas=next;ShowPages();
        if(next is {} family)Hotas.Show(family);else Render();
        RenderHotasRail();
    }
    void ShowPages(){Flight.Visibility=Shown(hotas==null&&flightOpen);Editor.Visibility=Shown(hotas==null&&!flightOpen);Hotas.Visibility=Shown(hotas!=null);PanelRail.Visibility=Shown(hotas==null);HotasRail.Visibility=Shown(hotas!=null);}
    void RenderHotasRail()
    {
        if(rendering)return;
        rendering=true;
        try
        {
            hotas=Hotas.IsShown?Hotas.Family:hotas;PanelDevice.IsChecked=hotas==null;X56Device.IsChecked=hotas==DeviceFamily.X56;X52Device.IsChecked=hotas==DeviceFamily.X52;
            X56Note.Text=Hotas.Note(DeviceFamily.X56);X52Note.Text=Hotas.Note(DeviceFamily.X52);X52Name.Text=Hotas.NameOf(DeviceFamily.X52);
            if(hotas==null)return;
            var map=Hotas.Map;var choices=map.Presets.Where(x=>x.State==ReadState.Ready).Select(x=>x.Name).ToArray();
            PresetBox.Visibility=Shown(choices.Length>1);PresetName.Visibility=Shown(choices.Length<=1);PresetName.Text=map.PresetName.Length>0?map.PresetName:"Not read";
            if(choices.Length>1){if(PresetBox.ItemsSource is not string[] shown||!shown.SequenceEqual(choices))PresetBox.ItemsSource=choices;PresetBox.SelectedItem=map.PresetName;}
            PresetNote.Text=map.Presets.FirstOrDefault(x=>x.Name==map.PresetName) is {} use&&map.Presets.Count>1?"Elite uses it for "+string.Join(", ",use.Sections.Select(InputWords.Section))+".":"";if(map.NotRead.Count>0)PresetNote.Text+=(PresetNote.Text.Length>0?" ":"")+$"Not readable: the preset for {string.Join(", ",map.NotRead.Select(InputWords.Section))}.";
            var setups=Hotas.Setups;SetupPart.Visibility=Shown(setups.Count>1);
            if(setups.Count>1){var names=setups.Select(x=>new SetupChoice(x.Id,HotasView.NameOf(x))).ToArray();if(SetupBox.ItemsSource is not SetupChoice[] old||!old.SequenceEqual(names))SetupBox.ItemsSource=names;SetupBox.SelectedItem=names.FirstOrDefault(x=>x.Id==Hotas.SetupId);}
            var rows=Hotas.KeptRows;KeptList.Fill(rows);KeptList.SelectedItem=null;KeptTitle.Visibility=ReviewButton.Visibility=Shown(rows.Count>0||Hotas.CanUndo);
            var copy=Hotas.WaitingCopy;ReviewButton.Content=rows.Count==0||copy.Length>0?"The written copy":rows.Count==1?"Review 1 change":$"Review {rows.Count} changes";KeptNote.Text=copy.Length>0?$"Written. Choose {copy} in Elite.":rows.Count==0?"Nothing changed here yet. Elite keeps reading its own preset.":"Not in Elite yet. Review writes them into a separate copy.";
        }
        finally{rendering=false;}
    }
    void Preset_Changed(object sender,SelectionChangedEventArgs e){if(rendering||PresetBox.SelectedItem is not string choice)return;Hotas.UsePreset(choice);RenderHotasRail();}
    void Setup_Changed(object sender,SelectionChangedEventArgs e){if(rendering||SetupBox.SelectedItem is not SetupChoice choice||choice.Id==Hotas.SetupId)return;Hotas.UseSetup(choice.Id);RenderHotasRail();}
    void RemoveSetup_Click(object sender,RoutedEventArgs e){Hotas.RemoveSetup();RenderHotasRail();}
    void Kept_Selected(object sender,SelectionChangedEventArgs e){if(rendering||KeptList.SelectedItem is not KeptRow row)return;Hotas.ShowKept(row);RenderHotasRail();}
    void Review_Click(object sender,RoutedEventArgs e){Hotas.OpenReview();RenderHotasRail();}
}
