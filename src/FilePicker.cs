using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        Action dismissPicker;
        string lastDirectory;

        // This overlay leaves the edit/import dialog and its unsaved inputs intact.
        internal void PickFile(string extension, string suggested, Action<string> selected)
        {
            bool save = suggested!=null;
            var content = new StackPanel();
            var card = new Border { Child=content, Width=610, VerticalAlignment=VerticalAlignment.Center,
                Style=(Style)Root.Resources["panel"], Padding=new Thickness(22) };
            var overlay = new Border { Background=ColorOf("#CC080B14"), Child=card };
            Grid.SetRowSpan(overlay,3);
            KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
            Root.Children.Add(overlay);
            var previous=Keyboard.FocusedElement;
            dismissPicker=()=>{
                Root.Children.Remove(overlay);
                dismissPicker=null;
                if(previous!=null) Keyboard.Focus(previous);
            };

            var heading=Text((save ? T("SaveFile") : T("OpenFile"))+"   ·   "+extension,18);
            heading.Margin=new Thickness(0,0,0,14);
            content.Children.Add(heading);
            var pathRow=Columns(42,0,50,50);
            var directory=new TextBox { MaxLength=2048 };
            var up=new Button {Content="↑",Margin=new Thickness(6,0,0,0),ToolTip=T("ParentFolder")};
            var go=new Button {Content="→",Margin=new Thickness(6,0,0,0),ToolTip=T("Browse")};
            Put(pathRow,directory,up,go);
            content.Children.Add(pathRow);
            var shortcuts = new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,8,0,8) };
            content.Children.Add(new ScrollViewer { Content=shortcuts, VerticalScrollBarVisibility=ScrollBarVisibility.Disabled });
            var list=new ListBox { Height=288 };
            content.Children.Add(list);
            var name=new TextBox { Text=suggested==null ? "" : suggested+extension, MaxLength=2048,
                Margin=new Thickness(0,10,0,6) };
            content.Children.Add(name);
            var error=Text("",13,"#FFA89B");
            content.Children.Add(error);
            var buttons=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
                Margin=new Thickness(0,10,0,0) };
            var cancel=new Button { Content=T("Cancel") };
            string caption=save ? T("Save") : T("OpenFile");
            var accept=new Button { Content=caption, Style=(Style)Root.Resources["primary"],Margin=new Thickness(10,0,0,0) };
            buttons.Children.Add(cancel);
            buttons.Children.Add(accept);
            content.Children.Add(buttons);
            string here=null, overwrite=null;
            int generation=0;
            Action<string> visit=null;
            Action acceptFile=()=>{
                try
                {
                    string input=name.Text.Trim().Trim('"');
                    if (String.IsNullOrWhiteSpace(input) || here==null) return;
                    string file=Path.GetFullPath(Path.Combine(here,input));
                    if (Directory.Exists(file)) { visit(file); return; }
                    if (save && !file.EndsWith(extension,StringComparison.OrdinalIgnoreCase)) file+=extension;
                    if (!file.EndsWith(extension,StringComparison.OrdinalIgnoreCase) ||
                        (!save && !File.Exists(file)) || !Directory.Exists(Path.GetDirectoryName(file)))
                        throw new ArgumentException(T("BadFile")+"  "+extension);
                    if (save && File.Exists(file) && overwrite!=file)
                    {
                        overwrite=file;
                        error.Text=T("Exists");
                        accept.Content=T("Overwrite");
                        return;
                    }
                    lastDirectory=Path.GetDirectoryName(file);
                    dismissPicker();
                    TryAction(()=>selected(file));
                }
                catch(Exception ex) { error.Text=ex.Message; }
            };
            visit=async path=>{
                int request=++generation;
                accept.IsEnabled=false;
                list.Items.Clear();
                overwrite=null;
                accept.Content=caption;
                error.Text="";
                try
                {
                    string folder=Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
                    var entries=await Task.Run(()=>Directory.EnumerateDirectories(folder)
                        .OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase)
                        .Select(x=>new { File=x, Folder=true })
                        .Concat(Directory.EnumerateFiles(folder,"*"+extension)
                            .Where(x=>x.EndsWith(extension,StringComparison.OrdinalIgnoreCase))
                            .OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase)
                            .Select(x=>new { File=x, Folder=false })).ToArray());
                    if (generation!=request || overlay.Parent==null) return;
                    here=directory.Text=folder;
                    if (!save) name.Text="";
                    foreach (var entry in entries)
                    {
                        var row=Columns(30,28,0);
                        var glyph=Text(entry.Folder ? "\uE8B7" : "\uE8A5",14,entry.Folder ? "#B9A7FF" : "#5DE1C4");
                        glyph.FontFamily=new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
                        Put(row,glyph,Text(Path.GetFileName(entry.File)));
                        row.Tag=Tuple.Create(entry.File,entry.Folder);
                        list.Items.Add(row);
                    }
                    accept.IsEnabled=true;
                }
                catch(Exception ex)
                {
                    if (generation==request) error.Text=ex.Message;
                }
            };
            Action<string,string> shortcut=(title,path)=>{
                var button=new Button { Content=title, Height=30,Margin=new Thickness(0,0,5,0), Padding=new Thickness(9,0,9,0) };
                button.Click+=(s,e)=>visit(path);
                shortcuts.Children.Add(button);
            };
            string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            shortcut(T("Desktop"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            shortcut(T("Documents"),docs);
            shortcut(T("Downloads"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
            foreach (var drive in Directory.GetLogicalDrives()) shortcut(drive.TrimEnd('\\'),drive);
            Action activate=()=>{
                if (!(list.SelectedItem is Grid row)) return;
                var entry=row.Tag as Tuple<string,bool>;
                if (entry.Item2) visit(entry.Item1);
                else { name.Text=Path.GetFileName(entry.Item1); acceptFile(); }
            };
            list.SelectionChanged+=(s,e)=>{
                if (list.SelectedItem is Grid row && row.Tag is Tuple<string,bool> entry && !entry.Item2)
                    name.Text=Path.GetFileName(entry.Item1);
            };
            list.MouseDoubleClick+=(s,e)=>{
                if (ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject)!=null) activate();
            };
            list.KeyDown+=(s,e)=>{ if(e.Key==Key.Enter) { e.Handled=true; activate(); } };
            directory.KeyDown+=(s,e)=>{ if(e.Key==Key.Enter) { e.Handled=true; visit(directory.Text); } };
            name.KeyDown+=(s,e)=>{ if(e.Key==Key.Enter && accept.IsEnabled) { e.Handled=true; acceptFile(); } };
            name.TextChanged+=(s,e)=>{ overwrite=null; accept.Content=caption; error.Text=""; };
            go.Click+=(s,e)=>visit(directory.Text);
            up.Click+=(s,e)=>{ if (here!=null) visit(Directory.GetParent(here)?.FullName ?? here); };
            cancel.Click+=(s,e)=>dismissPicker();
            accept.Click+=(s,e)=>acceptFile();
            directory.Focus();
            visit(lastDirectory ?? (extension==".exe" ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) : docs));
        }
    }
}
