using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    // The foreground watcher matches by process name. Never persist a window title or PID.
    internal sealed class RunningApp
    {
        internal readonly string FileName, Title, Executable;
        internal RunningApp(string process, string title, string executable=null)
        {
            FileName = process + ".exe";
            Title = (title ?? "").Trim();
            Executable = executable;
        }

        // Request only image-path metadata, without reading process memory or loading modules.
        [DllImport("kernel32.dll")]
        static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags,
            StringBuilder path, ref int length);

        internal static string ExecutablePath(int pid, string name)
        {
            const uint queryLimitedInformation=0x1000;
            using (var handle=OpenProcess(queryLimitedInformation,false,pid))
            {
                if (handle.IsInvalid) return null;
                int length=2048;
                var buffer=new StringBuilder(length);
                if (!QueryFullProcessImageName(handle,0,buffer,ref length)) return null;
                string path=buffer.ToString();
                // An exited process's ID may already belong to another executable.
                return String.Equals(Path.GetFileName(path),name+".exe",StringComparison.OrdinalIgnoreCase)
                    ? path : null;
            }
        }

        // Old profiles selected by process name have no saved path. Never rewrite them during drawing.
        internal static string FindExecutable(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return null;
            try
            {
                using (var self=Process.GetCurrentProcess())
                {
                    var matches=Process.GetProcessesByName(name);
                    try
                    {
                        foreach (var p in matches)
                            if (p.SessionId==self.SessionId && ExecutablePath(p.Id,name) is string path) return path;
                    }
                    finally { foreach (var p in matches) p.Dispose(); }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception ||
                ex is NotSupportedException || ex is ArgumentException || ex is UnauthorizedAccessException) { }
            return null;
        }

        internal static IEnumerable<RunningApp> Filter(IEnumerable<RunningApp> apps, string search)
        {
            string term = search.Trim();
            return apps.Where(x => x.FileName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   x.Title.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderByDescending(x => x.Title.Length != 0)
                .ThenByDescending(x => x.Executable != null)
                .ThenBy(x => x.FileName, StringComparer.OrdinalIgnoreCase)
                .GroupBy(x => x.FileName, StringComparer.OrdinalIgnoreCase).Select(g => g.First());
        }

        internal static List<RunningApp> Snapshot()
        {
            var result = new List<RunningApp>();
            using (var self = Process.GetCurrentProcess())
            {
                int session = self.SessionId;
                string ownName = self.ProcessName;
                foreach (var process in Process.GetProcesses())
                using (process)
                {
                    try
                    {
                        if (process.SessionId != session) continue;
                        string name = process.ProcessName;
                        if (String.IsNullOrWhiteSpace(name) ||
                            String.Equals(name, ownName, StringComparison.OrdinalIgnoreCase)) continue;
                        string title = "";
                        try { title = process.MainWindowTitle; }
                        catch (Win32Exception) { } // Some games expose only their process name.
                        result.Add(new RunningApp(name, title, ExecutablePath(process.Id,name)));
                    }
                    catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception ||
                                               ex is NotSupportedException || ex is ArgumentException)
                    {
                        // The process may have exited since enumeration.
                    }
                }
            }
            return result;
        }
    }

    internal sealed partial class Dashboard
    {
        readonly List<RunningApp> entries = new List<RunningApp>();
        ApplicationIcons pickerIcons;
        Func<List<RunningApp>> readProcesses;
        int processRequest;
        Game editingGame;
        ListBox Results => Find<ListBox>("ProcessResults");
        TextBox Query => Find<TextBox>("ProcessQuery");
        TextBox GameFile => Find<TextBox>("GameFile");
        TextBox GameTitle => Find<TextBox>("GameNameInput");

        void SetUpGameEditor()
        {
            Click("BrowseGame", () => TryAction(() => PickFile(".exe",null,ChooseFile)));
            Click("RefreshProcesses", ReloadProcesses);
            GameTitle.TextChanged += (s,e) => Label("TitleHint").Visibility =
                GameTitle.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
            GameFile.TextChanged += (s,e) => {
                if (pickerIcons==null) return;
                RefreshSource();
                Results.SelectedIndex=-1;
            };
            Query.TextChanged += (s,e) => {
                Label("QueryHint").Visibility=Query.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
                if (pickerIcons!=null && Btn("RefreshProcesses").IsEnabled && entries.Count>0) RenderProcesses();
            };
            Results.PreviewMouseLeftButtonUp += (s,e) => {
                var row=ItemsControl.ContainerFromElement(Results,e.OriginalSource as DependencyObject) as ListBoxItem;
                if (row!=null && row.IsSelected) AcceptProcess();
            };
            Results.KeyDown += (s,e) => { if (e.Key==Key.Enter) { e.Handled=true; AcceptProcess(); } };
            Query.KeyDown += (s,e) => {
                if (Results.Items.Count==0 || (e.Key!=Key.Down && e.Key!=Key.Enter)) return;
                e.Handled=true;
                Results.SelectedIndex=0;
                if (e.Key==Key.Enter) AcceptProcess();
                else
                {
                    Results.ScrollIntoView(Results.SelectedItem);
                    (Results.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
                }
            };
        }

        internal void EditGame(Game game, Func<List<RunningApp>> snapshotProvider=null)
        {
            Open(T(game==null ? "AddGame" : "EditGame"),DialogPage.Game);
            editingGame=game;
            readProcesses=snapshotProvider ?? RunningApp.Snapshot;
            if (preview && snapshotProvider==null) readProcesses=()=>new List<RunningApp>();
            Query.Clear();
            GameTitle.Text=game?.title ?? "";
            Label("TitleHint").Visibility=GameTitle.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
            GameFile.Text=game?.executable ?? game?.process ?? "";
            pickerIcons=new ApplicationIcons();
            Btn("EditorSubmit").Content=T(game==null ? "AddGame" : "Save");
            RefreshSource(game?.executable,game?.process);
            if (game==null) Query.Focus(); else GameFile.Focus();
            ReloadProcesses();
        }

        void ClearPicker()
        {
            if (pickerIcons==null) return;
            processRequest++;
            pickerIcons=null;
            editingGame=null;
            readProcesses=null;
            entries.Clear();
            Results.Items.Clear();
            Find<Border>("GamePicture").Child=null;
            GameFile.Clear();
            GameFile.ToolTip=null;
            GameTitle.Clear();
            Query.Clear();
        }

        void RefreshSource(string path=null,string legacy=null)
        {
            Label("Error").Text="";
            Label("SourceHint").Visibility=GameFile.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
            Btn("EditorSubmit").IsEnabled=!String.IsNullOrWhiteSpace(GameFile.Text);
            GameFile.ToolTip=GameFile.Text.Length>0 ? GameFile.Text : T("GameHint");
            Find<Border>("GamePicture").Child=pickerIcons.Picture(path,28,legacy);
        }

        void ChooseFile(string source)
        {
            GameFile.Text=source;
            GameFile.CaretIndex=source.Length;
            GameFile.ScrollToEnd();
            RefreshSource(Path.IsPathRooted(source) ? source : null);
            GameTitle.Focus();
            GameTitle.SelectAll();
        }

        void AcceptProcess()
        {
            if (!(Results.SelectedItem is Grid row) || !(row.Tag is RunningApp item)) return;
            ChooseFile(item.Executable ?? item.FileName);
            Results.SelectedItem=row;
        }

        void SaveGame()
        {
            bool first=data.games.Count==0 && editingGame==null && !data.skipKeyTour;
            data.Configure(editingGame,GameTitle.Text,GameFile.Text);
            if (first) data.skipKeyTour=true;
            CloseDialog();
            DrawGames();
            Changed();
            if (first) StartTour();
        }

        void ProcessMessage(string key,string glyph)
        {
            Label("ProcessCount").Text="";
            Label("ProcessMessageIcon").Text=glyph;
            Label("ProcessHint").Text=T(key);
            Find<StackPanel>("ProcessMessage").Visibility=Visibility.Visible;
        }

        void RenderProcesses()
        {
            Results.Items.Clear();
            foreach (var item in RunningApp.Filter(entries,Query.Text))
            {
                var row=Columns(42,40,0,0);
                row.Tag=item;
                bool showTitle=item.Title.Length>0 && !String.Equals(item.Title,item.FileName,StringComparison.OrdinalIgnoreCase);
                row.ToolTip=item.FileName+(showTitle ? "\n"+item.Title : "");
                AutomationProperties.SetName(row,(string)row.ToolTip);
                var file=Text(item.FileName,14);
                file.Margin=new Thickness(0,0,14,0);
                file.FontWeight=FontWeights.SemiBold;
                Put(row,pickerIcons.Picture(item.Executable,26),file,Text(showTitle ? item.Title : "",13,"EV.Secondary"));
                Results.Items.Add(row);
                if (String.Equals(GameFile.Text,item.Executable ?? item.FileName,StringComparison.OrdinalIgnoreCase))
                    Results.SelectedItem=row;
            }
            if (Results.Items.Count==0) { ProcessMessage("NoProcesses","\uE721"); return; }
            Find<StackPanel>("ProcessMessage").Visibility=Visibility.Collapsed;
            Label("ProcessCount").Text=Results.Items.Count.ToString();
            Results.ScrollIntoView(Results.SelectedItem ?? Results.Items[0]);
        }

        async void ReloadProcesses()
        {
            int request=++processRequest;
            var refresh=Btn("RefreshProcesses");
            refresh.IsEnabled=false;
            entries.Clear();
            Results.Items.Clear();
            ProcessMessage("LoadingApps","\uE72C");
            List<RunningApp> snapshot=null;
            try { snapshot=await Task.Run(readProcesses); }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception ||
                                       ex is NotSupportedException || ex is UnauthorizedAccessException)
            {
                AppLog.Error("process.list",ex);
            }
            if (disposed || request!=processRequest) return;
            refresh.IsEnabled=true;
            if (snapshot==null) { ProcessMessage("ProcessError","\uE7BA"); return; }
            entries.AddRange(snapshot);
            RenderProcesses();
        }
    }
}
