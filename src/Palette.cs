using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Each instance runs on one UI dispatcher. Only frozen brushes are cached,
        // never visual elements from the dashboard that gets released in the tray.
        [ThreadStatic] static Dictionary<string,SolidColorBrush> palette;
        static void SetPalette(bool dark)
        {
            var colors=new Dictionary<string,SolidColorBrush>();
            void Add(string role,string light,string night)
            {
                var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
                brush.Freeze();
                colors.Add("EV."+role,brush);
            }
            Add("Surface","#FFFFFF","#202124");
            Add("Side","#EFF2F6","#282A2F");
            Add("Layer","#F5F7F9","#2B2D31");
            Add("Control","#EDF0F4","#393C42");
            Add("Line","#DDE1E7","#404349");
            Add("Text","#202126","#F1F2F5");
            Add("Secondary","#59616C","#B7BDC7");
            Add("Selected","#DAE1E9","#41444B");
            Add("Hover","#160F2D4A","#1CFFFFFF");
            Add("Track","#D9DDE3","#535760");
            Add("Toggle","#9CA4AE","#6B7079");
            Add("Thumb","#98A1AE","#777D88");
            Add("Blue","#086DDC","#086DDC");
            Add("Link","#005FCB","#79B9FF");
            Add("Tint","#E8F2FF","#243C57");
            Add("Green","#127447","#68DDA6");
            Add("GreenTint","#E3F6EC","#1E4136");
            Add("Orange","#964708","#FFC280");
            Add("OrangeTint","#FFF2DC","#463626");
            Add("Red","#B22C35","#FF9E9F");
            Add("DangerFill","#BF3340","#B12D3D");
            Add("Frame","#17181C","#101116");
            palette=colors;
            if (Application.Current!=null) AttachPalette(Application.Current.Resources);
        }

        static SolidColorBrush ColorOf(string role)
        {
            if (palette==null) SetPalette(false);
            return palette[role];
        }

        static void AttachPalette(ResourceDictionary resources)
        {
            if (palette==null) SetPalette(false);
            if (ReferenceEquals(resources["EV.Surface"],palette["EV.Surface"])) return;
            foreach(var pair in palette) resources[pair.Key]=pair.Value;
        }

        void ApplyAppearance()
        {
            SetPalette(data.darkMode);
            if (Root==null) return;
            AttachPalette(Root.Resources);
            Window.Background=Root.Background;
            DrawLinks();
            RenderDisplayStatus();
            if (lastStatus!=null) Report(lastStatus,lastWarning);
            ScreenLabel();
        }
    }
}
