using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

        // Downloaded notes vary in length. Prefer a phrase boundary in two-line
        // labels, but leave explicit newlines, longer text and codes to WPF.
        internal static string BalanceNote(string source,string language,double width,Func<string,double> measure)
        {
            if (width<=0 || source.Length<12 || source.Length>320 || source.IndexOf('\n')>=0) return source;
            double full=measure(source);
            if (full<=width || full>width*2) return source;
            int split=-1, best=int.MaxValue;
            for (int i=source.Length/3; i<=source.Length*2/3; i++)
            {
                char prev=source[i-1], next=source[i];
                bool end="。！？、，.!?,".IndexOf(prev)>=0;
                if (next!=' ' && !(language=="ja" && (end || "はがをにでとも".IndexOf(prev)>=0))) continue;
                if (language=="ru" && i>=2 && source[i-2]==' ') continue;
                if (language=="ja" && "。、！？）」』】".IndexOf(next)>=0) continue;
                int score=Math.Abs(source.Length-2*i)-(end ? source.Length/5 : 0);
                if (score<best) { best=score; split=i; }
            }
            if (split<0) return source;
            string left=source.Substring(0,split).TrimEnd(), right=source.Substring(split).TrimStart();
            if (right.Length==0 || ".,!?、。）」』】".IndexOf(right[0])>=0 ||
                measure(left)>width || measure(right)>width) return source;
            return left+"\n"+right;
        }

        static void WrapNote(TextBlock label)
        {
            label.TextWrapping=TextWrapping.Wrap;
            label.TextTrimming=TextTrimming.None;
            string source=label.Text;
            if (source.Contains("\n")) return;
            var language=Locale.Culture.TwoLetterISOLanguageName;
            label.SizeChanged+=(s,e)=>{
                if (!e.WidthChanged || e.NewSize.Width<=0 ||
                    (label.Text==source && e.NewSize.Height<=label.LineHeight+1)) return;
                var probe=new TextBlock { Language=label.Language, FontFamily=label.FontFamily,
                    FontSize=label.FontSize, FontWeight=label.FontWeight, UseLayoutRounding=label.UseLayoutRounding };
                TextOptions.SetTextFormattingMode(probe,TextOptions.GetTextFormattingMode(label));
                label.Text=BalanceNote(source,language,e.NewSize.Width,value=>{
                    probe.Text=value;
                    probe.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                    return probe.DesiredSize.Width;
                });
            };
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
            WrapNote(text);
            text.LineHeight=21;
            line.Children.Add(text);
            rows.Children.Add(line);
        }
    }
}
