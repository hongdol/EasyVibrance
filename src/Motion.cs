using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Animate only presentation properties. The final layout, focus and model
        // are valid immediately, even if a transition is interrupted or skipped.
        readonly Dictionary<Tuple<IAnimatable,DependencyProperty>,AnimationClock> transitions =
            new Dictionary<Tuple<IAnimatable,DependencyProperty>,AnimationClock>();
        readonly DispatcherTimer idle = new DispatcherTimer { Interval=TimeSpan.FromSeconds(7) };
        int lastInput;
        Func<bool> motionPreference;
        bool MotionAllowed => Root!=null && !disposed && Window.IsVisible && Window.WindowState!=WindowState.Minimized &&
            session?.Active!=true && motionPreference();

        void SetUpWindowMotion()
        {
            motionPreference=()=>!preview && Window.IsActive && SystemParameters.ClientAreaAnimation &&
                !SystemParameters.HighContrast;
            SystemParameters.StaticPropertyChanged+=MotionSettingsChanged;
            Window.Activated+=(s,e)=>ScheduleIdle();
            Window.Deactivated+=(s,e)=>StopMotion();
            Window.StateChanged+=(s,e)=>RefreshMotion();
            Window.IsVisibleChanged+=(s,e)=>RefreshMotion();
            Window.PreviewKeyDown+=(s,e)=>ScheduleIdle();
            Window.PreviewMouseDown+=(s,e)=>ScheduleIdle();
            Window.PreviewMouseWheel+=(s,e)=>ScheduleIdle();
            Window.PreviewMouseMove+=PointerMoved;
            Window.MouseLeave+=(s,e)=>{ lastHit=null; hovered=null; };
            idle.Tick+=(s,e)=>IdleAccent();
        }

        void SetUpMotion()
        {

            Root.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler(SwitchChanged),true);
            Root.AddHandler(ToggleButton.UncheckedEvent,new RoutedEventHandler(SwitchChanged),true);
            Root.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>{
                var button=e.OriginalSource as Button;
                if (button!=null && button.IsVisible && button.IsEnabled && MotionAllowed)
                    Fade(button,.76,110);
            }),true);
            Root.AddHandler(ListBoxItem.SelectedEvent,new RoutedEventHandler((s,e)=>{
                if (!updating && e.OriginalSource is ListBoxItem row && row.IsLoaded && row.IsVisible)
                    Fade(row,.8,125);
            }),true);
            Root.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((s,e)=>DragAccent(e.OriginalSource,0)),true);
            Root.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((s,e)=>DragAccent(e.OriginalSource,.26)),true);
            WatchMenu(Find<ComboBox>("Language"));
        }

        void MotionSettingsChanged(object sender,PropertyChangedEventArgs args)
        {
            if (args.PropertyName=="ClientAreaAnimation" || args.PropertyName=="HighContrast")
                RefreshMotion();
        }

        void RefreshMotion()
        {
            if (MotionAllowed) ScheduleIdle(); else StopMotion();
        }

        void StopMotion()
        {
            idle.Stop();
            lastHit=null;
            hovered=null;
            foreach (var key in transitions.Keys.ToArray()) StopTransition(key);
        }

        void StopTransition(Tuple<IAnimatable,DependencyProperty> key)
        {
            if (!transitions.TryGetValue(key,out var clock)) return;
            transitions.Remove(key);
            key.Item1.ApplyAnimationClock(key.Item2,null);
            clock.Controller.Remove();
        }

        void Play(IAnimatable target, DependencyProperty property, AnimationTimeline timeline)
        {
            var key=Tuple.Create(target,property);
            StopTransition(key);
            timeline.FillBehavior=FillBehavior.Stop;
            var clock=timeline.CreateClock();
            clock.Completed+=(s,e)=>{
                if (transitions.TryGetValue(key,out var latest) && latest==clock) StopTransition(key);
            };
            transitions.Add(key,clock);
            target.ApplyAnimationClock(property,clock);
        }

        static Duration Ms(double ms) => new Duration(TimeSpan.FromMilliseconds(ms));
        static IEasingFunction Ease() => new CubicEase { EasingMode=EasingMode.EaseOut };

        void Settle(IAnimatable target,DependencyProperty property,double from,int ms)
        {
            Play(target,property,new DoubleAnimation { From=from,Duration=Ms(ms),EasingFunction=Ease() });
        }

        void Fade(UIElement item,double from,int ms)
        {
            if (MotionAllowed) Settle(item,UIElement.OpacityProperty,from,ms);
        }

        void Slide(FrameworkElement item,double delta,int ms,bool horizontal=false)
        {
            if (!MotionAllowed) return;
            var offset=item.RenderTransform as TranslateTransform;
            if (offset==null || offset.IsFrozen) item.RenderTransform=offset=new TranslateTransform();
            var axis=horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty;
            // Long moves across the monitor selector need a gentler start.
            Play(offset,axis,new DoubleAnimation {
                From=delta+(double)offset.GetValue(axis),Duration=Ms(ms),
                EasingFunction=Math.Abs(delta)>60 ? new SineEase { EasingMode=EasingMode.EaseInOut } : Ease()
            });
        }

        void DialogMotion(Border panel)
        {
            var shade=Find<Border>("Shade");
            double start=shade.Opacity;
            StopMotion();
            shade.Opacity=panel==null ? 0 : 1;
            if (panel==null) ScheduleIdle();
            if (!MotionAllowed) return;
            Fade(shade,start,panel==null ? 100 : 150);
            if (panel==null) return;
            Fade(panel,.88,125);
            Slide(panel,7,170);
        }

        void DragAccent(object source,double from)
        {
            if (source is Thumb thumb && thumb.Template?.FindName("halo",thumb) is Ellipse halo)
                Fade(halo,from,140);
        }

        void SwitchChanged(object sender,RoutedEventArgs args)
        {
            var box=args.OriginalSource as CheckBox;
            if (box==null || !box.IsVisible || !box.IsLoaded || !MotionAllowed) return;
            var rail=box.Template?.FindName("rail",box) as Border;
            var knob=box.Template?.FindName("knob",box) as Grid;
            if (rail==null || knob==null) return;
            bool on=box.IsChecked==true;
            double travel=rail.Width-rail.Height;
            Slide(knob,on ? -travel : travel,150,true);
            var accent=(Border)box.Template.FindName("accent",box);
            var ink=(Ellipse)box.Template.FindName("ink",box);
            // Keep the knob legible at both ends, including a mid-slide reversal.
            double start=accent.HasAnimatedProperties ? accent.Opacity : on ? 0 : 1;
            Fade(accent,start,120);
            Fade(ink,start,120);
        }

        void WatchMenu(ComboBox menu)
        {
            menu.DropDownOpened+=(s,e)=>{
                idle.Stop();
                TurnArrow(menu,-1);
                if (!MotionAllowed) return;
                var popup=menu.Template.FindName("PART_Popup",menu) as Popup;
                if (popup?.Child!=null) Fade(popup.Child,.45,110);
            };
            menu.DropDownClosed+=(s,e)=>{
                TurnArrow(menu,1);
                ScheduleIdle();
            };
        }

        void TurnArrow(ComboBox menu,int direction)
        {
            var arrow=menu.Template?.FindName("arrow",menu) as Path;
            if (arrow==null) return;
            var scale=arrow.RenderTransform as ScaleTransform;
            if (scale==null || scale.IsFrozen) arrow.RenderTransform=scale=new ScaleTransform();
            double from=scale.ScaleY;
            scale.ScaleY=direction;
            if (MotionAllowed) Settle(scale,ScaleTransform.ScaleYProperty,from,140);
        }

        void SelectMode(int index,bool changing)
        {
            var marker=Find<Border>("ModeMarker");
            int previous=Grid.GetColumn(marker);
            Grid.SetColumn(marker,index);
            if (!changing || !MotionAllowed) return;
            Slide(marker,(previous-index)*marker.ActualWidth,185,true);
            Fade(Find<StackPanel>("MonitorRows"),.64,145);
        }

        object lastHit;
        Button hovered;
        void PointerMoved(object sender,MouseEventArgs e)
        {
            lastInput=Environment.TickCount;
            if (lastHit==e.OriginalSource || !MotionAllowed) return;
            lastHit=e.OriginalSource;
            for (var hit=lastHit as Visual;hit!=null;hit=VisualTreeHelper.GetParent(hit) as Visual)
            {
                if (!(hit is Button button)) continue;
                if (button!=hovered && button.IsEnabled && button.Template?.FindName("hover",button) is Border hover)
                    Fade(hover,0,100);
                hovered=button;
                return;
            }
            hovered=null;
        }

        void ScheduleIdle()
        {
            idle.Stop();
            if (!MotionAllowed || InDialog || Find<ComboBox>("Language").IsDropDownOpen) return;
            lastInput=Environment.TickCount;
            idle.Start();
        }

        void IdleAccent()
        {
            if (!MotionAllowed || InDialog) { idle.Stop(); return; }
            if (unchecked((uint)(Environment.TickCount-lastInput))<7000 || Mouse.LeftButton==MouseButtonState.Pressed) return;
            idle.Stop(); // One breath per interaction, never an ambient rendering loop.
            if (data.Current!=null) { ShapeWave(true); return; }
            var pad=Find<Canvas>("Gamepad");
            var lift=new TranslateTransform();
            pad.RenderTransform=lift;
            Play(lift,TranslateTransform.YProperty,new DoubleAnimation(0,-3,Ms(1100)) {
                AutoReverse=true,EasingFunction=new SineEase { EasingMode=EasingMode.EaseInOut }
            });
        }

        void ShapeWave(bool ambient)
        {
            if (!MotionAllowed || InDialog) return;
            int i=0;
            foreach (var crest in crests)
            {
                var end=(Point)crest.GetAnimationBaseValue(BezierSegment.Point2Property);
                double bend=Math.Cos(Math.PI*i++/(crests.Count-1));
                var start=new Point(end.X+12*bend,end.Y-22*bend);
                var curve=new PointAnimation(end,start,Ms(ambient ? 1450 : 195)) {
                    AutoReverse=true,EasingFunction=new SineEase { EasingMode=EasingMode.EaseInOut }
                };
                if (ambient) Timeline.SetDesiredFrameRate(curve,24);
                Play(crest,BezierSegment.Point2Property,curve);
            }
        }

        Look displayed;
        void SelectLook(Look look)
        {
            var previous=displayed;
            displayed=look;
            if (previous==null || previous==look || !MotionAllowed || InDialog) return;
            Fade(Label("LookTitle"),.58,150);
            ShapeWave(false);
        }
    }
}
