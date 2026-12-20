using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Keep the message HWND and its hotkeys alive for the entire session.
        // Brief open/close cycles should reuse the same controls.
        readonly DispatcherTimer releaseView=new DispatcherTimer(DispatcherPriority.ContextIdle) {
            Interval=TimeSpan.FromSeconds(6)
        };

        bool checkWatcher;

        void ScheduleRelease()
        {
            releaseView.Stop();
            if (!disposed && !Window.IsVisible) releaseView.Start();
        }

        void ReleaseHiddenResources()
        {
            releaseView.Stop();
            if (disposed || Window.IsVisible || trayPanel!=null || session?.Active==true) return;
            // Don't restart the guard on every Alt+Tab. Its owner also checks
            // for pending work and journal entries before accepting this request.
            // Opening and hiding the window alone should not enumerate processes.
            if (checkWatcher && !GameRunning())
            {
                checkWatcher=false;
                output.ReleaseIdleWatcher();
            }
            if (Root==null || InDialog || unsaved || updating || data.NeedsReview) return;
            if (data.Current!=null)
                for (int i=0;i<inputs.Length;i++)
                    if (inputs[i].Text!=ValueText(i)) return;

            StopMotion();
            GameDrag.Cancel();
            PresetDrag.Cancel();
            updating=true;
            try
            {
                FocusManager.SetFocusedElement(Window,null);
                Window.Content=null;
                Window.Icon=null;
                Window.Background=null;
                focusBeforeDialog=null;
                GameDrag=PresetDrag=null;
                games=looks=null;
                displayed=null;
                keyButtons.Clear();
                draftKeys=null;
                crests.Clear();
                Array.Clear(inputs,0,inputs.Length);
                Array.Clear(bars,0,bars.Length);
                Array.Clear(rows,0,rows.Length);
                Array.Clear(switches,0,switches.Length);
                Root=null;
            }
            finally { updating=false; }
        }

        // A right-click in the tray needs only shared styles, not a dashboard.
        ResourceDictionary TrayResources()
        {
            if (Root!=null) return Root.Resources;
            using (var stream=Resource("Studio.xaml"))
            using (var reader=XmlReader.Create(stream))
            {
                if (!reader.ReadToFollowing("ResourceDictionary")) throw new InvalidOperationException();
                using (var styles=reader.ReadSubtree()) return (ResourceDictionary)XamlReader.Load(styles);
            }
        }
    }
}
