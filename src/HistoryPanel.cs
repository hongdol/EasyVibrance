using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        ComboBox HistoryVersion => Find<ComboBox>("HistoryVersion");

        bool selectingHistory, historyChosen;
        void SetUpHistory()
        {
            WatchMenu(HistoryVersion);
            HistoryVersion.SelectionChanged+=(s,e)=>{
                if (selectingHistory) return;
                historyChosen=true;
                DrawChanges();
            };
            HistoryVersion.PreviewMouseWheel+=(s,e)=>{ if (!HistoryVersion.IsDropDownOpen) e.Handled=true; };
            Click("ReleaseLink",()=>{
                if (!(HistoryVersion.SelectedItem is string tag)) return;
                // Build the URL solely from a numeric version, even for future releases.
                var version=ReleaseFeed.ParseVersion(tag);
                string url="https://github.com/hongdol/EasyVibrance/releases/tag/v"+version.ToString(3);
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
                catch (Win32Exception) { Warn(T("LinkFailed")); }
            });
        }

        void LoadHistory(bool refresh=false)
        {
            if (!refresh) historyChosen=false;
            var previous=historyChosen ? HistoryVersion.SelectedItem as string : null;
            var versions=ReleaseHistory.Entries.Select(c=>"v"+c.Version);
            if (staged!=null) versions=new[] { "v"+staged.Version.ToString(3) }.Concat(versions);
            var items=versions.Distinct().ToArray();
            selectingHistory=true;
            try
            {
                HistoryVersion.ItemsSource=items;
                HistoryVersion.SelectedIndex=Math.Max(0,Array.IndexOf(items,previous));
            }
            finally { selectingHistory=false; }
            DrawChanges();
            DrawOffer();
        }

        void DrawChanges()
        {
            var list=Find<StackPanel>("ChangeRows");
            list.Children.Clear();
            if (!(HistoryVersion.SelectedItem is string tag)) return;
            Btn("ReleaseLink").ToolTip="github.com/hongdol/EasyVibrance/releases/tag/"+tag;
            int lang=Array.IndexOf(Locale.Codes,Locale.Normalize(data.language));
            if (staged!=null && tag=="v"+staged.Version.ToString(3))
                AddChange(list,null,staged.Highlights?[lang] ?? T("NotesMissing"));
            else
                foreach (var item in ReleaseHistory.Entries.Where(c=>"v"+c.Version==tag))
                    AddChange(list,item.Kind,item.Text[lang]);
        }

        static void AddChange(StackPanel rows, string kind, string summary)
        {
            var line=new DockPanel { Margin=new Thickness(0,10,0,0) };
            if (kind!=null)
            {
                var badge=new Border { VerticalAlignment=VerticalAlignment.Top, CornerRadius=new CornerRadius(6),
                    Background=ColorOf(kind=="Added" ? "EV.GreenTint" : kind=="Fixed" ? "EV.OrangeTint" : "EV.Tint"),
                    Padding=new Thickness(8,3,8,3), Margin=new Thickness(0,0,10,0),
                    Child=Text(T(kind),12,kind=="Added" ? "EV.Green" : kind=="Fixed" ? "EV.Orange" : "EV.Link") };
                line.Children.Add(badge);
            }
            var text=Text(summary,14,"EV.Text");
            text.TextWrapping=TextWrapping.Wrap;
            text.TextTrimming=TextTrimming.None;
            text.LineHeight=21;
            line.Children.Add(text);
            rows.Children.Add(line);
        }
    }
}
