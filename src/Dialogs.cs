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
        Action<WF.Keys> capture;
        IInputElement focusBeforeDialog;

        void Open(string title)
        {
            if (!InDialog) focusBeforeDialog = Keyboard.FocusedElement;
            capture = null;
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
                Label("Error").Text="Windows 키를 뺀 조합을 사용하세요.";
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
                    "올바른 EasyVibrance 프리셋 파일이나 코드를 선택하세요." : e.Message;
                if (!InDialog) Open("가져오기 실패");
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
            Open(game==null ? "게임 추가" : "게임 편집");
            var name=Field("게임 이름",game?.title);
            var file=Field("실행 파일 경로 또는 프로세스 이름",game?.executable ?? game?.process,1024);
            Note("런처 대신 게임 창을 표시하는 실행 파일을 선택하세요.");
            ActionButton("실행 파일 찾기",()=>{
                var dialog=new OpenFileDialog { Filter="실행 파일|*.exe", CheckFileExists=true };
                if(dialog.ShowDialog(Window)!=true) return;
                file.Text=dialog.FileName;
                if(String.IsNullOrWhiteSpace(name.Text)) name.Text=Game.Product(file.Text) ?? Game.Identify(file.Text);
            });
            Submit("저장",()=>data.Configure(game,name.Text,file.Text),true);
        }
        void RemoveGame()
        {
            Open("게임 삭제");
            Note(data.Current.title+" 및 등록된 모든 프리셋을 목록에서 삭제할까요?");
            Submit("삭제",()=>{
                data.games.RemoveAt(data.selectedGame);
                data.selectedGame=Math.Min(data.selectedGame,data.games.Count-1);
            },true);
        }
        void NameLook(bool copy)
        {
            var game=data.Current;
            Open(copy ? "프리셋 복제" : "이름 변경");
            var name=Field("프리셋 이름",game.Active.name+(copy ? " 복사본" : ""));
            Submit(copy ? "복제" : "저장",()=>game.NamePreset(name.Text,copy));
        }
        void RemoveLook()
        {
            var game=data.Current;
            Open("프리셋 삭제");
            Note("‘"+game.Active.name+"’ 프리셋을 삭제할까요?");
            Submit("삭제",()=>{
                game.presets.RemoveAt(game.selected);
                game.selected=Math.Min(game.selected,game.presets.Count-1);
            });
        }
        void Reset()
        {
            Open("색상 초기화");
            Note("‘"+data.Current.Active.name+"’의 색상값을 기본값으로 되돌릴까요? 단축키는 유지됩니다.");
            Submit("초기화",()=>{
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
            Open("단축키 지정");
            Note(target.name+"에 사용할 키 조합을 누르세요. Esc를 누르면 취소합니다.");
            var current=Text(KeyChord.Label(candidate),23,"#BDB0FF");
            current.HorizontalAlignment=HorizontalAlignment.Center;
            current.Margin=new Thickness(0,18,0,18);
            Fields.Children.Add(current);
            if(game.presets.Count==1) Note("프리셋을 두 개 이상 만들면 게임 중 전환할 수 있습니다.");
            ActionButton("해제",()=>capture(WF.Keys.None));
            var save=ActionButton("저장",()=>{
                if (!Shortcuts.Available(candidate)) throw new ArgumentException("Windows 또는 다른 앱이 사용 중인 조합입니다.");
                game.Assign(target,candidate);
                CloseDialog();
                DrawLooks();
                Changed();
            },true);
            capture=chord=>{
                save.IsEnabled=KeyChord.Valid(chord);
                Label("Error").Text=save.IsEnabled ? "" : "예약된 키입니다. 다른 조합을 선택하세요.";
                if(!save.IsEnabled) return;
                candidate=chord;
                current.Text=KeyChord.Label(chord);
            };
        }
        void Screens()
        {
            Open("대상 모니터");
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
            Open("환경 설정");
            var minimize=new CheckBox { Content="시작할 때 트레이로 최소화",IsChecked=data.minimizeOnStart,Margin=new Thickness(0,8,0,15) };
            Fields.Children.Add(minimize);
            Note("창을 닫으면 트레이에서 계속 실행됩니다. 트레이 아이콘을 두 번 클릭하면 다시 열립니다.");
            ActionButton("앱 종료",Quit);
            ActionButton("저장",()=>{data.minimizeOnStart=minimize.IsChecked==true; CloseDialog(); Save();},true);
        }
    }
}
