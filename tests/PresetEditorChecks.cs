using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Keys = System.Windows.Forms.Keys;
using static EasyVibrance.Checks;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        internal void CheckPresetEditors(string code,string path,Action<string> shot)
        {
            Assert(preview,"display fixtures only run in preview");
            var savedDisplays=monitors;
            int selected=data.selectedGame;
            data.selectedGame=0;
            var game=data.Current;
            var look=game.Active;
            var original=look.monitors;
            monitors=new[] {
                new MonitorInfo { Number=1,Id="display-a",Device="DISPLAY1",Primary=true,Resolution="2560 × 1440" },
                new MonitorInfo { Number=2,Id="display-b",Device="DISPLAY2",Resolution="1920 × 1080" },
                new MonitorInfo { Number=3,Id="display-c",Device="DISPLAY3",Resolution="3840 × 2160" }
            };
            void Click(string name) => Btn(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void Capture(string name)
            {
                shot(name+"-"+code);
                Assert(Find<Border>("EditorPanel").IsVisible && Find<ScrollViewer>("EditorBody").ScrollableHeight==0,
                    name+" fits "+code);
            }
            var list=Find<StackPanel>("MonitorRows");
            Grid RowAt(int i) => (Grid)((Border)list.Children[i]).Child;
            ComboBox Source(int i) => (ComboBox)((Grid)RowAt(i).Children[2]).Children[1];
            void Toggle(int i)
            {
                var toggle=(CheckBox)RowAt(i).Children[3];
                toggle.IsChecked=toggle.IsChecked!=true;
                toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
            try
            {
                DrawGames();
                if (code=="ko") CheckMotion(shot,Toggle);
                var save=Btn("EditorSubmit");
                int count=game.presets.Count;
                Click("NewLook");
                Capture("preset-add");
                Assert(!Label("NameCount").IsVisible && !Label("PresetHint").IsVisible &&
                    (string)save.ToolTip==T("AddPresetHelp"),"preset preview replaces default explanation "+code);
                Assert(PresetInput.Text==T("FreshPreset") && Label("PreviewKey").Text==KeyChord.Label(game.NextPresetKey()),
                    "new preset shows next shortcut");
                PresetInput.Text=new string('n',PresetInput.MaxLength-10);
                Assert(Label("NameCount").IsVisible,"show name limit near the maximum");
                PresetInput.Text="  ";
                Assert(!save.IsEnabled && Label("Error").Text==T("NameRequired"),"empty preset name blocked");
                PresetInput.Text=" "+look.name+" ";
                Assert(!save.IsEnabled && Label("Error").Text==T("NameTaken"),"duplicate name blocked before save");
                PresetInput.Text="Evening";
                Assert(save.IsEnabled && Label("Error").Text=="","corrected name enables submission");
                Click("EditorCancel");
                Click("Duplicate");
                Capture("preset-copy");
                Assert(Label("PreviewName").Text.Contains(look.name) && Label("EffectCount").Text==T("ActiveCount",4),
                    "duplicate preview matches source");
                var destination=data.games[1];
                var previous=destination.Active;
                int before=destination.presets.Count;
                Assert(CopyGame.IsVisible && PresetTarget==game,"copy starts in the current game");
                DiagnosticChecks.WaitFor(()=>CopyGame.IsLoaded && CopyGame.ActualWidth>0,"game selector loaded");
                CopyGame.IsDropDownOpen=true;
                var choices=(Popup)CopyGame.Template.FindName("PART_Popup",CopyGame);
                DiagnosticChecks.WaitFor(()=>choices.IsOpen && choices.Child.IsVisible &&
                    choices.Child.RenderSize.Height>0 && CopyGame.Items.Count==data.games.Count,"game choices open");
                look.monitors=original.Copy();
                look.monitors.screens.Add(new MonitorRule { id="opted-in",hdrCompatibility=true });
                CopyGame.SelectedIndex=1;
                CopyGame.IsDropDownOpen=false;
                Assert(Label("PresetHint").IsVisible && Label("PresetHint").Text.Contains(T("CopyHdrOff")),"explain HDR permission reset before copying");
                look.monitors=original;
                var suggestion=destination.SuggestedName(look.name,80);
                Assert(save.IsEnabled && PresetInput.Text==suggestion &&
                    Label("PreviewKey").Text==KeyChord.Label(destination.NextPresetKey()),"preview uses destination names and keys");
                Capture("preset-to-game");
                PresetInput.Text=" "+previous.name+" ";
                Assert(!save.IsEnabled && Label("Error").Text==T("NameTaken"),"destination collision blocks copy");
                PresetInput.Text="Custom copy";
                CopyGame.SelectedIndex=0;
                CopyGame.SelectedIndex=1;
                Assert(!Label("PresetHint").IsVisible,"destination warning clears after source changes");
                Assert(PresetInput.Text=="Custom copy" && save.IsEnabled,"target change preserves typed name");
                Click("EditorClose");
                Assert(game.presets.Count==count && game.Active==look && destination.presets.Count==before &&
                    CopyGame.Items.Count==0,"cancel leaves both games unchanged and releases game rows");
                Click("Duplicate");
                Assert(PresetTarget==game,"reopen defaults to the current game");
                CopyGame.SelectedIndex=1;
                Click("EditorSubmit");
                var saved=Library.Open(path);
                Assert(!InDialog && data.Current==game && game.Active==look && destination.Active==previous &&
                    destination.presets.Count==before+1 && saved.games[1].presets[before].name==suggestion &&
                    saved.games[1].presets[before].gamma==look.gamma && Label("Status").Text==T("CopyDone",destination.title),
                    "copy to another game saves without changing active presets "+code);
                destination.presets.RemoveAt(before);
                data.Write(path);

                Click("Bind");
                Capture("preset-key");
                Assert(!Label("SavedKey").IsVisible,"avoid repeating unchanged chord");
                Assert(!save.IsEnabled && Find<WrapPanel>("KeyCaps").Children.Count==5,"saved chord has three keycaps");
                capture(game.presets[0].Shortcut);
                Assert(!save.IsEnabled && Label("Error").Text.Contains(game.presets[0].name),"conflicting preset is named");
                if (code=="ko") shot("preset-conflict");
                capture(Keys.Alt|Keys.F4);
                Assert(!save.IsEnabled && Label("Error").Text==T("Reserved"),"reserved shortcut blocked");
                Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(Window),
                    Environment.TickCount,Key.F7) { RoutedEvent=Keyboard.PreviewKeyDownEvent });
                Assert(save.IsEnabled && Label("Error").Text=="" && Label("SavedKey").IsVisible,"new chord shows saved comparison");
                Click("EditorCancel");
                Assert(look.Shortcut==(Keys.Control|Keys.Shift|Keys.F8),"cancel keeps original preset shortcut");

                Click("Screen");
                Assert(!Label("TargetCount").IsVisible && (string)Find<RadioButton>("PrimaryOnly").ToolTip==T("PrimaryHint"),
                    "primary choice carries contextual help "+code);
                Assert(list.Children.Count==3 && !Source(0).IsVisible,"primary mode shows display context");
                Find<RadioButton>("PickDisplays").IsChecked=true;
                Toggle(0);
                Assert(!save.IsEnabled && Label("Error").Text==T("SelectOne"),"no targets cannot be saved");
                Toggle(0);
                Toggle(1);
                var source=Source(1);
                // Switching modes creates new WPF rows. Wait for Loaded before asking a ComboBox to open.
                DiagnosticChecks.WaitFor(()=>source.IsLoaded && source.IsVisible && source.ActualWidth>0,
                    "monitor preset selector is ready");
                var popup=(Popup)source.Template.FindName("PART_Popup",source);
                source.IsDropDownOpen=true;
                DiagnosticChecks.WaitFor(()=>source.IsDropDownOpen && popup.IsOpen && popup.Child.IsVisible &&
                    popup.Child.RenderSize.Height>0 && source.Items.Count==game.presets.Count,"per-monitor preset choices open");
                source.SelectedIndex=0;
                source.IsDropDownOpen=false;
                Capture("preset-monitors");
                Assert(save.IsEnabled && !Source(2).IsVisible && Label("TargetCount").IsVisible && Label("TargetCount").Text.Contains("2 / 3"),
                    "two selected displays and one excluded");
                Click("EditorCancel");
                Assert(look.monitors==original && original.mode==MonitorPlan.Primary,"cancel leaves monitor plan untouched");

                modes[monitors[0]]=ColorMode.Hdr;
                vendors[monitors[0]]="NVIDIA";
                Click("Screen");
                CheckBox Trial() => (CheckBox)((Grid)RowAt(0).Children[4]).Children[1];
                Assert(Trial().IsChecked==false && RowAt(1).Children.Count==4,"HDR is opt-in on the identified monitor");
                Trial().IsChecked=true;
                Trial().RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Capture("preset-hdr");
                Click("EditorCancel");
                Assert(original.Find("display-a")==null,"cancel discards HDR permission");
                Click("Screen");
                Trial().IsChecked=true;
                Trial().RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Click("EditorSubmit");
                var savedPlan=Library.Open(path).Current.Active.monitors;
                Assert(savedPlan.mode==MonitorPlan.Primary && savedPlan.Find("display-a").hdrCompatibility &&
                    savedPlan.Find("display-b")==null,"save HDR only on selected primary display "+code);
                look.monitors=original;
                modes.Remove(monitors[0]);
                vendors.Remove(monitors[0]);
                data.Write(path);

                if (code=="ko")
                {
                    look.monitors=new MonitorPlan { mode=MonitorPlan.Selected };
                    look.monitors.screens.Add(new MonitorRule { id="offline",label="DISPLAY4",preset=game.presets[0].name });
                    Click("Screen");
                    Assert(list.Children.Count==4 && save.IsEnabled,"disconnected monitor selection retained");
                    Toggle(0);
                    Toggle(1);
                    Source(1).SelectedIndex=0;
                    Click("EditorSubmit");
                    var restored=Library.Open(path).Current;
                    var plan=restored.Active.monitors;
                    Assert(plan.screens.Count==3 && plan.Find("offline").preset==game.presets[0].name &&
                        plan.Resolve(restored,monitors[0])==restored.Active && plan.Resolve(restored,monitors[1])==restored.presets[0] &&
                        plan.Resolve(restored,monitors[2])==null,"monitor assignments and offline rule survive reload");
                }
            }
            finally
            {
                if (InDialog) CloseDialog();
                look.monitors=original;
                monitors=savedDisplays;
                data.selectedGame=selected;
                DrawGames();
                if (code=="ko") data.Write(path);
            }
        }
    }
}
