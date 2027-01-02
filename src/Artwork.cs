using static EasyVibrance.Locale;
using System;
using System.Linq;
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

        void Artwork()
        {
            Window.Icon = Find<Image>("Logo").Source = ImageOf("EasyVibrance.png",96);
            Label("Version").Text = "v" + typeof(Dashboard).Assembly.GetName().Version.ToString(3);
            DrawLinks();
        }

        static BitmapSource QuietIcon(BitmapSource source, int index, bool dark)
        {
            // Keep the supplied alpha and the negative space in each mark.
            var image=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int w=image.PixelWidth, h=image.PixelHeight;
            var bytes=new byte[w*h*4];
            image.CopyPixels(bytes,w*4,0);
            for(int n=0;n<bytes.Length;n+=4)
            {
                int hole=index==3 ? 0 : index==2 ? Math.Max(0,(bytes[n+2]-87)*255/168) : bytes[n+1];
                bytes[n+3]=(byte)(bytes[n+3]*(255-hole)/255);
                bytes[n]=(byte)(dark?204:111);
                bytes[n+1]=(byte)(dark?199:101);
                bytes[n+2]=(byte)(dark?195:93);
            }
            var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);
            result.Freeze();
            return result;
        }

        void DrawLinks()
        {
            var links=Find<StackPanel>("Links");
            links.Children.Clear();
            Find<Border>("LinkBar").Visibility=VisibleIf(!data.hideChannels && data.Current!=null);
            if(data.hideChannels) return;
            string[] assets = { "chzzk", "youtube", "discord", "github" };
            string[] names = { "Chzzk", "Youtube", "Discord", "Github" };
            for (int i = 0; i < assets.Length; i++)
            {
                string url = Destinations[i];
                int index=i;
                var color=ImageOf(assets[i]+".png",64);
                var quiet=QuietIcon(color,i,data.darkMode);
                int size=i==1?20:i==2?18:17;
                var image=new Image { Source=quiet,Width=size,Height=size };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var link=new Button { Content=image,Background=Brushes.Transparent,Height=36,
                    Width=38,Padding=new Thickness(0),Margin=new Thickness(4,0,4,0),Tag=url };
                void Highlight()
                {
                    bool active=link.IsMouseOver || link.IsKeyboardFocused;
                    image.Source=active && (index!=3 || data.darkMode) ? color : quiet;
                }
                link.MouseEnter+=(s,e)=>Highlight();
                link.MouseLeave+=(s,e)=>Highlight();
                link.GotKeyboardFocus+=(s,e)=>Highlight();
                link.LostKeyboardFocus+=(s,e)=>Highlight();
                link.SetResourceReference(AutomationProperties.NameProperty, "Loc."+names[i]);
                var tip=new TextBlock();
                tip.SetResourceReference(TextBlock.TextProperty,"Loc."+names[i]);
                var panel=new StackPanel();
                panel.Children.Add(tip);
                panel.Children.Add(new TextBlock { Text=new Uri(url).Host,FontSize=12,Opacity=.8 });
                link.ToolTip=new ToolTip { Style=null,Content=panel };
                ToolTipService.SetInitialShowDelay(link,360);
                link.Click+=(s,e)=>{
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
                    catch (Win32Exception) { Warn(T("LinkFailed")); }
                };
                links.Children.Add(link);
            }
        }

        void DisplayArt(MonitorInfo[] targets)
        {
            var host=Find<StackPanel>("DisplayIllustration");
            string signature=T("Target")+data.darkMode+String.Join(",",targets.Select(m=>m.Number+"-"+m.Description+"-"+m.Color.Model));
            if ((string)host.Tag==signature) return;
            host.Tag=signature;
            host.Children.Clear();
            var wallpaper=ImageOf("ridge.png",320);
            foreach(var screen in targets.Take(2))
            {
                var dimensions=(screen.Resolution ?? "").Split('×');
                bool portrait=dimensions.Length==2 && int.TryParse(dimensions[0],out int wpx) &&
                    int.TryParse(dimensions[1],out int hpx) && hpx>wpx;
                double w=portrait?51:targets.Length>1?85:142;
                var layout=new StackPanel { VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,6,0) };
                var number=new TextBlock { Text=screen.Number.ToString(),FontSize=w>90?23:16,Foreground=Brushes.White,
                    FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
                layout.Children.Add(new Border { Background=new ImageBrush(wallpaper) { Stretch=Stretch.UniformToFill },
                    Width=w,Height=portrait?86:w*.57,BorderBrush=ColorOf("EV.Frame"),BorderThickness=new Thickness(4),CornerRadius=new CornerRadius(5),Child=number });
                layout.Children.Add(new Border { Width=w*.21,Height=10,Background=Brushes.DarkGray });
                layout.Children.Add(new Border { Width=w*.37,Height=3,Background=Brushes.Silver,CornerRadius=new CornerRadius(2) });
                host.Children.Add(layout);
            }
            Label("DisplayTitle").Text=targets.Length==1 && !String.IsNullOrWhiteSpace(targets[0].Color.Model)
                ? targets[0].Color.Model : T("Target");
        }
    }
}
