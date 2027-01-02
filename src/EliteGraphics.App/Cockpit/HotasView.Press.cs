using System.Windows;
using System.Windows.Controls;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>Find by pressing: what Windows reported, what the preset says and what Elite does are three facts, and the last one is never claimed.</summary>
public partial class HotasView
{
    bool pressing;string? pressed;
    /// <summary>The control of the signal Windows reported. It does not depend on the preset, which may not name this device.</summary>
    DeviceInput? heard;
    /// <summary>What this search was started for. Its reports mean nothing on another controller.</summary>
    (string Model,DeviceKey? Key) listened;
    void Press_Click(object sender,RoutedEventArgs e)
    {
        if(key==null&&candidates.Count==0&&family==DeviceFamily.X52){whole=false;Render();host.Say("Choose your X52 first.");return;}
        pick=null;looked=null;apart=null;choosing=false;lookup="";others=false;pressed=null;heard=null;pressing=true;listened=(device.Id,key);link.Finder.Start(device);Render();PressStop.Focus();
    }
    void PressStop_Click(object sender,RoutedEventArgs e){StopPressing();Render();PressButton.Focus();}
    void PressMain_Click(object sender,RoutedEventArgs e)
    {
        if(link.Finder.Now.State==FinderState.Seen){StopPressing();opened=true;Render();FocusSpot();return;}
        pressed=null;others=false;link.Finder.Retry();
    }
    /// <summary>Ends with the page, the device or the window. Nothing listens in the background.</summary>
    internal void StopPressing(){if(!pressing)return;pressing=false;link.Finder.Stop();}
    /// <summary>The finder reports from its own thread. The screen takes the latest state.</summary>
    internal void ShowPressing()
    {
        if(!pressing)return;
        var now=link.Finder.Now;if(listened!=(device.Id,key)||now.DeviceId!=device.Id)return;
        if(now is {State:FinderState.Seen,Token:{} token}&&token!=pressed){Leave();Hear(token);}
        Render();
    }
    /// <summary>The control of a reported signal, as the pilot knows it now.</summary>
    void Hear(string token){pressed=token;heard=device.ByToken(token);if(heard is {Drawn:true})part=heard.Part;at=key==null?null:SpotOf(new InputRef(key,token));others=at!=null&&heard is not {Drawn:true};}
    void RenderPressing()
    {
        var now=link.Finder.Now;var seen=now.State==FinderState.Seen&&now.Token!=null;var name=device.Name;
        PressTitle.Text=now.State switch
        {
            FinderState.Seen=>heard is {} input?$"That is {(input.Label.Length==1?"button ":"")}{input.Label}.":"A signal without a place.",
            FinderState.SeveralAtOnce=>"More than one at once.",FinderState.NoSignal=>"Nothing arrived yet.",FinderState.NotFound=>$"No {name} found.",FinderState.Several=>$"{now.Found} of them are connected.",
            FinderState.Refused=>"The controller did not open.",FinderState.Lost=>"The controller is gone.",FinderState.HeldAtStart=>"Let go first.",FinderState.Off=>"The search has ended.",FinderState.Releasing=>"Still letting go.",_=>"Press the control."
        };
        PressText.Text=now.State switch
        {
            FinderState.Seen=>InputWords.IsAxis(now.Token??"")?"It moved.":now.StillDown?"It is down now.":"It was pressed and let go.",
            FinderState.SeveralAtOnce=>"Press one control on its own.",
            FinderState.NoSignal=>"The console is still listening. Press the control again, or try what is below.",
            FinderState.NotFound=>"Windows does not show it. Check the cable, then try again. You can still choose controls on the drawing.",
            FinderState.Several=>"The console cannot tell which one you mean. Leave one connected and try again.",
            FinderState.Refused=>"Another program may hold it. Close the controller’s own software and its Properties window, then try again.",
            FinderState.Lost=>"It was disconnected while the console listened. Connect it and try again.",
            FinderState.HeldAtStart=>"Down before the console could listen: "+string.Join(", ",now.Held.Select(x=>device.Inputs.FirstOrDefault(y=>y.Token==x)?.Label??InputWords.Token(x)))+". Let go of it, then press the control you look for. If you pressed it only now, press it once more. A lever that rests in one position can stay.",
            FinderState.Off=>"It stops by itself after two minutes. Nothing is listened to now.",
            FinderState.Releasing=>"The driver has not answered the last search yet, and the console opens one controller at a time. This search starts by itself as soon as it does.",
            FinderState.Opening=>$"Opening the {name}.",_=>$"Press or move one control on the {name}. It lights up on the drawing."
        };
        PressFacts.Visibility=Shown(seen);
        if(seen)
        {
            var uses=key==null||at==null?[]:MapEditor.Uses(map,kept,at.Ref);
            PressWindows.Text=now.WindowsButton is {} number?$"Button {number}":InputWords.Token(now.Token!);
            PressPresetLabel.Text="Saved in "+map.PresetName+(uses.Any(x=>x.Changed)?", with your kept changes":"");
            PressPreset.Text=key==null?candidates.Count>0?$"Not known. {Standing.Text} Close this and choose which one is meant.":$"The preset does not name a {name} yet.":uses.Count==0?"Nothing uses "+InputWords.Token(now.Token!)+".":string.Join("\n",uses.Select(x=>$"{TitleOf(x.Id.ActionId)}  ·  {InputWords.Mode(x.Mode)}"));
            PressElite.Text=$"Not known. The console cannot see what Elite hears. It should call this {InputWords.Token(now.Token!)}. Check it in Elite under Options, Controls.";
        }
        const string clutch="the X52 software can make it a clutch that keeps presses from games. That box is Enable Clutch Mode, under Properties, MFD. Latched Clutch Button is another box: it only decides whether the clutch stays on after you let go.";
        var stuck=now.State is FinderState.NoSignal;PressHelp.Text=!stuck?seen&&family==DeviceFamily.X52&&heard?.Id=="I"?"If Elite does not react to this one: "+clutch:"":"•  Close the controller’s Properties window. It can change what other programs receive.\n•  The mouse nub and its button can reach Windows as a mouse. The console does not listen to mice."+
            (family==DeviceFamily.X52&&On==DevicePart.Main?"\n•  Only if it is the i button: "+clutch:"")+"\n•  Or stop here and give the action to another control.";
        PressMain.Visibility=Shown(seen&&key!=null||now.State is FinderState.NotFound or FinderState.Several or FinderState.Refused or FinderState.Lost or FinderState.NoSignal or FinderState.Off);PressMain.Content=seen?"Show what it does":"Try again";PressStop.Content=seen?"Close":"Stop looking";
    }
}
