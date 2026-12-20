using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Keys = System.Windows.Forms.Keys;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        TextBox PresetInput => Find<TextBox>("PresetInput");

        void SetUpPresetEditors()
        {
            Click("IdentifyScreens",Identify);
            Find<RadioButton>("PrimaryOnly").Checked+=(s,e)=>changeMode?.Invoke(MonitorPlan.Primary);
            Find<RadioButton>("AllDisplays").Checked+=(s,e)=>changeMode?.Invoke(MonitorPlan.All);
            Find<RadioButton>("PickDisplays").Checked+=(s,e)=>changeMode?.Invoke(MonitorPlan.Selected);
            Click("ClearPresetKey",()=>{
                capture?.Invoke(Keys.None);
                Find<Border>("KeyCapture").Focus();
            });
            Find<Border>("KeyCapture").MouseLeftButtonDown+=(s,e)=>Find<Border>("KeyCapture").Focus();
            PresetInput.TextChanged+=(s,e)=>ValidatePresetName();
            PresetInput.KeyDown+=(s,e)=>{
                if (e.Key!=Key.Enter || e.IsRepeat || !Btn("EditorSubmit").IsEnabled) return;
                e.Handled=true;
                Btn("EditorSubmit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
        }

        void ValidatePresetName()
        {
            if (page!=DialogPage.Preset || !InDialog) return;
            string name=PresetInput.Text.Trim();
            Label("NameCount").Text=PresetInput.Text.Length+" / "+PresetInput.MaxLength;
            string issue=name.Length==0 ? T("NameRequired") : data.Current.HasPresetName(name) ? T("NameTaken") : "";
            Label("Error").Text=issue;
            Btn("EditorSubmit").IsEnabled=issue.Length==0;
        }

        void AddLook(bool copy)
        {
            var game=data.Current;
            var original=copy ? game.Active : null;
            Open(T(copy ? "DuplicatePreset" : "AddPreset"),DialogPage.Preset);
            SetEditorIcon(copy ? "M9,8 H21 V21 H9 Z M5,16 H3 V3 H15 V5" :
                "M2,7 L12,2 22,7 12,12 Z M2,12 L12,17 15,15.5 M2,17 L12,22 14,21 M19,14 V22 M15,18 H23");
            string stem=copy ? T("CopyName",original.name) : T("FreshPreset");
            PresetInput.Text=game.SuggestedName(stem,PresetInput.MaxLength);
            Btn("EditorSubmit").Content=T(copy ? "Duplicate" : "CreatePreset");
            ValidatePresetName();
            var name=Label("PreviewName");
            name.ToolTip=name.Text=copy ? T("CopySource",original.name) : T("InitialSettings");
            Label("PresetHint").Text=T(copy ? "CopyPresetHelp" : "AddPresetHelp");
            var look=original ?? new Look { effects=0 };
            var plan=look.monitors;
            var summary=Label("PreviewScreens");
            summary.Text=plan.mode==MonitorPlan.Primary ? T("Primary") :
                plan.mode==MonitorPlan.All ? T("AllCount",monitors.Length) : T("ScreenCount",plan.screens.Count);
            summary.ToolTip=plan.mode==MonitorPlan.Selected
                ? String.Join("\n",plan.screens.Select(r=>(r.label ?? r.id)+"  →  "+(r.preset ?? T("OwnColors"))))
                : summary.Text;
            Label("PreviewKey").Text=KeyChord.Label(game.NextPresetKey());
            var effects=Find<UniformGrid>("EffectPreview");
            effects.Children.Clear();
            Label("EffectCount").Text=T("ActiveCount",Enumerable.Range(0,4).Count(look.Uses));
            var values=new[] { look.brightness,look.contrast,look.gamma,look.saturation };
            for (int i=0;i<4;i++)
            {
                var stack=new StackPanel();
                var title=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center };
                var symbol=EffectIcon(i,15);
                symbol.Margin=new Thickness(0,0,6,0);
                title.Children.Add(symbol);
                title.Children.Add(Text(T(ColorKeys[i]),13,"#CDD4E6"));
                stack.Children.Add(title);
                var value=Text(look.Uses(i) ? values[i].ToString(i==3 ? "0" : "0.00",Locale.Culture) : T("Off"),
                    16,look.Uses(i) ? "#F4F6FF" : "#A1ABC4");
                value.Margin=new Thickness(0,7,0,0);
                value.HorizontalAlignment=HorizontalAlignment.Center;
                value.FontWeight=FontWeights.SemiBold;
                stack.Children.Add(value);
                effects.Children.Add(new Border { Child=stack, Margin=new Thickness(4,0,4,0), Padding=new Thickness(0,12,0,12),
                    Background=ColorOf("#1F2637"),CornerRadius=new CornerRadius(9) });
            }
            // A game hotkey can change the active look while this editor is open.
            commitPreset=()=>game.AddPreset(PresetInput.Text,original);
            PresetInput.Focus();
            PresetInput.SelectAll();
        }

        void ShowKeyCaps(Keys key)
        {
            var caps=Find<WrapPanel>("KeyCaps");
            caps.Children.Clear();
            string label=KeyChord.Label(key);
            AutomationProperties.SetName(Find<Border>("KeyCapture"),T("Bind")+"  "+label);
            foreach (var part in label.Split(new[] { " + " },StringSplitOptions.None))
            {
                if (caps.Children.Count!=0) caps.Children.Add(Text("+",19,"#9E94DC"));
                var text=Text(part,20,key==Keys.None ? "#C2CBE3" : "#FAFAFF");
                text.FontWeight=FontWeights.SemiBold;
                text.HorizontalAlignment=HorizontalAlignment.Center;
                caps.Children.Add(new Border { Child=text, MinWidth=56, Height=50, Margin=new Thickness(10,2,10,2),
                    Padding=new Thickness(15,0,15,0), CornerRadius=new CornerRadius(10), Background=ColorOf("#302D50"),
                    BorderThickness=new Thickness(1,1,1,3), BorderBrush=ColorOf("#7566B7") });
            }
        }

        void Bind()
        {
            var game=data.Current;
            var target=game.Active;
            var candidate=target.Shortcut;
            Open(T("Bind"),DialogPage.Shortcut);
            Find<System.Windows.Shapes.Path>("EditorIcon").Data=(Geometry)Modal.Resources["KeyIcon"];
            Label("ShortcutPreset").ToolTip=Label("ShortcutPreset").Text=target.name;
            Label("SavedKey").ToolTip=Label("SavedKey").Text=T("SavedKey",KeyChord.Label(target.Shortcut));
            var note=Label("ShortcutNote");
            note.Text=game.presets.Count<2 ? T("NeedTwo") : !data.hotkeys || !data.autoApply ? T("HotkeysPaused") : "";
            note.Visibility=note.Text.Length==0 ? Visibility.Collapsed : Visibility.Visible;
            capture=chord=>{
                bool valid=KeyChord.Valid(chord);
                var conflict=game.presets.FirstOrDefault(p=>p!=target && chord!=Keys.None && p.Shortcut==chord);
                Label("Error").Text=!valid ? T("Reserved") : conflict!=null ? T("KeyTaken",conflict.name) : "";
                Btn("EditorSubmit").IsEnabled=valid && conflict==null && chord!=target.Shortcut;
                if (!valid) return;
                if (candidate!=chord) Fade(Find<WrapPanel>("KeyCaps"),.6,115);
                candidate=chord;
                ShowKeyCaps(chord);
                Label("CaptureHint").Text=T(chord==Keys.None && target.Shortcut!=Keys.None ? "ClearHint" : "CaptureHint");
                Btn("ClearPresetKey").IsEnabled=chord!=Keys.None;
            };
            capture(candidate);
            commitPreset=()=>{
                if (!Shortcuts.Available(candidate)) throw new ArgumentException(T("KeyUsed"));
                game.Assign(target,candidate);
            };
            Find<Border>("KeyCapture").Focus();
        }
    }
}
