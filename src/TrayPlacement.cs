using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Window = System.Windows.Window;

namespace EasyVibrance
{
    // Keep the click, monitor working area and HWND in the same Windows
    // coordinate space. Scaling the absolute origin breaks offset displays.
    internal sealed class TrayPlacement
    {
        readonly Window window;
        readonly Point click;
        readonly Rectangle work;
        IntPtr handle;
        bool pending;

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out Bounds bounds);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        const uint NoSize=1, NoZOrder=4, NoActivate=16;

        static int Clamp(int value, int min, int max) => Math.Max(min,Math.Min(value,max));

        internal static Point Locate(Point anchor, Rectangle area, Size size, double scale)
        {
            int gap=Math.Max(1,(int)Math.Round(6*scale));
            int inset=Math.Max(1,(int)Math.Round(16*scale));
            int left=area.Left+gap, right=area.Right-size.Width-gap;
            int top=area.Top+gap, bottom=area.Bottom-size.Height-gap;
            int x=anchor.X < area.Left+area.Width/2 ? anchor.X-inset : anchor.X+inset-size.Width;
            int y=anchor.Y-size.Height-gap;
            if (anchor.X<area.Left || anchor.X>=area.Right)
            {
                x=anchor.X<area.Left ? left : right;
                y=anchor.Y<area.Top+area.Height/2 ? anchor.Y-inset : anchor.Y+inset-size.Height;
            }
            else if (y<top && anchor.Y+gap<=bottom) y=anchor.Y+gap;
            return new Point(Clamp(x,left,right),Clamp(y,top,bottom));
        }

        internal TrayPlacement(Window panel, Point anchor, Rectangle workArea)
        {
            window=panel;
            click=anchor;
            work=workArea;
            window.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;
            window.SourceInitialized+=(s,e)=>{
                handle=new WindowInteropHelper(window).Handle;
                LimitSize();
                Place();
            };
            window.DpiChanged+=(s,e)=>{ LimitSize(); QueuePlacement(); };
            window.SizeChanged+=(s,e)=>QueuePlacement();
            window.Loaded+=(s,e)=>Place();
            window.ContentRendered+=(s,e)=>Place();
            window.Closed+=(s,e)=>handle=IntPtr.Zero;
        }

        void LimitSize()
        {
            var dpi=VisualTreeHelper.GetDpi(window);
            window.MaxWidth=Math.Max(1,work.Width/dpi.DpiScaleX-12);
            window.MaxHeight=Math.Max(1,work.Height/dpi.DpiScaleY-12);
        }

        void QueuePlacement()
        {
            if (pending || handle==IntPtr.Zero) return;
            pending=true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                pending=false;
                Place();
            }));
        }

        internal void Place()
        {
            if (handle==IntPtr.Zero || !GetWindowRect(handle,out var rect)) return;
            var size=new Size(rect.Right-rect.Left,rect.Bottom-rect.Top);
            if (size.Width<=0 || size.Height<=0) return;
            var pos=Locate(click,work,size,VisualTreeHelper.GetDpi(window).DpiScaleY);
            if (rect.Left!=pos.X || rect.Top!=pos.Y)
                SetWindowPos(handle,IntPtr.Zero,pos.X,pos.Y,0,0,NoSize|NoZOrder|NoActivate);
        }
    }
}
