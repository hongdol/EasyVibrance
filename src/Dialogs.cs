using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        Grid Modal => Find<Grid>("Modal");
        StackPanel Fields => Find<StackPanel>("Fields");
        StackPanel Actions => Find<StackPanel>("Actions");
        bool InDialog => Modal.Visibility == Visibility.Visible;
        Button languageSave;
        Action<WF.Keys> capture;
        IInputElement focusBeforeDialog;

        void Open(string title)
        {
            if (!InDialog) focusBeforeDialog = Keyboard.FocusedElement;
            capture = null;
            Find<StackPanel>("LanguageOptions").Visibility = Visibility.Collapsed;
            Label("ModalTitle").Text = title;
            Label("Error").Text = "";
            Fields.Children.Clear();
            Actions.Children.Clear();
            Modal.Visibility = Visibility.Visible;
            Btn("Cancel").Focus();
        }
        void CloseDialog()
        {
            capture=null;
            languageSave=null;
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
            label.Margin=new Thickness(0,6,0,10);
            Fields.Children.Add(label);
        }
        TextBox Field(string title,string value="",int length=80)
        {
            Note(title);
            var field=new TextBox { Text=value ?? "", MaxLength=length, Margin=new Thickness(0,0,0,8) };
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
                Label("Error").Text=message.Length>140 ? message.Substring(0,140) : message;
            }
        }
        Button ActionButton(string caption, Action work, bool main=false)
        {
            var b=new Button { Content=caption, Margin=new Thickness(8,0,0,0) };
            if (main) b.Style=(Style)Root.Resources["primary"];
            b.Click+=(s,e)=>TryAction(work);
            Actions.Children.Add(b);
            return b;
        }
        void Submit(string title,Action apply,bool gameList=false)
        {
            ActionButton(title,()=>{
                apply();
                CloseDialog();
                if(gameList) DrawGames(); else DrawLooks();
                Changed();
            },true);
        }
        void EditGame(Game game)
        {
            Open(game==null ? T("AddGame") : T("EditGame"));
            var name=Field(T("GameName"),game?.title);
            var file=Field(T("GameSource"),game?.executable ?? game?.process,1024);
            Note(T("GameHint"));
            ActionButton(T("Browse"),()=>{
                var dialog=new OpenFileDialog { Filter=T("Exe")+"|*.exe", CheckFileExists=true };
                if(dialog.ShowDialog(Window)!=true) return;
                file.Text=dialog.FileName;
                if(String.IsNullOrWhiteSpace(name.Text)) name.Text=Game.Product(file.Text) ?? Game.Identify(file.Text);
            });
            Submit(T("Save"),()=>data.Configure(game,name.Text,file.Text),true);
        }
        void RemoveGame()
        {
            Open(T("RemoveGame"));
            Note(T("ConfirmGame", data.Current.title));
            Submit(T("Delete"),()=>{
                data.games.RemoveAt(data.selectedGame);
                data.selectedGame=Math.Min(data.selectedGame,data.games.Count-1);
            },true);
        }
        void NameLook(bool copy)
        {
            var game=data.Current;
            Open(copy ? T("DuplicatePreset") : T("Rename"));
            var name=Field(T("PresetName"),copy ? T("CopyName", game.Active.name) : game.Active.name);
            Submit(copy ? T("Duplicate") : T("Save"),()=>game.NamePreset(name.Text,copy));
        }
        void RemoveLook()
        {
            var game=data.Current;
            Open(T("RemovePreset"));
            Note(T("ConfirmPreset", game.Active.name));
            Submit(T("Delete"),()=>{
                game.presets.RemoveAt(game.selected);
                game.selected=Math.Min(game.selected,game.presets.Count-1);
            });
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
        void Screens()
        {
            Open(T("Target"));
            foreach(var display in WF.Screen.AllScreens)
            {
                var option=new Button { Content=display.DeviceName+"     "+display.Bounds.Width+" × "+display.Bounds.Height+
                    (display.Equals(Monitor()) ? "     ✓" : ""), Margin=new Thickness(0,4,0,4) };
                option.Click+=(s,e)=>{
                    data.display=display.DeviceName;
                    if(output!=null) ConfigureScreen();
                    CloseDialog();
                    Changed();
                };
                Fields.Children.Add(option);
            }
        }
        void Settings()
        {
            Open(T("Settings"));
            var languages = Find<ListBox>("Languages");
            languages.SelectedIndex = Array.IndexOf(Locale.Codes, data.language);
            Find<StackPanel>("LanguageOptions").Visibility = Visibility.Visible;
            var minimize=new CheckBox { Content=T("TrayStart"),IsChecked=data.minimizeOnStart,Margin=new Thickness(0,8,0,15) };
            Fields.Children.Add(minimize);
            Note(T("TrayHelp"));
            ActionButton(T("QuitApp"),Quit);
            languageSave = ActionButton(T("Save"), () => {
                data.minimizeOnStart = minimize.IsChecked == true;
                int selected = languages.SelectedIndex;
                CloseDialog();
                if (selected >= 0 && data.language != Locale.Codes[selected])
                {
                    data.language = Locale.Codes[selected];
                    ApplyLanguage();
                    DrawLooks();
                }
                Save();
            }, true);
        }
    }
}
