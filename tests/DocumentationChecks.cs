using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Keys=System.Windows.Forms.Keys;
using static EasyVibrance.Checks;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Render the application itself. Keep each language isolated from the
        // test suite's sample names, deferred updates and simulated failures.
        internal static void Documentation(string scratch,Action<Dashboard,string> capture)
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            foreach (var code in Codes)
            {
                Locale.Select(code);
                var model=new Library { language=code };
                model.games.Add(ExampleGame("Escape from Tarkov","EscapeFromTarkov",code));
                model.games.Add(new Game { title="Escape from Tarkov Arena",process="EscapeFromTarkovArena",
                    presets={ new Look { name=T("Original"),effects=0,binding=(int)KeyChord.Default(0) } } });
                using(var view=new Dashboard(model,scratch,true))
                {
                    view.Window.WindowStartupLocation=WindowStartupLocation.Manual;
                    view.Window.Left=view.Window.Top=-6400;
                    view.Window.ShowInTaskbar=view.Window.ShowActivated=false;
                    view.Window.Show();
                    view.DocumentationViews(name=>capture(view,"docs-"+name+"-"+code));
                }
            }
            app.Shutdown();
        }

        void DocumentationViews(Action<string> shot)
        {
            var screen=new MonitorInfo { Number=1,Id="panel",Device="DISPLAY1",Primary=true,
                TargetCount=1,Resolution="2560 × 1440" };
            monitors=new[] { screen };
            modes[screen]=ColorMode.Sdr;
            vendors[screen]="NVIDIA";
            outputsReady=true;
            DrawGames();
            Report(T("Saved"));
            shot("dashboard");
            data.darkMode=true;
            ApplyAppearance();
            shot("dark");
            data.darkMode=false;
            ApplyAppearance();

            screen.Color=DisplayColor.Decode(1,0xd7,"LG ULTRAGEAR");
            modes[screen]=screen.Color.Mode;
            screen.LastCheck=Tuple.Create(data.Current.Active.Snapshot(),Look.ColorBit);
            ScreenLabel();
            OpenColorGuide();
            shot("auto-color");
            Assert(Btn("ConfigureAcm").IsVisible && !Btn("OpenDisplay").IsVisible,"document optional Windows steps");
            CloseDialog();

            screen.Color=default;
            screen.LastCheck=null;
            modes[screen]=ColorMode.Hdr;
            ScreenLabel();
            OpenGuide(monitors);
            PressButton("HdrToggle");
            shot("hdr-guide");
            CloseDialog();
            PressButton("Screen");
            var card=(Border)Find<StackPanel>("MonitorRows").Children[0];
            var trial=(CheckBox)((Grid)((Grid)card.Child).Children[4]).Children[1];
            trial.IsChecked=true;
            trial.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            shot("hdr");
            CloseDialog();

            modes[screen]=ColorMode.Sdr;
            DrawLooks();
            UpdateStatus(UpdateState.Current);
            Updates();
            shot("updates");
            var version=ReleaseFeed.Installed;
            staged=new ReleaseFeed { Version=new Version(version.Major,version.Minor,version.Build+1,0),
                Size=640*1024,Digest=new string('a',64),Details=Codes.Select((code,index)=>
                    ReleaseHistory.Entries.Take(3).Select(c=>new ReleaseHistory.Note {
                        Title=Locale.ForLanguage(c.Kind,index),Summary=c.Text[index],
                        Detail=Locale.ForLanguage("KeepProfiles",index)
                    }).ToArray()).ToArray() };
            LoadHistory(true);
            UpdateStatus(UpdateState.Ready);
            RefreshUpdateLanguage();
            shot("ready");
            Assert(Label("EditorGame").Text.StartsWith("v"+version.ToString(3)) &&
                Find<ScrollViewer>("EditorBody").ScrollableHeight==0,"document current update and sample offer");
            staged=null;
            CloseDialog();
        }
    }
}
