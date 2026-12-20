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

        void Open(string title, bool settings=false)
        {
            if (!InDialog) focusBeforeDialog = Keyboard.FocusedElement;
            capture = null;
            SettingsPanel.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("DialogPanel").Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
            Label("ModalTitle").Text = title;
            Label("Error").Text = "";
            Fields.Children.Clear();
            Actions.Children.Clear();
            Find<ScrollViewer>("DialogBody").ScrollToTop();
            Modal.Visibility = Visibility.Visible;
            Btn(settings ? "CloseSettings" : "Cancel").Focus();
        }
        void CloseDialog()
        {
            if (data.NeedsReview && !preview) { FinishMigration(false); return; }
            HideBadges();
            editingMonitors = false;
            capture=null;
            Modal.Visibility=Visibility.Collapsed;
            if (focusBeforeDialog != null) Keyboard.Focus(focusBeforeDialog);
            Fields.Children.Clear();
            Actions.Children.Clear();
        }
        void KeyDown(object sender, KeyEventArgs e)
        {
            if (!InDialog) return;
            if (e.Key == Key.Escape) { CloseDialog(); e.Handled=true; return; }
            if (capture == null) return;
            e.Handled=true;
            Key key=e.Key==Key.System ? e.SystemKey : e.Key;
            if (key == Key.LeftCtrl || key==Key.RightCtrl || key==Key.LeftShift || key==Key.RightShift ||
                key==Key.LeftAlt || key==Key.RightAlt) return;
            if ((Keyboard.Modifiers & ModifierKeys.Windows)!=0 || key==Key.LWin || key==Key.RWin)
            {
                Label("Error").Text=T("NoWinKey");
                return;
            }
            var chord=(WF.Keys)KeyInterop.VirtualKeyFromKey(key);
            if ((Keyboard.Modifiers & ModifierKeys.Shift)!=0) chord |= WF.Keys.Shift;
            if ((Keyboard.Modifiers & ModifierKeys.Control)!=0) chord |= WF.Keys.Control;
            if ((Keyboard.Modifiers & ModifierKeys.Alt)!=0) chord |= WF.Keys.Alt;
            capture(chord);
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
        internal void EditGame(Game game, Func<List<RunningApp>> snapshotProvider=null)
        {
            Open(game==null ? T("AddGame") : T("EditGame"));
            Note(T("GameHint"));
            var sources = new System.Windows.Controls.Primitives.UniformGrid { Columns=2, Margin=new Thickness(0,0,0,8) };
            var running=PickerButton("\uE7F4",T("Running"));
            var browse=PickerButton("\uE8B7",T("Browse"));
            running.Margin=new Thickness(0,0,4,0);
            browse.Margin=new Thickness(4,0,0,0);
            sources.Children.Add(running);
            sources.Children.Add(browse);
            Fields.Children.Add(sources);
            var processes = new StackPanel { Visibility=Visibility.Collapsed };
            Fields.Children.Add(processes);
            var icons=new ApplicationIcons();
            Note(T("GameSource"));
            var sourceRow=Columns(40,40,0);
            sourceRow.Margin=new Thickness(0,0,0,8);
            var file=new TextBox { Text=game?.executable ?? game?.process ?? "", MaxLength=2048 };
            System.Windows.Automation.AutomationProperties.SetName(file,T("GameSource"));
            var previewIcon=new Border { Child=icons.Picture(game?.executable,28,game?.process) };
            Put(sourceRow,previewIcon,file);
            Fields.Children.Add(sourceRow);
            var name=Field(T("OptionalName"),game?.title);
            Action<string> choose=source=>{
                file.Text=source;
                previewIcon.Child=icons.Picture(Path.IsPathRooted(source) ? source : null,28);
                processes.Visibility=Visibility.Collapsed;
                Label("Error").Text="";
                file.Focus();
                file.SelectAll();
            };
            running.Click+=(s,e)=>ShowProcesses(processes,choose,icons,snapshotProvider ?? RunningApp.Snapshot);
            browse.Click+=(s,e)=>TryAction(()=>PickFile(".exe",null,choose));
            var save=Submit(T("Save"),()=>data.Configure(game,name.Text,file.Text),true);
            save.IsEnabled=!String.IsNullOrWhiteSpace(file.Text);
            file.TextChanged+=(s,e)=>{
                save.IsEnabled=!String.IsNullOrWhiteSpace(file.Text);
                file.ToolTip=file.Text;
                previewIcon.Child=icons.Picture(null,28);
            };
            file.ToolTip=file.Text;
            if (game==null) running.Focus(); else file.Focus();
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
        void SetUpSettings()
        {
            var languages = Find<ListBox>("Languages");
            var minimize = Switch("StartInTray");
            var auto = Switch("AutomaticUpdates");
            languages.ItemsSource = Locale.Names;
            Label("SettingsVersion").Text = "EasyVibrance  v" + ReleaseFeed.Installed.ToString(3);

            void RefreshPending()
            {
                bool changed = languages.SelectedIndex >= 0 &&
                    (Locale.Codes[languages.SelectedIndex] != data.language ||
                     minimize.IsChecked != data.minimizeOnStart || auto.IsChecked != data.autoUpdates);
                Btn("SaveSettings").IsEnabled = changed;
                Find<StackPanel>("PendingSettings").Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
                Label("SettingsVersion").Visibility = changed ? Visibility.Collapsed : Visibility.Visible;
            }

            languages.SelectionChanged += (s,e) => {
                int index = languages.SelectedIndex;
                if (index < 0) return;
                // Only the settings panel previews the draft language.
                SettingsPanel.Language = System.Windows.Markup.XmlLanguage.GetLanguage(Locale.CultureFor(index).Name);
                foreach (var key in new[] { "Settings", "Close", "Language", "TrayStart", "TrayHelp",
                    "AutoUpdate", "UpdateHelp", "PendingSettings", "Cancel", "Save" })
                    SettingsPanel.Resources["Loc." + key] = Locale.ForLanguage(key, index);
                RefreshPending();
            };
            foreach (var option in new[] { minimize, auto })
            {
                option.Checked += (s,e) => RefreshPending();
                option.Unchecked += (s,e) => RefreshPending();
            }
            Click("Settings", () => {
                minimize.IsChecked = data.minimizeOnStart;
                auto.IsChecked = data.autoUpdates;
                languages.SelectedIndex = Array.IndexOf(Locale.Codes, data.language);
                RefreshPending();
                Open(T("Settings"), settings:true);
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
                CloseDialog();
                SavePreferences(languages.SelectedIndex);
            });
        }

        void SavePreferences(int selected)
        {
            if (selected >= 0 && data.language != Locale.Codes[selected])
            {
                data.language = Locale.Codes[selected];
                ApplyLanguage();
                DrawGames();
            }
            RefreshUpdateLanguage();
            Save();
        }
    }
}
