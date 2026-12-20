using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    // The foreground watcher matches by process name. Never persist a window title or PID.
    internal sealed class RunningApp
    {
        internal readonly string FileName, Title;
        internal RunningApp(string process, string title)
        {
            FileName = process + ".exe";
            Title = (title ?? "").Trim();
        }

        internal static IEnumerable<RunningApp> Filter(IEnumerable<RunningApp> apps, string search)
        {
            string term = search.Trim();
            return apps.Where(x => x.FileName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   x.Title.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderByDescending(x => x.Title.Length != 0)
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
                        result.Add(new RunningApp(name, title));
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
        void ShowProcesses(StackPanel panel, Action<string> choose)
        {
            if (panel.Visibility==Visibility.Visible) { panel.Visibility=Visibility.Collapsed; return; }
            panel.Children.Clear();
            panel.Visibility=Visibility.Visible;
            var top=Columns(40,0,124);
            var search=new TextBox { MaxLength=128 };
            AutomationProperties.SetName(search,T("ProcessSearch"));
            var refresh=new Button { Content=T("Refresh"), Margin=new Thickness(8,0,0,0) };
            Put(top,search,refresh);
            panel.Children.Add(top);
            var hint=Text(T("ProcessSearch"),13,"#B9C3DC");
            hint.TextWrapping=TextWrapping.Wrap;
            hint.Margin=new Thickness(0,6,0,4);
            panel.Children.Add(hint);
            var list=new ListBox { Height=154 };
            AutomationProperties.SetName(list,T("Running"));
            panel.Children.Add(list);
            var entries=new List<RunningApp>();
            Action render=()=>{
                list.Items.Clear();
                foreach (var item in RunningApp.Filter(entries,search.Text))
                {
                    var row=Columns(32,0,0);
                    row.Tag=item;
                    row.ToolTip=item.FileName+(item.Title.Length>0 ? "\n"+item.Title : "");
                    AutomationProperties.SetName(row,(string)row.ToolTip);
                    var file=Text(item.FileName,14,"#D3C9FF");
                    file.Margin=new Thickness(0,0,12,0);
                    Put(row,file,Text(item.Title,13,"#B6BFD6"));
                    list.Items.Add(row);
                }
                hint.Text=T(list.Items.Count==0 ? "NoProcesses" : "ProcessSearch");
                if (list.Items.Count>0) list.ScrollIntoView(list.Items[0]);
            };
            Action accept=()=>{
                if (list.SelectedItem is Grid row) choose(((RunningApp)row.Tag).FileName);
            };
            list.PreviewMouseLeftButtonUp+=(s,e)=>{
                var container=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
                if (container!=null && container.IsSelected) accept();
            };
            list.KeyDown+=(s,e)=>{ if (e.Key==Key.Enter) { e.Handled=true; accept(); } };
            search.KeyDown+=(s,e)=>{
                if (list.Items.Count==0 || (e.Key!=Key.Down && e.Key!=Key.Enter)) return;
                e.Handled=true;
                list.SelectedIndex=0;
                if (e.Key==Key.Enter) accept();
                else list.Focus();
            };
            search.TextChanged+=(s,e)=>{ if (refresh.IsEnabled) render(); };
            async void Reload()
            {
                refresh.IsEnabled=false;
                list.Items.Clear();
                hint.Text=T("LoadingApps");
                var dispatcher=panel.Dispatcher;
                List<RunningApp> snapshot=null;
                try { snapshot=await Task.Run(RunningApp.Snapshot).ConfigureAwait(false); }
                catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception ||
                                           ex is NotSupportedException || ex is UnauthorizedAccessException)
                {
                    AppLog.Error("process.list",ex);
                }
                if (dispatcher.HasShutdownStarted) return;
                _=dispatcher.BeginInvoke(new Action(()=>{
                    if (disposed || list.Parent!=panel || panel.Parent!=Fields || panel.Visibility!=Visibility.Visible) return;
                    refresh.IsEnabled=true;
                    if (snapshot==null) { hint.Text=T("ProcessError"); return; }
                    entries=snapshot;
                    render();
                }));
            }
            refresh.Click+=(s,e)=>Reload();
            search.Focus();
            Reload();
        }
    }
}
