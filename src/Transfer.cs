using static EasyVibrance.Locale;
using System;
using System.IO;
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
            var all=new CheckBox { Content=T("ExportAll",game.presets.Count), Margin=new Thickness(0,10,0,14) };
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
                var header=ColorRow(T("PresetName"),null);
                header.Margin=new Thickness(0,12,0,0);
                Fields.Children.Add(header);
                var items=new StackPanel();
                var scroll=new ScrollViewer { MaxHeight=182, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled, Content=items };
                Fields.Children.Add(scroll);
                // Keep the headings aligned when a large import needs a scrollbar.
                items.SizeChanged+=(s,e)=>header.Width=e.NewSize.Width;
                header.HorizontalAlignment=HorizontalAlignment.Left;
                Action update=()=>{
                    if(target.SelectedIndex<0) return;
                    items.Children.Clear();
                    foreach (var look in bundle.Preview(data.games[target.SelectedIndex]))
                        items.Children.Add(ColorRow(look.name,look));
                    scroll.ScrollToTop();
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

        static Grid ColorRow(string title,Look look)
        {
            var row=Columns(28,0,0,0,0,0);
            row.ColumnDefinitions[0].Width=new GridLength(1.6,GridUnitType.Star);
            var label=Text(title,13,look==null ? "EV.Secondary" : "EV.Link");
            label.ToolTip=title;
            row.Children.Add(label);
            var values=look==null ? null : new[] { look.brightness,look.contrast,look.gamma,look.saturation };
            for (int i=0;i<ColorKeys.Length;i++)
            {
                string key=T(ColorKeys[i]);
                bool enabled=look!=null && look.Uses(i);
                string value=look==null ? key : enabled ? values[i].ToString(i==3 ? "0" : "F2",Locale.Culture) : T("Off");
                var cell=Text(value,13,look==null ? "EV.Secondary" : enabled ? "EV.Text" : "EV.Secondary");
                cell.TextAlignment=TextAlignment.Right;
                cell.ToolTip=look==null ? key : key+"  "+value;
                System.Windows.Automation.AutomationProperties.SetName(cell,(string)cell.ToolTip);
                Grid.SetColumn(cell,i+1);
                row.Children.Add(cell);
            }
            return row;
        }

        ListBox FieldTarget()
        {
            Note(T("TargetGame"));
            var list=new ListBox { MaxHeight=98 };
            foreach(var game in data.games)
            {
                var item=GameRow(game,null,35);
                item.ToolTip=game.title+"    /    "+game.process+".exe";
                list.Items.Add(item);
            }
            Fields.Children.Add(list);
            list.SelectedIndex=data.selectedGame;
            list.ScrollIntoView(list.SelectedItem);
            return list;
        }
    }
}
