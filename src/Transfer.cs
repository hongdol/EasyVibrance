using static EasyVibrance.Locale;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        void Export()
        {
            var game=data.Current;
            Open(T("ExportTitle"));
            Note(game.title+"   /   "+game.Active.name);
            var all=new CheckBox { Content=T("ExportAll",game.presets.Count),
                Margin=new Thickness(0,10,0,14) };
            if (game.presets.Count>1) Fields.Children.Add(all);
            Note(T("ShareHint"));
            ActionButton(T("SaveFile"),()=>{
                var bundle=Bundle.From(game,all.IsChecked==true);
                var raw=bundle.Serialize();
                string title=all.IsChecked==true ? game.title : game.Active.name;
                var suggested="EasyVibrance - "+String.Join("_",title.Split(Path.GetInvalidFileNameChars()));
                PickFile(".evpreset",suggested,file=>{
                    File.WriteAllBytes(file,raw);
                    CloseDialog();
                    Report(T("FileSaved"));
                });
            });
            ActionButton(T("CopyCode"),()=>{
                string code=Bundle.From(game,all.IsChecked==true).Code();
                if(code.Length>1900) throw new ArgumentException(T("LongCode"));
                Clipboard.SetText(code);
                CloseDialog();
                Report(T("Copied"));
            },true);
        }
        internal void Import()
        {
            Open(T("ImportTitle"));
            var code=Field(T("Paste"),"",131072);
            code.ToolTip=T("Drop");
            System.Windows.Automation.AutomationProperties.SetHelpText(code,T("Drop"));
            ActionButton(T("OpenFile"),()=>PickFile(".evpreset",null,file=>LoadShare(()=>Bundle.Read(file)))).ToolTip=T("Drop");
            ActionButton(T("CheckCode"),()=>LoadShare(()=>Bundle.Decode(code.Text)),true);
        }

        internal void LoadShare(Func<Bundle> read)
        {
            if (data.Current == null)
            {
                EditGame(null);
                Label("Error").Text = T("AddBeforeImport");
                return;
            }
            TryAction(()=>{
                Bundle bundle=read();
                Open(T("Preview"));
                Note(T("SourceGame",bundle.game));
                var target=FieldTarget();
                var items=new StackPanel();
                Fields.Children.Add(new ScrollViewer { MaxHeight=210, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Content=items });
                Action update=()=>{
                    if(target.SelectedIndex<0) return;
                    items.Children.Clear();
                    foreach(var look in bundle.Preview(data.games[target.SelectedIndex]))
                    {
                        var name=Text(look.name,15,"#C4B6FF");
                        name.ToolTip=look.name;
                        name.Margin=new Thickness(0,12,0,3);
                        items.Children.Add(name);
                        var values = new[] { look.brightness, look.contrast, look.gamma, look.saturation };
                        var details = Text(String.Join("    ", ColorKeys.Select((key,i) =>
                            T(key) + " " + (look.Uses(i) ? values[i].ToString(i == 3 ? "0" : "F2", Locale.Culture) : T("Off")))),13,"#B7C2DE");
                        details.TextWrapping = TextWrapping.Wrap;
                        items.Children.Add(details);
                    }
                };
                target.SelectionChanged+=(s,e)=>update();
                update();
                Note(T("ImportHint"));
                ActionButton(T("Cancel"),CloseDialog);
                Submit(T("ImportCount",bundle.presets.Count),()=>{
                    if(target.SelectedIndex<0) throw new ArgumentException(T("ChooseGame"));
                    bundle.Import(data.games[target.SelectedIndex]);
                    data.selectedGame=target.SelectedIndex;
                },true);
            });
        }

        ListBox FieldTarget()
        {
            Note(T("TargetGame"));
            var list=new ListBox { MaxHeight=98 };
            foreach(var game in data.games)
            {
                var item=Text(game.title+"    /    "+game.process+".exe",13);
                item.ToolTip=item.Text;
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
