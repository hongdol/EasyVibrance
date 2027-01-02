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
        internal Grid Modal { get; private set; }

        // Keep the editor controls, bindings and templates out of the main
        // window until the first dialog. Both trees share the dashboard theme.
        internal void EnsureDialogs()
        {
            if (Modal!=null) return;
            using (var markup=Resource("Dialogs.xaml"))
                Modal=(Grid)System.Windows.Markup.XamlReader.Load(markup);
            Find<Grid>("DialogHost").Children.Add(Modal);
            Find<Image>("UpdateLogo").Source=Find<Image>("Logo").Source;
            SetUpSettings();
            SetUpGameEditor();
            SetUpHistory();
            SetUpVerification();
            SetUpPresetEditors();
            Click("RestoreGuide",()=>RestoreGuide());
            Click("OpenDisplay",OpenDisplaySettings);
            Click("ColorMore",()=>{
                colorHelpOpen=!colorHelpOpen;
                SetColorHelp(true,true);
                if (colorHelpOpen) Btn("OpenDisplay").BringIntoView();
            });
            Click("ConfigureAcm",()=>{
                if (data.Current==null || !outputsReady) return;
                CloseDialog();
                Screens();
            });
            Click("HdrToggle",()=>SetSteps(Find<StackPanel>("HdrSteps").Visibility!=Visibility.Visible));
            Click("BrowseHistory",ToggleHistory);
            SetUpTour();
            Click("EditorClose", CloseDialog);
            Click("EditorCancel",()=>{ if (historyOpen) ToggleHistory(); else if (page==DialogPage.Tour && practicing) TourStep(false); else CloseDialog(); });
            Click("EditorSubmit", () => {
                if (page==DialogPage.Tour) TryAction(AdvanceTour);
                else if (page==DialogPage.Game) TryAction(SaveGame);
                else if (IsGuide) ConfirmGuide();
                else if (page==DialogPage.Update && !historyOpen) UpdateAction();
                else if (commitPreset!=null && Btn("EditorSubmit").IsEnabled) TryAction(() => {
                    var copiedTo=page==DialogPage.Preset && PresetTarget!=data.Current ? PresetTarget : null;
                    commitPreset();
                    CloseDialog();
                    DrawLooks();
                    Changed();
                    if (copiedTo!=null && !unsaved) Report(T("CopyDone",copiedTo.title));
                });
            });
            Click("Cancel", CloseDialog);
        }

        void OpenSettings()
        {
            EnsureDialogs();
            Switch("DarkMode").IsChecked=data.darkMode;
            Switch("ShowChannels").IsChecked=!data.hideChannels;
            Switch("StartInTray").IsChecked=data.minimizeOnStart;
            Switch("AutomaticUpdates").IsChecked=data.autoUpdates;
            Btn("RestoreGuide").Visibility=VisibleIf(data.hideHdrGuide || data.hideColorGuide);
            ShowAppKeys();
            Open(T("Settings"),DialogPage.Settings);
        }

        StackPanel Fields => Find<StackPanel>("Fields");
        WrapPanel Actions => Find<WrapPanel>("Actions");
        bool InDialog => Modal?.Visibility == Visibility.Visible;
        Border SettingsPanel => Find<Border>("SettingsPanel");
        Action<WF.Keys> capture;
        IInputElement focusBeforeDialog;

        enum DialogPage { Standard, Settings, Game, Tour, Update, Hdr, Color, Preset, Shortcut, Monitor }
        bool IsGuide => page==DialogPage.Hdr || page==DialogPage.Color;
        Action commitPreset;
        DialogPage page;

        void Open(string title, DialogPage next=DialogPage.Standard)
        {
            EnsureDialogs();
            if (!InDialog) focusBeforeDialog = Keyboard.FocusedElement;
            capture = null;
            recording=null;
            changeMode=null;
            Find<StackPanel>("MonitorRows").Children.Clear();
            commitPreset=null;
            ClearPicker();
            page=next;
            historyOpen=false;
            Btn("EditorCancel").Visibility=Btn("EditorSubmit").Visibility=Visibility.Visible;
            Switch("MuteHdr").Visibility=VisibleIf(IsGuide);
            Label("NoticePolicy").Visibility=Visibility.Collapsed;
            Find<Border>("EditorPanel").Width=IsGuide ? 594 : 664;
            bool editor=page!=DialogPage.Standard && page!=DialogPage.Settings;
            SettingsPanel.Visibility=page==DialogPage.Settings ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("DialogPanel").Visibility=page==DialogPage.Standard ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("EditorPanel").Visibility=editor ? Visibility.Visible : Visibility.Collapsed;
            if (editor)
            {
                foreach (var panel in new[] { DialogPage.Game,DialogPage.Tour,DialogPage.Update,DialogPage.Hdr,DialogPage.Color,DialogPage.Preset,DialogPage.Shortcut,DialogPage.Monitor })
                    Find<StackPanel>(panel+"Editor").Visibility=page==panel ? Visibility.Visible : Visibility.Collapsed;
                var context=Label("EditorGame");
                bool updates=page==DialogPage.Update;
                Find<Image>("UpdateLogo").Visibility=VisibleIf(updates);
                Find<Border>("EditorMark").Visibility=VisibleIf(!updates);
                context.Visibility=VisibleIf(page!=DialogPage.Game);
                System.Windows.Automation.AutomationProperties.SetHelpText(context,"");
                context.ToolTip=context.Text=data.Current?.title ?? "";
                var heading=Label("EditorTitle");
                string help=IsGuide ? T(page==DialogPage.Hdr ? "KeepHdr" : "ColorStatus") : null;
                heading.ToolTip=help;
                System.Windows.Automation.AutomationProperties.SetHelpText(heading,help ?? "");
                if (IsGuide) SetEditorIcon("M2,4 H22 V18 H2 Z M12,18 V22 M7,22 H17");
                Btn("EditorSubmit").ToolTip=null;
                Btn("ClearPresetKey").Visibility=page==DialogPage.Shortcut ? Visibility.Visible : Visibility.Collapsed;
                Btn("IdentifyScreens").Visibility=page==DialogPage.Monitor ? Visibility.Visible : Visibility.Collapsed;
                Btn("EditorCancel").Content=T(page==DialogPage.Update ? "Close" : "Cancel");
                Btn("EditorSubmit").IsEnabled=true;
                Btn("EditorSubmit").Content=T("Save");
                if (page==DialogPage.Game)
                    SetEditorIcon("M6,5 H18 Q21,5 22,12 L23,17 Q23,22 19,19 L16,16 H8 L5,19 Q1,22 1,17 L2,12 Q3,5 6,5 Z M5,11 H10 M7.5,8.5 V13.5 M15,12 H15.5 M18,9 H18.5");
                Find<ScrollViewer>("EditorBody").ScrollToTop();
            }
            Label("ModalTitle").Text = title;
            Label("Error").Text = "";
            Fields.Children.Clear();
            Actions.Children.Clear();
            Find<ScrollViewer>("DialogBody").ScrollToTop();
            Modal.Visibility = Visibility.Visible;
            DialogMotion(editor ? Find<Border>("EditorPanel") : page==DialogPage.Settings ? SettingsPanel : Find<Border>("DialogPanel"));
            Btn(editor ? "EditorClose" : page==DialogPage.Settings ? "CloseSettings" : "Cancel").Focus();
        }
        void SetEditorIcon(string path) =>
            Find<System.Windows.Shapes.Path>("EditorIcon").Data=System.Windows.Media.Geometry.Parse(path);

        void CloseDialog()
        {
            if (data.NeedsReview && !preview) { FinishMigration(false); return; }
            if (page==DialogPage.Update && InDialog) DismissUpdate();
            HideBadges();
            if (page==DialogPage.Tour && InDialog) EndTour();
            if (page==DialogPage.Preset) ClearCopyDestination();
            editingMonitors = false;
            capture=null;
            recording=null;
            changeMode=null;
            Find<StackPanel>("MonitorRows").Children.Clear();
            commitPreset=null;
            ClearPicker();
            Modal.Visibility=Visibility.Collapsed;
            DialogMotion(null);
            if (focusBeforeDialog != null) Keyboard.Focus(focusBeforeDialog);
            Fields.Children.Clear();
            Actions.Children.Clear();
            QueueUpdatePrompt();
        }
        void KeyDown(object sender, KeyEventArgs e)
        {
            if (InDialog && e.Key==Key.Escape)
            {
                if ((page==DialogPage.Preset && CopyGame.IsDropDownOpen) ||
                    (page==DialogPage.Update && HistoryVersion.IsDropDownOpen)) return;
                if (page==DialogPage.Tour && tourSlot>=0) StopTourCapture();
                else if (historyOpen) ToggleHistory();
                else if (recording!=null) EndRecording(); else CloseDialog();
                e.Handled=true;
                return;
            }
            bool tour=InDialog && page==DialogPage.Tour;
            if (InDialog && capture==null && recording==null && !(tour && practicing)) return;
            if (tour && (e.Key==Key.Tab || e.IsRepeat)) return;
            if (!tour && capture!=null && (e.Key==Key.Tab || !Find<Border>("KeyCapture").IsKeyboardFocusWithin &&
                (e.Key==Key.Enter || e.Key==Key.Space))) return;
            if (InDialog && !(tour && practicing)) e.Handled=true;
            Key key=e.Key==Key.System ? e.SystemKey : e.Key;
            if (key == Key.LeftCtrl || key==Key.RightCtrl || key==Key.LeftShift || key==Key.RightShift ||
                key==Key.LeftAlt || key==Key.RightAlt) return;
            if ((Keyboard.Modifiers & ModifierKeys.Windows)!=0 || key==Key.LWin || key==Key.RWin)
            {
                if (tour) { if (!practicing) Label("TourHint").Text=T("NoWinKey"); }
                else if (recording!=null) Label("ShortcutHint").Text=T("NoWinKey");
                else if (InDialog)
                {
                    Label("Error").Text=T("NoWinKey");
                    Btn("EditorSubmit").IsEnabled=false;
                }
                return;
            }
            var chord=(WF.Keys)KeyInterop.VirtualKeyFromKey(key);
            if ((Keyboard.Modifiers & ModifierKeys.Shift)!=0) chord |= WF.Keys.Shift;
            if ((Keyboard.Modifiers & ModifierKeys.Control)!=0) chord |= WF.Keys.Control;
            if ((Keyboard.Modifiers & ModifierKeys.Alt)!=0) chord |= WF.Keys.Alt;
            if (!InDialog) e.Handled=InvokeAppKey(chord,e.IsRepeat);
            else if (tour && practicing) e.Handled=PracticeKey(chord);
            else if (recording!=null) AssignAppKey(chord);
            else capture(chord);
        }
        void Note(string text)
        {
            var label=Text(text,14,"EV.Secondary");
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
            if (InDialog) Label("Error").Text="";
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
        void RefreshPending()
        {
            if (draftKeys==null) return;
            bool changed=Switch("DarkMode").IsChecked!=data.darkMode ||
                Switch("ShowChannels").IsChecked!=!data.hideChannels ||
                Switch("StartInTray").IsChecked!=data.minimizeOnStart ||
                Switch("AutomaticUpdates").IsChecked!=data.autoUpdates ||
                draftKeys.Any(pair=>data.appKeys[pair.Key]!=pair.Value);
            Btn("SaveSettings").IsEnabled=changed && recording==null;
            Find<StackPanel>("PendingSettings").Visibility=VisibleIf(changed && recording==null);
        }

        void SetUpSettings()
        {
            var minimize = Switch("StartInTray");
            var auto = Switch("AutomaticUpdates");
            Click("DefaultKeys", () => {
                recording=null;
                draftKeys=AppCommand.Resolve(null);
                UpdateKeyRows();
            });
            foreach (var option in new[] { minimize, auto, Switch("DarkMode"), Switch("ShowChannels") })
            {
                option.Checked += (s,e) => RefreshPending();
                option.Unchecked += (s,e) => RefreshPending();
            }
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
                bool repaint=data.darkMode!=(Switch("DarkMode").IsChecked==true) ||
                    data.hideChannels!=(Switch("ShowChannels").IsChecked!=true);
                data.darkMode=Switch("DarkMode").IsChecked==true;
                data.hideChannels=Switch("ShowChannels").IsChecked!=true;
                data.appKeys=draftKeys;
                CloseDialog();
                if (repaint) ApplyAppearance();
                RefreshAppHints();
                Save();
            });
        }
    }
}
