using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        static int Move<T>(List<T> items,int from,int to,T active)
        {
            var item=items[from];
            items.RemoveAt(from);
            items.Insert(to,item);
            return items.IndexOf(active);
        }

        // The gap index is measured before removing the source row.
        internal void MoveRow(ListBox list,int from,int gap)
        {
            int count=list.Items.Count;
            if (InDialog || disposed || from<0 || from>=count || gap<0 || gap>count) return;
            int to=gap>from ? gap-1 : gap;
            if (to==from) return;
            var game=data.Current;
            if (list==games && count==data.games.Count)
                data.selectedGame=Move(data.games,from,to,game);
            else if (list==looks && looks.Tag==game && count==game.presets.Count)
                game.selected=Move(game.presets,from,to,game.Active);
            else return;

            // Reuse the row and its icon. A reorder never activates a new
            // profile, binds keys or requests any display writes.
            AppLog.Step(list==games ? "game.reorder" : "preset.reorder");
            var row=list.Items[from];
            updating=true;
            try
            {
                list.Items.RemoveAt(from);
                list.Items.Insert(to,row);
                list.SelectedIndex=list==games ? data.selectedGame : game.selected;
            }
            finally { updating=false; }
            list.ScrollIntoView(row);
            Save();
        }

        sealed class InsertionLine : Adorner
        {
            static readonly Pen pen=new Pen(ColorOf("#65E4C7"),2);
            internal double Y;
            internal InsertionLine(ListBox list) : base(list) { IsHitTestVisible=false; }
            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawLine(pen,new Point(5,Y),new Point(ActualWidth-12,Y));
                dc.DrawEllipse(pen.Brush,null,new Point(5,Y),3,3);
            }
        }

        internal sealed class RowDrag
        {
            readonly Dashboard view;
            readonly ListBox list;
            readonly DispatcherTimer scroll=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(110) };
            int from=-1;
            object row;
            Point start;
            InsertionLine line;
            AdornerLayer layer;
            ScrollViewer viewer;

            internal RowDrag(Dashboard dashboard,ListBox box)
            {
                view=dashboard;
                list=box;
                list.Resources["ReorderGrip"]=Visibility.Visible;
                list.PreviewMouseLeftButtonDown+=Down;
                list.PreviewMouseMove+=Motion;
                list.PreviewMouseLeftButtonUp+=Up;
                list.LostMouseCapture+=(s,e)=>{ if (from>=0 && !list.IsMouseCaptured) Cancel(); };
                view.Window.Deactivated+=(s,e)=>Cancel();
                view.Window.PreviewKeyDown+=(s,e)=>{
                    if (from>=0 && e.Key==Key.Escape) { Cancel(); e.Handled=true; }
                };
                scroll.Tick+=(s,e)=>{
                    var p=Mouse.GetPosition(list);
                    if (!Valid || Mouse.LeftButton!=MouseButtonState.Pressed) { Cancel(); return; }
                    if (!Inside(p)) return;
                    if (p.Y<18) viewer.LineUp();
                    else if (p.Y>list.ActualHeight-18) viewer.LineDown();
                    else return;
                    viewer.UpdateLayout();
                    Mark(p);
                };
            }

            bool Valid => from>=0 && from<list.Items.Count && row==list.Items[from] &&
                !view.InDialog && !view.disposed && list.IsVisible;
            bool Inside(Point p) => p.X>=0 && p.Y>=0 && p.X<list.ActualWidth && p.Y<list.ActualHeight;

            void Down(object sender,MouseButtonEventArgs e)
            {
                if (view.InDialog || from>=0) return;
                var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
                if (item==null) return;
                int index=list.ItemContainerGenerator.IndexFromContainer(item);
                if (index<0) return;
                // Commit a typed slider value against the old selection.
                if (Keyboard.FocusedElement is TextBox) Keyboard.ClearFocus();
                if (e.ClickCount==2 && list==view.games)
                {
                    e.Handled=true;
                    list.SelectedIndex=index;
                    view.EditGame(view.data.Current);
                    return;
                }
                if (!list.CaptureMouse()) return;
                e.Handled=true;
                Begin(index,e.GetPosition(list));
            }

            internal void Begin(int index,Point p)
            {
                from=index;
                row=list.Items[from];
                start=p;
            }

            void Motion(object sender,MouseEventArgs e)
            {
                if (from<0) return;
                e.Handled=true;
                if (!Valid || e.LeftButton!=MouseButtonState.Pressed) { Cancel(); return; }
                DragTo(e.GetPosition(list));
            }

            internal void DragTo(Point p)
            {
                if (line==null)
                {
                    if (Math.Abs(p.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance &&
                        Math.Abs(p.X-start.X)<SystemParameters.MinimumHorizontalDragDistance) return;
                    viewer=(ScrollViewer)VisualTreeHelper.GetChild(list,0);
                    layer=AdornerLayer.GetAdornerLayer(list);
                    line=new InsertionLine(list);
                    layer.Add(line);
                    list.Cursor=Cursors.SizeNS;
                }
                Mark(p);
            }

            // Only inspect visible containers. Virtualized rows may not exist.
            internal static int Gap(ListBox box,Point p,out double y)
            {
                y=0;
                if (p.X<0 || p.Y<0 || p.X>=box.ActualWidth || p.Y>=box.ActualHeight) return -1;
                var viewer=(ScrollViewer)VisualTreeHelper.GetChild(box,0);
                var host=viewer.Content as ItemsPresenter;
                if (host==null || p.X>=host.ActualWidth || VisualTreeHelper.GetChildrenCount(host)==0) return -1;
                var panel=(Panel)VisualTreeHelper.GetChild(host,0);
                int gap=-1;
                foreach (ListBoxItem item in panel.Children)
                {
                    double top=item.TranslatePoint(new Point(),box).Y;
                    if (top+item.ActualHeight<=0) continue;
                    if (top>=box.ActualHeight) break;
                    int index=box.ItemContainerGenerator.IndexFromContainer(item);
                    if (index<0) continue;
                    if (p.Y<top+item.ActualHeight/2) { y=top; gap=index; break; }
                    y=top+item.ActualHeight;
                    gap=index+1;
                }
                y=Math.Min(box.ActualHeight-2,Math.Max(2,y));
                return gap;
            }

            void Mark(Point p)
            {
                scroll.IsEnabled=Inside(p) && (p.Y<18 || p.Y>list.ActualHeight-18);
                int gap=Gap(list,p,out var y);
                line.Visibility=gap<0 ? Visibility.Hidden : Visibility.Visible;
                line.Y=y;
                line.InvalidateVisual();
            }

            void Up(object sender,MouseButtonEventArgs e)
            {
                if (from<0) return;
                e.Handled=true;
                DropAt(e.GetPosition(list));
            }

            internal void DropAt(Point p)
            {
                int index=from;
                bool drag=line!=null;
                int gap=Valid ? Gap(list,p,out _) : -1;
                Cancel();
                if (gap<0) return;
                if (drag) view.MoveRow(list,index,gap);
                else
                {
                    list.SelectedIndex=index;
                    (list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem)?.Focus();
                }
            }

            void Cancel()
            {
                if (from<0) return;
                from=-1;
                row=null;
                scroll.Stop();
                if (line!=null)
                {
                    layer.Remove(line);
                    line=null;
                    list.ClearValue(FrameworkElement.CursorProperty);
                }
                if (list.IsMouseCaptured) list.ReleaseMouseCapture();
            }
        }
    }
}
