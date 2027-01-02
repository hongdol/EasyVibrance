using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Keys = System.Windows.Forms.Keys;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        readonly Keys[] tourKeys=new Keys[3];
        static readonly string[] TourLabels={ "Original", "TourVivid", "AutoApply" };
        int tourSlot=-1;
        bool practicing;
        ImageBrush[] samples;

        void SetUpTour()
        {
            for (int i=0;i<3;i++)
            {
                int slot=i;
                Click("TourKey"+slot,()=>{
                    if (tourSlot==slot) { StopTourCapture(); return; }
                    Btn("TourKey"+slot).Focus();
                    tourSlot=slot;
                    capture=AssignTourKey;
                    Label("TourHint").Text="";
                    Btn("EditorSubmit").IsEnabled=false;
                    Btn("TourKey"+slot).Content=T("KeyPrompt");
                });
                Btn("TourKey"+slot).LostKeyboardFocus+=(s,e)=>{
                    if (tourSlot==slot) StopTourCapture();
                };
                if (slot<2) Click("TourLook"+slot,()=>ShowSample(slot));
            }
        }

        void StartTour()
        {
            Open(T("TourTitle"),DialogPage.Tour);
            SetEditorIcon("M2,5 H22 V19 H2 Z M5,9 H7 M9,9 H11 M13,9 H15 M17,9 H19 M5,12 H7 M9,12 H11 M13,12 H15 M17,12 H19 M8,15 H16");
            tourKeys[0]=data.Current.Active.Shortcut;
            tourKeys[1]=KeyChord.Default(1);
            tourKeys[2]=(Keys)data.appKeys["Enabled"];
            TourStep(false);
        }

        void StopTourCapture()
        {
            tourSlot=-1;
            capture=null;
            for (int i=0;i<3;i++) Btn("TourKey"+i).Content=KeyChord.Label(tourKeys[i]);
            Btn("EditorSubmit").IsEnabled=true;
            Label("TourHint").Text="";
        }

        void AssignTourKey(Keys chord)
        {
            if (!AppCommand.Allowed(chord) || chord==Keys.None)
            {
                Label("TourHint").Text=T("BadKey");
                return;
            }
            // Game shortcuts and dashboard commands never share a registration scope.
            if (tourSlot<2 && tourKeys[1-tourSlot]==chord)
            {
                Label("TourHint").Text=String.Format(T("KeyTaken"),T(TourLabels[1-tourSlot]));
                return;
            }
            if (tourSlot==2)
                foreach (var other in AppCommand.All)
                    if (other.Id!="Enabled" && data.appKeys[other.Id]==(int)chord)
                    {
                        Label("TourHint").Text=String.Format(T("KeyTaken"),T(other.Caption));
                        return;
                    }
            tourKeys[tourSlot]=chord;
            StopTourCapture();
        }

        void TourStep(bool practice)
        {
            StopTourCapture();
            practicing=practice;
            Label("ModalTitle").Text=T(practice ? "TourTry" : "TourTitle");
            Label("TourIntro").Text=T(practice ? "TourDemo" : "TourIntro");
            Find<StackPanel>("TourSetup").Visibility=VisibleIf(!practice);
            Find<StackPanel>("TourPractice").Visibility=VisibleIf(practice);
            Btn("EditorCancel").Content=T(practice ? "TourBack" : "TourSkip");
            Btn("EditorSubmit").Content=T(practice ? "TourFinish" : "TourTry");
            if (!practice) return;

            if (samples==null)
            {
                var image=ImageOf("ridge.png",640);
                // Only the sample changes. No display session or global key registration.
                var gray=new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
                var bounds=new Rect(0,0,image.PixelWidth,image.PixelHeight);
                var drawing=new DrawingGroup();
                using (var dc=drawing.Open())
                {
                    dc.DrawImage(image,bounds);
                    dc.PushOpacity(.52);
                    dc.DrawImage(gray,bounds);
                    dc.Pop();
                }
                samples=new[] { new ImageBrush(new DrawingImage(drawing)),new ImageBrush(image) };
                foreach (var brush in samples) { brush.Stretch=Stretch.UniformToFill; brush.Freeze(); }
            }
            ShowSample(0);
            Btn("TourLook0").Focus();
        }

        bool PracticeKey(Keys chord)
        {
            if (chord!=tourKeys[0] && chord!=tourKeys[1]) return false;
            ShowSample(chord==tourKeys[0] ? 0 : 1);
            return true;
        }

        void ShowSample(int slot)
        {
            Find<Border>("TourSample").Background=samples[slot];
            for (int i=0;i<2;i++)
            {
                var button=Btn("TourLook"+i);
                button.Content=(i==slot ? "✓  " : "")+T(TourLabels[i])+"    "+KeyChord.Label(tourKeys[i]);
                button.Background=ColorOf(i==slot ? "EV.Tint" : "EV.Control");
                button.Foreground=ColorOf(i==slot ? "EV.Link" : "EV.Text");
            }
        }

        void AdvanceTour()
        {
            if (tourSlot>=0) return;
            if (!practicing) { TourStep(true); return; }
            var game=data.Current;
            if (game==null || game.presets.Count!=1) { CloseDialog(); return; }
            game.Active.name=T("Original");
            game.Active.binding=(int)tourKeys[0];
            game.presets.Add(new Look { name=T("TourVivid"),binding=(int)tourKeys[1],
                saturation=20,effects=Look.ColorBit });
            data.appKeys["Enabled"]=(int)tourKeys[2];
            CloseDialog();
            RefreshAppHints();
            DrawGames();
            Changed();
        }

        void EndTour()
        {
            tourSlot=-1;
            practicing=false;
            Find<Border>("TourSample").Background=null;
            samples=null;
        }
    }
}
