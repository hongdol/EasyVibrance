using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        const string Filter="EasyVibrance 프리셋|*.evpreset";
        void Export()
        {
            var game=data.Current;
            Open("프리셋 내보내기");
            Note(game.title+"   /   "+game.Active.name);
            var all=new CheckBox { Content="이 게임의 프리셋 전체 ("+game.presets.Count+"개)",
                Margin=new Thickness(0,10,0,14), IsEnabled=game.presets.Count>1 };
            Fields.Children.Add(all);
            Note("게임과 프리셋 이름, 색상값을 공유합니다. 단축키와 실행 파일 경로는 포함되지 않습니다.");
            ActionButton("파일 저장",()=>{
                var bundle=Bundle.From(game,all.IsChecked==true);
                var raw=bundle.Serialize();
                string title=all.IsChecked==true ? game.title : game.Active.name;
                var dialog=new SaveFileDialog { Filter=Filter,DefaultExt=".evpreset", AddExtension=true,
                    FileName="EasyVibrance - "+String.Join("_",title.Split(Path.GetInvalidFileNameChars())) };
                if (dialog.ShowDialog(Window)!=true) return;
                if (!dialog.FileName.EndsWith(".evpreset",StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException(".evpreset 확장자를 사용하세요.");
                File.WriteAllBytes(dialog.FileName,raw);
                CloseDialog();
                Report("프리셋 파일 저장 완료");
            });
            ActionButton("공유 코드 복사",()=>{
                string code=Bundle.From(game,all.IsChecked==true).Code();
                if(code.Length>1900) throw new ArgumentException("코드가 길어 채팅에서 잘릴 수 있습니다. 파일 저장을 사용하세요.");
                Clipboard.SetText(code);
                CloseDialog();
                Report("공유 코드 복사 완료 · 채팅에 붙여넣으세요.");
            },true);
        }
        internal void Import()
        {
            Open("프리셋 가져오기");
            var code=Field("공유 코드를 붙여넣거나 파일을 선택하세요.","",131072);
            Note("창에 .evpreset 파일을 끌어다 놓아도 됩니다.");
            ActionButton("파일 열기",()=>{
                var dialog=new OpenFileDialog { Filter=Filter,CheckFileExists=true };
                if (dialog.ShowDialog(Window)==true) LoadShare(()=>Bundle.Read(dialog.FileName));
            });
            ActionButton("코드 확인",()=>LoadShare(()=>Bundle.Decode(code.Text)),true);
        }

        internal void LoadShare(Func<Bundle> read)
        {
            TryAction(()=>{
                Bundle bundle=read();
                Open("프리셋 미리보기");
                Note("공유한 게임   ·   "+bundle.game);
                var target=FieldTarget();
                var items=new StackPanel();
                Fields.Children.Add(new ScrollViewer { MaxHeight=210, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Content=items });
                Action update=()=>{
                    if(target.SelectedIndex<0) return;
                    items.Children.Clear();
                    foreach(var look in bundle.Preview(data.games[target.SelectedIndex]))
                    {
                        var name=Text(look.name,15,"#C4B6FF");
                        name.Margin=new Thickness(0,12,0,3);
                        items.Children.Add(name);
                        items.Children.Add(Text($"밝기 {look.brightness:F2}     대비 {look.contrast:F2}     감마 {look.gamma:F2}     채도 {look.saturation}",13,"#B7C2DE"));
                    }
                };
                target.SelectionChanged+=(s,e)=>update();
                update();
                Note("동일한 이름은 번호를 붙여 추가합니다. 단축키는 가져온 뒤 지정하세요.");
                ActionButton("취소",CloseDialog);
                Submit(bundle.presets.Count+"개 가져오기",()=>{
                    if(target.SelectedIndex<0) throw new ArgumentException("게임을 선택하세요.");
                    bundle.Import(data.games[target.SelectedIndex]);
                    data.selectedGame=target.SelectedIndex;
                },true);
            });
        }

        ListBox FieldTarget()
        {
            Note("가져올 게임");
            var list=new ListBox { MaxHeight=98 };
            foreach(var game in data.games)
            {
                var item=Text(game.title+"    ·    "+game.process,13);
                item.Height=35;
                list.Items.Add(item);
            }
            Fields.Children.Add(list);
            list.SelectedIndex=data.selectedGame;
            list.ScrollIntoView(list.SelectedItem);
            return list;
        }
    }
}
