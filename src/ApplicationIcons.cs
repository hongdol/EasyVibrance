using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EasyVibrance
{
    // One cache per picker or game list. Only realized rows request an icon.
    internal sealed class ApplicationIcons
    {
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path, int index, out IntPtr large, IntPtr small, uint count);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        internal static BitmapSource Read(string path)
        {
            if (String.IsNullOrEmpty(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) return null;
            IntPtr handle=IntPtr.Zero;
            try
            {
                if (!File.Exists(path) || ExtractIconEx(path,0,out handle,IntPtr.Zero,1)!=1 ||
                    handle==IntPtr.Zero) return null;
                var image=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is ArgumentException || e is ExternalException || e is NotSupportedException ||
                e is InvalidOperationException || e is System.Security.SecurityException)
            {
                return null;
            }
            finally { if (handle!=IntPtr.Zero) DestroyIcon(handle); }
        }

        readonly Dictionary<string,Task<BitmapSource>> images =
            new Dictionary<string,Task<BitmapSource>>(StringComparer.OrdinalIgnoreCase);

        internal Image Picture(string path, int size, string legacyProcess=null)
        {
            var picture=new Image { Width=size, Height=size, HorizontalAlignment=HorizontalAlignment.Left };
            picture.SetResourceReference(Image.SourceProperty,"ApplicationPlaceholder");
            RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
            if (String.IsNullOrEmpty(path) && String.IsNullOrEmpty(legacyProcess)) return picture;
            string key=path ?? legacyProcess;
            RoutedEventHandler load=null;
            load=async (sender,args)=>{
                picture.Loaded-=load;
                if (!images.TryGetValue(key,out var task))
                {
                    task=Task.Run(()=>Read(path) ?? Read(RunningApp.FindExecutable(legacyProcess)));
                    images.Add(key,task);
                }
                var source=await task;
                if (source!=null) picture.Source=source;
            };
            picture.Loaded+=load;
            return picture;
        }
    }
}
