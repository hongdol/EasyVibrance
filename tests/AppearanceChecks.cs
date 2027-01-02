using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Keys=System.Windows.Forms.Keys;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        void PressButton(string id) => Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        static Game ExampleGame(string title,string process,string code)
        {
            var index=Array.IndexOf(Locale.Codes,code);
            var example=new Game { title=title,process=process,selected=1 };
            example.presets.Add(new Look { name=Locale.T("Original"),effects=0,binding=(int)KeyChord.Default(0) });
            example.presets.Add(new Look { name=new[] { "야간","Night","夜間","Ночь" }[index],
                brightness=.58,contrast=.56,gamma=1.24,saturation=28,effects=Look.AllBits,
                binding=(int)(Keys.Control|Keys.Shift|Keys.F8) });
            return example;
        }

        void Showcase(string code,string theme,Action<string> shot)
        {
            var game=data.games[0];
            var selected=data.selectedGame;
            data.games[0]=ExampleGame(game.title,game.process,code);
            data.selectedGame=0;
            DrawGames();
            shot("ready-"+theme+"-"+code);
            data.games[0]=game;
            data.selectedGame=selected;
            DrawGames();
        }

        void CheckMonitorSelection()
        {
            PressButton("Screen");
            Root.UpdateLayout();
            var choice=Find<RadioButton>("PrimaryOnly");
            Assert(choice.IsChecked==true && choice.Foreground==ColorOf("EV.Link") &&
                Find<Border>("ModeMarker").Background==ColorOf("EV.Tint"),"monitor selection uses accessible ink");
            PressButton("EditorCancel");
        }

        internal void CheckAppearance(string code,string file,Action<string> shot)
        {
            Showcase(code,"light",shot);
            CheckMonitorSelection();
            var light=Root.Background;
            PressButton("Settings");
            Switch("DarkMode").IsChecked=true;
            PressButton("CancelSettings");
            Assert(!data.darkMode && Root.Background==light,"cancel theme change "+code);
            PressButton("Settings");
            Switch("DarkMode").IsChecked=true;
            PressButton("SaveSettings");
            Showcase(code,"dark",shot);
            CheckMonitorSelection();
            Assert(data.darkMode && Library.Open(file).darkMode && Root.Background!=light &&
                Root.Background==ColorOf("EV.Surface"),"dark mode saved and visible "+code);
            PressButton("Settings");
            shot("settings-dark-"+code);
            Switch("ShowChannels").IsChecked=false;
            PressButton("SaveSettings");
            Assert(!Find<Border>("LinkBar").IsVisible && Library.Open(file).hideChannels,"optional links "+code);
            PressButton("Settings");
            Switch("DarkMode").IsChecked=false;
            Switch("ShowChannels").IsChecked=true;
            PressButton("SaveSettings");
            Assert(!Library.Open(file).darkMode && Find<Border>("LinkBar").IsVisible &&
                Root.Background.ToString()==light.ToString(),"restore appearance "+code);
        }

        internal void CheckTour(string file,Action<string> shot)
        {
            bool SendKey(Key key)
            {
                var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(Window),
                    Environment.TickCount,key) { RoutedEvent=Keyboard.PreviewKeyDownEvent };
                Window.RaiseEvent(args);
                return args.Handled;
            }
            Assert(page==DialogPage.Tour && InDialog,"first game offers shortcuts");
            shot("ready-tour-ko");
            PressButton("TourKey0");
            capture(tourKeys[1]);
            Assert(tourSlot==0 && Label("TourHint").Text!="" && !Btn("EditorSubmit").IsEnabled,"reject duplicate preset key");
            capture(Keys.F12);
            Assert(tourSlot==0,"reject reserved key");
            capture(Keys.Control|Keys.F7);
            PressButton("TourKey2");
            capture((Keys)data.appKeys["NewGame"]);
            Assert(tourSlot==2,"reject duplicate dashboard key");
            capture(Keys.Control|Keys.Alt|Keys.F9);
            PressButton("EditorSubmit");
            var image=Find<Border>("TourSample");
            var before=image.Background;
            Assert(practicing && PracticeKey(tourKeys[1]) && before!=image.Background &&
                data.Current.presets.Count==1 && data.Current.Active.Mask==0 &&
                Library.Open(file).Current.Active.Shortcut==KeyChord.Default(0),"practice changes only the sample");
            shot("ready-practice-ko");
            PressButton("EditorCancel");
            Assert(!practicing && tourKeys[0]==(Keys.Control|Keys.F7),"back keeps draft keys");
            PressButton("EditorCancel");
            Assert(!InDialog && data.Current.presets.Count==1 && image.Background==null &&
                data.Current.Active.Shortcut==KeyChord.Default(0),"skip discards changes");
            StartTour();
            PressButton("TourKey1");
            Assert(SendKey(Key.Escape) && tourSlot<0 && InDialog,"escape stops capture before closing tour");
            PressButton("TourKey1");
            Assert(SendKey(Key.F7) && tourSlot<0,"dashboard key event commits tour shortcut");
            PressButton("EditorSubmit");
            var sample=Find<Border>("TourSample");
            var original=sample.Background;
            Assert(SendKey(Key.F7) && sample.Background!=original,"routed shortcut switches practice sample");
            PressButton("EditorSubmit");
            var saved=Library.Open(file);
            Assert(!InDialog && saved.skipKeyTour && saved.Current.presets.Count==2 &&
                saved.Current.Active.Mask==0 && saved.Current.presets[1].Shortcut==Keys.F7 &&
                saved.Current.presets[1].Mask==Look.ColorBit,"finish persists two presets with original active");
        }
    }
}
