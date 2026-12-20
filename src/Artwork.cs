using static EasyVibrance.Locale;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        internal static readonly string[] Destinations = {
            "https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1",
            "https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol",
            "https://discord.com/invite/AJQpqnF7Qp",
            "https://github.com/hongdol"
        };

        static BitmapImage ImageOf(string name, int width)
        {
            using (var stream = Resource(name))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = width;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        readonly System.Collections.Generic.List<BezierSegment> crests = new System.Collections.Generic.List<BezierSegment>();

        void Artwork()
        {
            Window.Icon = Find<Image>("Logo").Source = ImageOf("EasyVibrance.png",96);
            Label("Version").Text = "v" + typeof(Dashboard).Assembly.GetName().Version.ToString(3);
            string[] assets = { "chzzk", "youtube", "discord", "github" };
            string[] names = { "Chzzk", "Youtube", "Discord", "Github" };
            for (int i = 0; i < assets.Length; i++)
            {
                string url = Destinations[i];
                var image = new Image { Source = ImageOf(assets[i]+".png",64),
                    Width = i == 0 ? 32 : 24, Height = i == 0 ? 32 : 24 };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var link = new Button { Content=image, Background=ColorOf("#1A202D"), Height=40,
                    Width=50, Padding=new Thickness(0), Margin=new Thickness(8,0,0,0), Tag=url };
                link.SetResourceReference(FrameworkElement.ToolTipProperty, "Loc." + names[i]);
                link.SetResourceReference(AutomationProperties.NameProperty, "Loc." + names[i]);
                link.Click += (s,e) => {
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
                    catch (Win32Exception) { Warn(T("LinkFailed")); }
                };
                Find<StackPanel>("Links").Children.Add(link);
            }
            var ink = new LinearGradientBrush { StartPoint=new Point(0,.5), EndPoint=new Point(1,.5) };
            ink.GradientStops.Add(new GradientStop(Color.FromArgb(0,159,118,255),0));
            ink.GradientStops.Add(new GradientStop(Color.FromRgb(175,121,255),.42));
            ink.GradientStops.Add(new GradientStop(Color.FromRgb(68,233,219),1));
            ink.Freeze();
            for (int n=0;n<29;n++)
            {
                var crest=new BezierSegment(new Point(290,195-n*4),new Point(300,-48+n*6),new Point(412,54+n*2.4),true);
                crests.Add(crest);
                var tail=new BezierSegment(new Point(515,165-n*2),new Point(526,12-n*2),new Point(596,10+n*3),true);
                tail.Freeze();
                var line=new PathFigure(new Point(150,78+n*4),new[] { crest,tail },false) { IsFilled=false };
                var shape=new PathGeometry(new[] { line });
                Find<Canvas>("Waves").Children.Add(new Path { Data=shape, Stroke=ink, RenderTransform=new ScaleTransform(1,.56),
                    StrokeThickness=1.25, Opacity=.85 - n*.018, IsHitTestVisible=false });
            }
        }
    }
}
