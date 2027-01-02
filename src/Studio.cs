using static EasyVibrance.Locale;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        static TextBlock Text(string title, int size=14, string color="EV.Text")
        {
            var label=new TextBlock { Text=title, FontSize=size, VerticalAlignment=VerticalAlignment.Center,
                TextTrimming=TextTrimming.CharacterEllipsis };
            label.SetResourceReference(TextBlock.ForegroundProperty,color);
            return label;
        }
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

        // Leave the title flexible. A short executable should not reserve half the row.
        static Grid GameRow(Game game,Image picture,int height)
        {
            var row=Columns(height,picture==null ? 1 : 36,0,0);
            row.ColumnDefinitions[2].Width=GridLength.Auto;
            string file=game.process+".exe";
            var executable=Text(file,13,"EV.Secondary");
            executable.MaxWidth=192;
            executable.Margin=new Thickness(12,0,0,0);
            executable.Visibility=VisibleIf(picture==null && !String.Equals(game.title,file,StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(game.title,game.process,StringComparison.OrdinalIgnoreCase));
            if (picture!=null) row.Children.Add(picture);
            var name=Text(game.title);
            Grid.SetColumn(name,1);
            Grid.SetColumn(executable,2);
            row.Children.Add(name);
            row.Children.Add(executable);
            AutomationProperties.SetName(row,game.title+", "+file);
            return row;
        }

        internal void DrawGames()
        {
            updating = true;
            games.Items.Clear();
            var icons=new ApplicationIcons();
            foreach (Game g in data.games)
            {
                var row=GameRow(g,icons.Picture(g.executable,26,g.process),34);
                row.ToolTip = g.title + "\n" + (g.executable ?? g.process) + "\n" + T("DragHint");
                games.Items.Add(row);
            }
            Label("GameCount").Text = games.Items.Count.ToString();
            bool empty = data.Current == null;
            Find<Border>("Rail").Visibility=VisibleIf(!empty);
            Find<Border>("LinkBar").Visibility=VisibleIf(!empty && !data.hideChannels);
            Switch("Enabled").Visibility=VisibleIf(!empty);
            Btn("ColorStatus").Visibility=VisibleIf(!empty);
            Find<Grid>("Workspace").Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            Find<Border>("Welcome").Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (empty)
            {
                ShowInlineGuide();
                displayed=null;
                looks.Items.Clear();
                looks.Tag = null;
                updating = false;
                return;
            }
            games.SelectedIndex=data.selectedGame;
            games.ScrollIntoView(games.SelectedItem);
            DrawLooks();
        }

        static System.Windows.Data.Binding InheritedInk() => new System.Windows.Data.Binding("Foreground") {
            RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor,typeof(ListBoxItem),1)
        };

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
                    Grid row=Columns(34,29,0,0);
                    row.ColumnDefinitions[2].Width=GridLength.Auto;
                    row.Tag=p.name+"|"+p.binding;
                    var mark=new System.Windows.Shapes.Path {
                        Data=Geometry.Parse("M1,6 L9,2 17,6 9,10 Z M1,10 L9,14 17,10 M1,14 L9,18 17,14"),
                        StrokeThickness=1.4, StrokeLineJoin=PenLineJoin.Round,
                        Height=21,VerticalAlignment=VerticalAlignment.Center
                    };
                    var key=Text(KeyChord.Label(p.Shortcut),13,"EV.Secondary");
                    mark.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,InheritedInk());
                    key.SetBinding(TextBlock.ForegroundProperty,InheritedInk());
                    key.MaxWidth=114;
                    key.Margin=new Thickness(8,0,0,0);
                    key.HorizontalAlignment=HorizontalAlignment.Right;
                    if (p.Shortcut==System.Windows.Forms.Keys.None)
                    {
                        key.Visibility=Visibility.Collapsed;
                        row.ColumnDefinitions[2].Width=new GridLength(0);
                    }
                    var title=Text(p.name,15);
                    title.SetBinding(TextBlock.ForegroundProperty,InheritedInk());
                    Put(row,mark,title,key);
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
            SelectLook(item);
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
            double opacity=switches[i].IsChecked==true ? 1 : .68;
            if (bars[i].GetAnimationBaseValue(UIElement.OpacityProperty).Equals(opacity)) return;
            double old=bars[i].Opacity;
            bars[i].Opacity=inputs[i].Opacity=opacity;
            Fade(bars[i],old,145);
            Fade(inputs[i],old,145);
        }
        void ToggleEffect(int i)
        {
            if (updating || data.Current == null) return;
            data.Current.Active.Use(i,switches[i].IsChecked==true);
            PaintEffect(i);
            ScreenLabel();
            QueueSave();
        }
        readonly Slider[] bars=new Slider[4];
        readonly TextBox[] inputs=new TextBox[4];
        readonly Grid[] rows=new Grid[4];
        static readonly int[] Neutral={50,50,100,0};

        static readonly string[] ColorKeys = { "Brightness", "Contrast", "Gamma", "Saturation" };

        static readonly string[] Symbols={"\uE706","◐","γ","\uE790"};

        static TextBlock EffectIcon(int index,int size)
        {
            var icon=Text(Symbols[index],size,"EV.Text");
            icon.FontFamily=new FontFamily(index==0 || index==3 ? "Segoe MDL2 Assets" : "Segoe UI Symbol");
            return icon;
        }
        readonly TextBlock[] limits = new TextBlock[4];
        void BuildSliders()
        {
            int[] mins={0,0,40,0}, maxes={100,100,280,63};
            for(int n=0;n<4;n++)
            {
                int i=n;
                var row=rows[i]=Columns(65,32,0,0,73,57);
                row.ColumnDefinitions[1].Width = GridLength.Auto;
                row.ColumnDefinitions[1].SharedSizeGroup = "ColorLabels";
                var enable=switches[i]=new CheckBox { HorizontalAlignment=HorizontalAlignment.Right };
                enable.SetResourceReference(AutomationProperties.NameProperty,"Loc."+ColorKeys[i]);
                enable.SetResourceReference(FrameworkElement.ToolTipProperty,"Loc.EffectHelp");
                enable.Click+=(s,e)=>ToggleEffect(i);
                var emblem=EffectIcon(i,i==0 || i==3 ? 19 : 21);
                var caption=Text("",16);
                caption.Margin = new Thickness(0,0,24,0);
                caption.MinWidth=78;
                caption.SetResourceReference(TextBlock.TextProperty, "Loc." + ColorKeys[i]);
                caption.SetResourceReference(FrameworkElement.ToolTipProperty, "Loc.ResetHint");
                caption.MouseLeftButtonDown+=(s,e)=>{
                    if(e.ClickCount!=2) return;
                    bars[i].Value=Neutral[i];
                    enable.IsChecked=false;
                    ToggleEffect(i);
                };
                var bar=bars[i]=new Slider { Minimum=mins[i],Maximum=maxes[i],
                    VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,20,0),LargeChange=5 };
                bar.SetResourceReference(Control.ForegroundProperty,"EV.Blue");
                var box=inputs[i]=new TextBox { TextAlignment=TextAlignment.Center, FontSize=15, Height=36,
                    VerticalAlignment=VerticalAlignment.Center, MaxLength=7 };
                bar.SetResourceReference(AutomationProperties.NameProperty, "Loc." + ColorKeys[i]);
                box.SetResourceReference(AutomationProperties.NameProperty, "Input." + ColorKeys[i]);
                var labels = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                labels.Children.Add(caption);
                limits[i]=Text("",12,"EV.Orange");
                limits[i].Visibility=Visibility.Collapsed;
                labels.Children.Add(limits[i]);
                Put(row,emblem,labels,bar,box,enable);
                if (i!=0)
                {
                    var line=new Border { Height=1, VerticalAlignment=VerticalAlignment.Top, IsHitTestVisible=false };
                    line.SetResourceReference(Border.BackgroundProperty,"EV.Line");
                    Grid.SetColumnSpan(line,row.ColumnDefinitions.Count);
                    row.Children.Add(line);
                }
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
                    if (showingLastCheck) ScreenLabel();
                    QueueSave();
                };
                box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
                box.LostKeyboardFocus+=(s,e)=>{ if (box==inputs[i]) CommitValue(i); };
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
        string ValueText(int i) => i==3 ? bars[i].Value.ToString("0") : (bars[i].Value/100).ToString("0.00", Locale.Culture);
        void DisplayValue(int i) => inputs[i].Text=ValueText(i);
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
