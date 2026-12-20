using static EasyVibrance.Locale;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        static TextBlock Text(string title, int size=14, string color="#F1F3FD") => new TextBlock {
            Text=title, FontSize=size, Foreground=ColorOf(color), VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis
        };
        static Grid Columns(double height, params int[] widths)
        {
            var grid = new Grid { Height=height };
            foreach (int w in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width=w > 0 ?
                new GridLength(w) : new GridLength(1,GridUnitType.Star) });
            return grid;
        }
        static void Put(Grid grid, params UIElement[] elements)
        {
            for (int i=0;i<elements.Length;i++)
            {
                Grid.SetColumn(elements[i],i);
                grid.Children.Add(elements[i]);
            }
        }
        static ImageSource AppIcon(Game game)
        {
            System.Drawing.Icon icon = null;
            try
            {
                if (File.Exists(game.executable)) icon=System.Drawing.Icon.ExtractAssociatedIcon(game.executable);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is System.ComponentModel.Win32Exception) { }
            using (icon)
            {
                if (icon==null) return ImageOf("EasyVibrance.png",48);
                var bmp = Imaging.CreateBitmapSourceFromHIcon(icon.Handle,
                    Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
        }

        internal void DrawGames()
        {
            updating = true;
            games.Items.Clear();
            foreach (Game g in data.games)
            {
                Grid row = Columns(30,48,200,0);
                var picture = new Image { Source=AppIcon(g), Width=23, Height=23, HorizontalAlignment=HorizontalAlignment.Left };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                Put(row,picture,Text(g.title),Text(g.process,13,"#B6BFD6"));
                row.ToolTip = g.title + "\n" + (g.executable ?? g.process) + "\n" + T("DragHint");
                AutomationProperties.SetName(row, g.title + ", " + g.process);
                games.Items.Add(row);
            }
            Label("GameCount").Text = games.Items.Count.ToString();
            bool empty = data.Current == null;
            Find<Grid>("Workspace").Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            Find<Border>("Welcome").Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (empty)
            {
                looks.Items.Clear();
                looks.Tag = null;
                updating = false;
                return;
            }
            games.SelectedIndex=data.selectedGame;
            games.ScrollIntoView(games.SelectedItem);
            DrawLooks();
        }

        void DrawLooks()
        {
            updating=true;
            Game game=data.Current;
            if (game == null) { updating=false; return; }
            if (looks.Items.Count != game.presets.Count || looks.Tag != game ||
                game.presets.Where((p,i) => ((Grid)looks.Items[i]).Tag as string != p.name + "|" + p.binding).Any())
            {
                looks.Tag=game;
                looks.Items.Clear();
                foreach (Look p in game.presets)
                {
                    Grid row=Columns(27,30,0,175);
                    row.Tag=p.name+"|"+p.binding;
                    var mark=new System.Windows.Shapes.Path {
                        Data=Geometry.Parse("M1,6 L9,2 17,6 9,10 Z M1,10 L9,14 17,10 M1,14 L9,18 17,14"),
                        Stroke=ColorOf("#B6A6FE"),StrokeThickness=1.4, StrokeLineJoin=PenLineJoin.Round,
                        Height=21,VerticalAlignment=VerticalAlignment.Center
                    };
                    var key=Text(KeyChord.Label(p.Shortcut),13,"#C9CFE4");
                    key.HorizontalAlignment=HorizontalAlignment.Right;
                    Put(row,mark,Text(p.name,14),key);
                    AutomationProperties.SetName(row,p.name+" "+key.Text);
                    row.ToolTip=p.name+"    "+key.Text+"\n"+T("DragHint");
                    looks.Items.Add(row);
                }
            }
            looks.SelectedIndex=game.selected;
            looks.ScrollIntoView(looks.SelectedItem);
            Label("LookCount").Text=game.presets.Count.ToString();
            Label("LookTitle").ToolTip=Label("LookTitle").Text=game.Active.name;
            Label("GameTitle").ToolTip=Label("GameTitle").Text=game.title;
            Label("Chord").Text=KeyChord.Label(game.Active.Shortcut);
            Btn("RemoveLook").IsEnabled=game.presets.Count>1;
            ScreenLabel();
            Look item=game.Active;
            double[] values={ item.brightness*100,item.contrast*100,item.gamma*100,item.saturation };
            for (int i=0;i<4;i++)
            {
                switches[i].IsChecked=item.Uses(i);
                PaintEffect(i);
                bars[i].Value=Math.Round(values[i]);
                DisplayValue(i);
            }
            updating=false;
        }

        readonly CheckBox[] switches=new CheckBox[4];
        void PaintEffect(int i)
        {
            Label("ChannelCount").Text = T("ActiveCount", switches.Count(x => x?.IsChecked == true));
            double opacity=switches[i].IsChecked==true ? 1 : .55;
            bars[i].Opacity=inputs[i].Opacity=opacity;
        }
        void ToggleEffect(int i)
        {
            if (updating || data.Current == null) return;
            data.Current.Active.Use(i,switches[i].IsChecked==true);
            PaintEffect(i);
            QueueSave();
        }
        readonly Slider[] bars=new Slider[4];
        readonly TextBox[] inputs=new TextBox[4];
        readonly Grid[] rows=new Grid[4];
        static readonly int[] Neutral={50,50,100,0};

        static readonly string[] ColorKeys = { "Brightness", "Contrast", "Gamma", "Saturation" };

        void BuildSliders()
        {
            string[] symbols={"\uE706","◐","γ","\uE790"};
            string[] shades={"#FFC36A","#8EB8FF","#AC8CFF","#51DFCC"};
            int[] mins={0,0,40,0}, maxes={100,100,280,63};
            for(int n=0;n<4;n++)
            {
                int i=n;
                var row=rows[i]=Columns(62,32,0,0,73,55);
                row.ColumnDefinitions[1].Width = GridLength.Auto;
                row.ColumnDefinitions[1].SharedSizeGroup = "ColorLabels";
                var enable=switches[i]=new CheckBox { HorizontalAlignment=HorizontalAlignment.Right };
                enable.SetResourceReference(AutomationProperties.NameProperty,"Loc."+ColorKeys[i]);
                enable.SetResourceReference(FrameworkElement.ToolTipProperty,"Loc.EffectHelp");
                enable.Click+=(s,e)=>ToggleEffect(i);
                var emblem=Text(symbols[i],19,shades[i]);
                if (i == 0 || i == 3) emblem.FontFamily=new FontFamily("Segoe MDL2 Assets");
                else { emblem.FontFamily=new FontFamily("Segoe UI Symbol"); emblem.FontSize=21; }
                var caption=Text("",15);
                caption.Margin = new Thickness(0,0,22,0);
                caption.SetResourceReference(TextBlock.TextProperty, "Loc." + ColorKeys[i]);
                caption.SetResourceReference(FrameworkElement.ToolTipProperty, "Loc.ResetHint");
                caption.MouseLeftButtonDown+=(s,e)=>{
                    if(e.ClickCount!=2) return;
                    bars[i].Value=Neutral[i];
                    enable.IsChecked=false;
                    ToggleEffect(i);
                };
                var bar=bars[i]=new Slider { Minimum=mins[i],Maximum=maxes[i],Foreground=ColorOf(shades[i]),
                    VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,20,0),LargeChange=5 };
                var box=inputs[i]=new TextBox { TextAlignment=TextAlignment.Center, FontSize=15, Height=36,
                    VerticalAlignment=VerticalAlignment.Center, MaxLength=7 };
                bar.SetResourceReference(AutomationProperties.NameProperty, "Loc." + ColorKeys[i]);
                box.SetResourceReference(AutomationProperties.NameProperty, "Input." + ColorKeys[i]);
                Put(row,emblem,caption,bar,box,enable);
                Find<UniformGrid>("Sliders").Children.Add(row);
                bar.ValueChanged+=(s,e)=>{
                    if (updating || data.Current == null) return;
                    DisplayValue(i);
                    Look p=data.Current.Active;
                    p.Use(i,true);
                    enable.IsChecked=true;
                    PaintEffect(i);
                    switch(i)
                    {
                        case 0: p.brightness=bar.Value/100; break;
                        case 1: p.contrast=bar.Value/100; break;
                        case 2: p.gamma=bar.Value/100; break;
                        case 3: p.saturation=(int)bar.Value; break;
                    }
                    QueueSave();
                };
                box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
                box.LostKeyboardFocus+=(s,e)=>CommitValue(i);
                box.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==Key.Escape) DisplayValue(i);
                    else if(e.Key==Key.Enter) CommitValue(i);
                    else if(e.Key==Key.Up || e.Key==Key.Down) bar.Value+=e.Key==Key.Up ? 1 : -1;
                    else return;
                    e.Handled=true;
                    box.SelectAll();
                };
            }
        }
        void DisplayValue(int i)
        {
            inputs[i].Text=i==3 ? bars[i].Value.ToString("0") : (bars[i].Value/100).ToString("0.00", Locale.Culture);
        }
        void CommitValue(int i)
        {
            if (updating || data.Current == null) return;
            var bar=bars[i];
            if (double.TryParse(inputs[i].Text.Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,out double value))
            {
                double ticks=Math.Round(i==3 ? value : value*100);
                if (ticks>=bar.Minimum && ticks<=bar.Maximum) bar.Value=ticks;
                else Report(T("RangeError"),true);
            }
            DisplayValue(i);
        }
    }
}
