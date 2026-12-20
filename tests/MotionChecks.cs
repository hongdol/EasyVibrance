using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static EasyVibrance.Checks;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // The preview window is offscreen and never activated. Exercise real WPF
        // clocks independently of the runner's accessibility preferences.
        void CheckMotion(Action<string> shot, Action<int> toggle)
        {
            Assert(preview && !InDialog && !MotionAllowed,"static screenshots use reduced motion");
            var preference=motionPreference;
            var game=data.Current;
            int selected=game.selected;
            var panel=Find<Border>("EditorPanel");
            var marker=Find<Border>("ModeMarker");
            var shade=Find<Border>("Shade");
            var manual=Find<RadioButton>("PickDisplays");
            void Frames(string name,int count,int step=33)
            {
                Root.UpdateLayout();
                var clocks=transitions.Values.ToArray();
                for (int i=0;i<count;i++)
                {
                    foreach (var clock in clocks)
                        clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(i*step),TimeSeekOrigin.BeginTime);
                    shot("preset-motion-"+name+"-"+i.ToString("D2"));
                }
            }
            try
            {
                Screens();
                manual.IsChecked=true;
                Assert(Grid.GetColumn(marker)==2 && shade.Opacity==1 && transitions.Count==0,
                    "reduced motion still updates the monitor selection and backdrop");
                CloseDialog();
                Assert(shade.Opacity==0 && !idle.IsEnabled,"no delayed work when motion is disabled");
                game.selected=0;
                DrawLooks();
                Root.UpdateLayout();
                Frames("rest",1);

                motionPreference=()=>true;
                game.selected=selected;
                DrawLooks();
                Assert(crests.All(c=>c.HasAnimatedProperties) && bars[2].Value==185 && switches[2].IsChecked==true,
                    "preset morph does not animate or delay actual color values");
                Frames("look",13);
                StopMotion();
                Screens();
                Assert(InDialog && editingMonitors && panel.HasAnimatedProperties,"editor accepts input during entry");
                Frames("open",7);
                StopMotion();
                manual.IsChecked=true;
                Assert(Grid.GetColumn(marker)==2 && marker.RenderTransform.HasAnimatedProperties,"monitor indicator moves independently of selection");
                Frames("mode",7);
                StopMotion();
                DiagnosticChecks.WaitFor(()=>((Border)Find<StackPanel>("MonitorRows").Children[1]).IsLoaded,"monitor switch loaded");
                toggle(1);
                Assert(transitions.Keys.Any(k=>k.Item2==TranslateTransform.XProperty),"monitor knob slides");
                Frames("switch",6);
                toggle(1);
                toggle(1);
                DiagnosticChecks.WaitFor(()=>transitions.Count==0,"rapid switch reversals settle");
                var row=(Grid)((Border)Find<StackPanel>("MonitorRows").Children[1]).Child;
                var box=(CheckBox)row.Children[3];
                var knob=(Grid)box.Template.FindName("knob",box);
                Assert(box.IsChecked==true && knob.HorizontalAlignment==HorizontalAlignment.Right &&
                    ((TranslateTransform)knob.RenderTransform).X==0 && ((UIElement)box.Template.FindName("ink",box)).Opacity==1,
                    "settled knob position and contrast match the last input");
                CloseDialog();
                Assert(!InDialog && !editingMonitors && !shade.IsHitTestVisible,"closing releases input immediately");
                Frames("close",5);
                StopMotion();

                ScheduleIdle();
                lastInput=unchecked(Environment.TickCount-8000);
                IdleAccent();
                Assert(!idle.IsEnabled && crests.All(c=>c.HasAnimatedProperties),"idle gesture is a single pass");
                Frames("idle",30,100);
                StopMotion();
                Assert(!crests.Any(c=>c.HasAnimatedProperties),"idle clocks detached");

                Screens();
                CloseDialog();
                Screens();
                manual.IsChecked=true;
                Find<RadioButton>("AllDisplays").IsChecked=true;
                Assert(Grid.GetColumn(marker)==1 && InDialog,"rapid changes keep the last selection");
                DiagnosticChecks.WaitFor(()=>transitions.Count==0,"completed clocks released");
                Assert(panel.Opacity==1 && shade.Opacity==1 && ((TranslateTransform)marker.RenderTransform).X==0,
                    "settled dialog and marker match final layout");
                CloseDialog();
                motionPreference=()=>false;
                RefreshMotion();
                Assert(!idle.IsEnabled && shade.Opacity==0 && transitions.Count==0,"disabling motion cancels a transition");
                motionPreference=()=>true;
                ScheduleIdle();
                ShapeWave(true);
                Window.Hide();
                Assert(!idle.IsEnabled && !MotionAllowed && transitions.Count==0,"hidden window has no scheduled effects");
            }
            finally
            {
                motionPreference=preference;
                if (InDialog) CloseDialog();
                StopMotion();
                game.selected=selected;
                DrawLooks();
                Window.Show();
            }
        }
    }
}
