using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Keys = System.Windows.Forms.Keys;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    // These commands belong to the dashboard window. Only in-game presets use RegisterHotKey.
    internal sealed class AppCommand
    {
        internal readonly string Id, Caption;
        internal readonly Keys Default;
        AppCommand(string id, string caption, Keys key=Keys.None)
        {
            Id=id;
            Caption=caption;
            Default=key;
        }

        const Keys C=Keys.Control, S=Keys.Shift;
        internal static readonly AppCommand[] All = {
            new AppCommand("NewGame","AddGame",C|Keys.N),
            new AppCommand("NewLook","AddPreset",C|S|Keys.N),
            new AppCommand("Duplicate","DuplicatePreset",C|Keys.D),
            new AppCommand("Settings","Settings",Keys.F1),
            new AppCommand("EditGame","EditGame",C|Keys.E),
            new AppCommand("RemoveGame","RemoveGame"),
            new AppCommand("Rename","RenamePreset",Keys.F2),
            new AppCommand("RemoveLook","RemovePreset"),
            new AppCommand("Bind","Bind",C|Keys.K),
            new AppCommand("Import","Import",C|Keys.I),
            new AppCommand("Export","Export",C|S|Keys.E),
            new AppCommand("Screen","Target",C|Keys.M),
            new AppCommand("Reset","ResetColors",C|Keys.R),
            new AppCommand("Enabled","AutoApply",C|S|Keys.A),
            new AppCommand("KeysOn","KeysOn",C|S|Keys.K),
            new AppCommand("Brightness","Brightness",C|Keys.D1),
            new AppCommand("Contrast","Contrast",C|Keys.D2),
            new AppCommand("Gamma","Gamma",C|Keys.D3),
            new AppCommand("Saturation","Saturation",C|Keys.D4),
            new AppCommand("Language","Language",C|Keys.L),
            new AppCommand("Update","CheckUpdates",C|Keys.U),
            new AppCommand("Minimize","Minimize"),
            new AppCommand("Hide","Hide",C|Keys.H)
        };

        internal static bool Allowed(Keys key)
        {
            if (key==Keys.None) return true;
            var code=key & Keys.KeyCode;
            if (!KeyChord.Valid(key) || code==Keys.Tab || code==Keys.Space || code==Keys.Enter ||
                key==(Keys.Control|Keys.Escape) || key==(Keys.Control|Keys.Shift|Keys.Escape)) return false;
            return (key & (Keys.Control|Keys.Alt))!=0 || (code>=Keys.F1 && code<=Keys.F11);
        }

        internal static Dictionary<string,int> Resolve(Dictionary<string,int> saved)
        {
            var keys=new Dictionary<string,int>();
            var taken=new HashSet<Keys>();
            foreach (var item in All)
            {
                var key=saved!=null && saved.TryGetValue(item.Id,out int value) ? (Keys)value : item.Default;
                if (!Allowed(key) || (key!=Keys.None && !taken.Add(key))) key=Keys.None;
                keys[item.Id]=(int)key;
            }
            return keys;
        }
    }

    internal sealed partial class Dashboard
    {
        Dictionary<string,int> draftKeys;
        readonly Dictionary<string,Button> keyButtons=new Dictionary<string,Button>();
        string recording;
        Control CommandTarget(string id)
        {
            int index=Array.IndexOf(ColorKeys,id);
            if (index>=0) return switches[index];
            if (id=="NewGame" && data.Current==null) return Btn("FirstGame");
            return Find<Control>(id);
        }

        string WithKey(string id,string text)
        {
            var key=(Keys)data.appKeys[id];
            return key==Keys.None ? text : text+"    "+KeyChord.Label(key);
        }

        void RefreshAppHints()
        {
            foreach (var command in AppCommand.All)
            {
                var target=CommandTarget(command.Id);
                string description=T(command.Caption);
                if (command.Id=="Duplicate") description=T("DuplicateHint");
                if (command.Id=="NewLook") description=T("AddPresetHelp");
                if (Array.IndexOf(ColorKeys,command.Id)>=0) description+="\n"+T("EffectHelp");
                target.ToolTip=WithKey(command.Id,description);
                var chord=(Keys)data.appKeys[command.Id];
                AutomationProperties.SetAcceleratorKey(target,chord==Keys.None ? "" : KeyChord.Label(chord));
            }
            // Both entry points share one assignment when the game list changes.
            foreach (string id in new[] { "NewGame","FirstGame" })
                Btn(id).ToolTip=WithKey("NewGame",T("AddGame"));
            if (data.Current!=null) ScreenLabel();
            RefreshUpdateLanguage();
        }

        bool InvokeAppKey(Keys chord,bool repeat)
        {
            if (InDialog || chord==Keys.None || Keyboard.FocusedElement is TextBox ||
                Find<ComboBox>("Language").IsDropDownOpen) return false;
            var command=AppCommand.All.FirstOrDefault(c=>data.appKeys[c.Id]==(int)chord);
            if (command==null) return false;
            var target=CommandTarget(command.Id);
            if (repeat || !target.IsVisible || !target.IsEnabled) return true;
            if (target is ComboBox combo)
            {
                combo.Focus();
                combo.IsDropDownOpen=true;
            }
            else
            {
                if (target is CheckBox toggle) toggle.IsChecked=toggle.IsChecked!=true;
                target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
            return true;
        }

        void UpdateKeyRows()
        {
            foreach (var command in AppCommand.All)
            {
                var button=keyButtons[command.Id];
                var key=(Keys)draftKeys[command.Id];
                button.Content=recording==command.Id ? T("KeyPrompt") : KeyChord.Label(key);
                button.Background=ColorOf(recording==command.Id ? "EV.Tint" : "EV.Control");
                button.ToolTip=T("PressKey",T(command.Caption));
                AutomationProperties.SetName(button,T(command.Caption)+"  "+button.Content);
            }
            Label("ShortcutHint").Foreground=ColorOf("EV.Secondary");
            Label("ShortcutHint").Visibility=VisibleIf(recording!=null);
            Label("ShortcutHint").Text=recording==null ? "" : T("RecordHint");
            RefreshPending();
        }

        void EndRecording()
        {
            if (recording==null) return;
            recording=null;
            UpdateKeyRows();
        }

        void AssignAppKey(Keys chord)
        {
            var other=AppCommand.All.FirstOrDefault(c=>c.Id!=recording && chord!=Keys.None && draftKeys[c.Id]==(int)chord);
            if (other!=null || !AppCommand.Allowed(chord))
            {
                Label("ShortcutHint").Text=other==null ? T("RecordHint") : T("KeyTaken",T(other.Caption));
                Label("ShortcutHint").Foreground=ColorOf("EV.Red");
                return;
            }
            draftKeys[recording]=(int)chord;
            EndRecording();
        }

        void ShowAppKeys()
        {
            recording=null;
            draftKeys=new Dictionary<string,int>(data.appKeys);
            var list=Find<StackPanel>("CommandRows");
            list.Children.Clear();
            keyButtons.Clear();
            foreach (var command in AppCommand.All)
            {
                var row=Columns(46,0,219,40);
                var caption=Text(T(command.Caption));
                caption.ToolTip=caption.Text;
                var assign=new Button { Height=34, Padding=new Thickness(6,0,6,0) };
                keyButtons.Add(command.Id,assign);
                assign.Click+=(s,e)=>{
                    assign.Focus();
                    recording=recording==command.Id ? null : command.Id;
                    UpdateKeyRows();
                };
                assign.LostKeyboardFocus+=(s,e)=>{ if (recording==command.Id) EndRecording(); };
                var clear=new Button { Style=(Style)Root.Resources["iconButton"], Content=Root.Resources["UnbindIcon"],
                    ToolTip=T("Unbind"),HorizontalAlignment=HorizontalAlignment.Right };
                AutomationProperties.SetName(clear,T("Unbind")+"  "+caption.Text);
                clear.Click+=(s,e)=>{
                    recording=null;
                    draftKeys[command.Id]=(int)Keys.None;
                    UpdateKeyRows();
                };
                Put(row,caption,assign,clear);
                list.Children.Add(row);
            }
            Find<ScrollViewer>("CommandScroll").ScrollToTop();
            UpdateKeyRows();
        }
    }
}
