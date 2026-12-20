using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WF = System.Windows.Forms;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        Grid Modal => Find<Grid>("Modal");
        StackPanel Fields => Find<StackPanel>("Fields");
        WrapPanel Actions => Find<WrapPanel>("Actions");
        bool InDialog => Modal.Visibility == Visibility.Visible;
        Border SettingsPanel => Find<Border>("SettingsPanel");
        Action<WF.Keys> capture;
        IInputElement focusBeforeDialog;

        enum DialogPage { Standard, Settings, Game, Update }
        DialogPage page;

        void Open(string title, DialogPage next=DialogPage.Standard)
        {
            if (!InDialog) focusBeforeDialog = Keyboard.FocusedElement;
            capture = null;
            recording=null;
            ClearPicker();
            page=next;
            bool editor=page==DialogPage.Game || page==DialogPage.Update;
            SettingsPanel.Visibility=page==DialogPage.Settings ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("DialogPanel").Visibility=page==DialogPage.Standard ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("EditorPanel").Visibility=editor ? Visibility.Visible : Visibility.Collapsed;
            if (editor)
            {
                bool game=page==DialogPage.Game;
                Find<StackPanel>("GameEditor").Visibility=game ? Visibility.Visible : Visibility.Collapsed;
                Find<StackPanel>("UpdateEditor").Visibility=game ? Visibility.Collapsed : Visibility.Visible;
                Find<System.Windows.Shapes.Path>("EditorIcon").Data=System.Windows.Media.Geometry.Parse(game
                    ? "M6,5 H18 Q21,5 22,12 L23,17 Q23,22 19,19 L16,16 H8 L5,19 Q1,22 1,17 L2,12 Q3,5 6,5 Z M5,11 H10 M7.5,8.5 V13.5 M15,12 H15.5 M18,9 H18.5"
                    : "M3,10 A9.2,9.2 0 0 1 20.5,8 M21,3 V9 H15 M21,14 A9.2,9.2 0 0 1 3.5,16 M3,21 V15 H9");
                Btn("EditorCancel").Content=T(game ? "Cancel" : "Close");
                Find<ScrollViewer>("EditorBody").ScrollToTop();
            }
            Label("ModalTitle").Text = title;
            Label("Error").Text = "";
            Fields.Children.Clear();
            Actions.Children.Clear();
            Find<ScrollViewer>("DialogBody").ScrollToTop();
            Modal.Visibility = Visibility.Visible;
            Btn(editor ? "EditorClose" : page==DialogPage.Settings ? "CloseSettings" : "Cancel").Focus();
        }
        void CloseDialog()
        {
            if (data.NeedsReview && !preview) { FinishMigration(false); return; }
            HideBadges();
            editingMonitors = false;
            capture=null;
            recording=null;
            ClearPicker();
            Modal.Visibility=Visibility.Collapsed;
            if (focusBeforeDialog != null) Keyboard.Focus(focusBeforeDialog);
            Fields.Children.Clear();
            Actions.Children.Clear();
        }
        void KeyDown(object sender, KeyEventArgs e)
        {
            if (InDialog && e.Key==Key.Escape)
            {
                if (recording!=null) EndRecording(); else CloseDialog();
                e.Handled=true;
                return;
            }
            if (InDialog && capture==null && recording==null) return;
            if (InDialog) e.Handled=true;
            Key key=e.Key==Key.System ? e.SystemKey : e.Key;
            if (key == Key.LeftCtrl || key==Key.RightCtrl || key==Key.LeftShift || key==Key.RightShift ||
                key==Key.LeftAlt || key==Key.RightAlt) return;
            if ((Keyboard.Modifiers & ModifierKeys.Windows)!=0 || key==Key.LWin || key==Key.RWin)
            {
                if (recording!=null) Label("ShortcutHint").Text=T("NoWinKey");
                else if (InDialog) Label("Error").Text=T("NoWinKey");
                return;
            }
            var chord=(WF.Keys)KeyInterop.VirtualKeyFromKey(key);
            if ((Keyboard.Modifiers & ModifierKeys.Shift)!=0) chord |= WF.Keys.Shift;
            if ((Keyboard.Modifiers & ModifierKeys.Control)!=0) chord |= WF.Keys.Control;
            if ((Keyboard.Modifiers & ModifierKeys.Alt)!=0) chord |= WF.Keys.Alt;
            if (!InDialog) e.Handled=InvokeAppKey(chord,e.IsRepeat);
            else if (recording!=null) AssignAppKey(chord);
            else capture(chord);
        }
        void Note(string text)
        {
            var label=Text(text,14,"#B1BBD2");
            label.TextWrapping=TextWrapping.Wrap;
            label.LineHeight=21;
            label.Margin=new Thickness(0,6,0,10);
            Fields.Children.Add(label);
        }
        TextBox Field(string title,string value="",int length=80)
        {
            Note(title);
            var field=new TextBox { Text=value ?? "", MaxLength=length, Margin=new Thickness(0,0,0,8) };
            System.Windows.Automation.AutomationProperties.SetName(field,title);
            Fields.Children.Add(field);
            field.Focus();
            field.SelectAll();
            return field;
        }
        void TryAction(Action work)
        {
            Label("Error").Text="";
            try { work(); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is InvalidDataException ||
                e is UnauthorizedAccessException || e is FormatException || e is ExternalException ||
                e is SerializationException || e is System.Xml.XmlException || e is NotSupportedException)
            {
                string message = e is SerializationException || e is FormatException || e is System.Xml.XmlException ?
                    T("InvalidShare") : e.Message;
                if (!InDialog) Open(T("ImportFailed"));
                Label("Error").Text=message;
            }
        }
        Button ActionButton(string caption, Action work, bool main=false)
        {
            var b=new Button { Content=caption, Margin=new Thickness(8,4,0,0) };
            if (main) b.Style=(Style)Root.Resources["primary"];
            b.Click+=(s,e)=>TryAction(work);
            Actions.Children.Add(b);
            return b;
        }
        Button Submit(string title,Action apply,bool gameList=false)
        {
            return ActionButton(title,()=>{
                apply();
                CloseDialog();
                if(gameList) DrawGames(); else DrawLooks();
                Changed();
            },true);
        }
        void RemoveGame()
        {
            Open(T("RemoveGame"));
            Note(T("ConfirmGame", data.Current.title));
            Submit(T("Delete"),data.RemoveCurrent,true);
        }
        void AddLook(bool copy)
        {
            var game=data.Current;
            Open(T(copy ? "DuplicatePreset" : "AddPreset"));
            string stem=copy ? T("CopyName",game.Active.name) : T("FreshPreset");
            var name=Field(T("PresetName"),game.SuggestedName(stem));
            Note(copy ? T("CopyPresetHelp",game.Active.name) : T("AddPresetHelp"));
            Submit(T(copy ? "Duplicate" : "CreatePreset"),()=>game.AddPreset(name.Text,copy));
        }
        void RenameLook()
        {
            var game=data.Current;
            Open(T("Rename"));
            var name=Field(T("PresetName"),game.Active.name);
            Submit(T("Save"),()=>game.NamePreset(name.Text,false));
        }
        void RemoveLook()
        {
            var game=data.Current;
            Open(T("RemovePreset"));
            if (game.presets.Any(p => p.monitors.screens.Any(x =>
                String.Equals(x.preset, game.Active.name, StringComparison.OrdinalIgnoreCase))))
                Note(T("RemoveSource"));
            Note(T("ConfirmPreset", game.Active.name));
            Submit(T("Delete"),game.DeletePreset);
        }
        void Reset()
        {
            Open(T("ResetColors"));
            Note(T("ConfirmReset", data.Current.Active.name));
            Submit(T("Reset"),()=>{
                var look=data.Current.Active;
                look.brightness=look.contrast=.5;
                look.gamma=1;
                look.saturation=0;
                look.effects=0;
            });
        }
        void Bind()
        {
            var game=data.Current;
            var target=game.Active;
            var candidate=target.Shortcut;
            Open(T("Bind"));
            Note(T("PressKey", target.name));
            var current=Text(KeyChord.Label(candidate),23,"#BDB0FF");
            current.HorizontalAlignment=HorizontalAlignment.Center;
            current.Margin=new Thickness(0,18,0,18);
            Fields.Children.Add(current);
            if(game.presets.Count==1) Note(T("NeedTwo"));
            ActionButton(T("Unbind"),()=>capture(WF.Keys.None));
            var save=ActionButton(T("Save"),()=>{
                if (!Shortcuts.Available(candidate)) throw new ArgumentException(T("KeyUsed"));
                game.Assign(target,candidate);
                CloseDialog();
                DrawLooks();
                Changed();
            },true);
            capture=chord=>{
                save.IsEnabled=KeyChord.Valid(chord);
                Label("Error").Text=save.IsEnabled ? "" : T("Reserved");
                if(!save.IsEnabled) return;
                candidate=chord;
                current.Text=KeyChord.Label(chord);
            };
        }
        void RefreshPending()
        {
            if (draftKeys==null) return;
            bool changed=Switch("StartInTray").IsChecked!=data.minimizeOnStart ||
                Switch("AutomaticUpdates").IsChecked!=data.autoUpdates ||
                draftKeys.Any(pair=>data.appKeys[pair.Key]!=pair.Value);
            Btn("SaveSettings").IsEnabled=changed && recording==null;
            Find<StackPanel>("PendingSettings").Visibility=changed ? Visibility.Visible : Visibility.Collapsed;
            Label("SettingsVersion").Visibility=changed ? Visibility.Collapsed : Visibility.Visible;
        }

        void SetUpSettings()
        {
            var minimize = Switch("StartInTray");
            var auto = Switch("AutomaticUpdates");
            Label("SettingsVersion").Text = "EasyVibrance  v" + ReleaseFeed.Installed.ToString(3);
            Click("DefaultKeys", () => {
                recording=null;
                draftKeys=AppCommand.Resolve(null);
                UpdateKeyRows();
            });
            foreach (var option in new[] { minimize, auto })
            {
                option.Checked += (s,e) => RefreshPending();
                option.Unchecked += (s,e) => RefreshPending();
            }
            Click("Settings", () => {
                minimize.IsChecked = data.minimizeOnStart;
                auto.IsChecked = data.autoUpdates;
                ShowAppKeys();
                Open(T("Settings"), DialogPage.Settings);
            });
            Click("CloseSettings", CloseDialog);
            Click("CancelSettings", CloseDialog);
            Click("SaveSettings", () => {
                if (!Btn("SaveSettings").IsEnabled) return;
                data.minimizeOnStart = minimize.IsChecked == true;
                if (data.autoUpdates != auto.IsChecked)
                {
                    data.autoUpdates = auto.IsChecked == true;
                    if (!data.autoUpdates) updateCheck?.Cancel();
                    ScheduleCheck(1);
                }
                data.appKeys=draftKeys;
                CloseDialog();
                RefreshAppHints();
                Save();
            });
        }
    }
}
