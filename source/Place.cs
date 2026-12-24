using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Relay {
// Where the window stands. The person sets one resting place. Every size change is measured from it, so nothing drifts.
internal partial class Dock {
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int d,uint flags);
    [StructLayout(LayoutKind.Sequential)]struct Box{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Box r);
    Rect rest,area=SystemParameters.WorkArea;
    Point pressAt;bool pressed;

    static double Left0(Rect rest,double width,Rect area){
        // On the right half of a screen the right edge stays still. On the left half the left edge does.
        return rest.Left+rest.Width/2>area.Left+area.Width/2?rest.Right-width:rest.Left;
    }
    static double Top0(Rect rest,double height,Rect area){
        // The same rule up and down: on the lower half of a screen Relay grows up, so it can stand on the taskbar.
        return InLower(rest,area)?rest.Bottom-height:rest.Top;
    }
    static bool InLower(Rect rest,Rect area){return rest.Top+rest.Height/2>area.Top+area.Height/2;}
    bool Low{get{return !preview&&InLower(rest,area);}}
    // Near an edge means at the edge. This is measured with the margin of the card.
    internal static Rect Snap(Rect r,Rect area){
        const double near=24;double x=r.Left,y=r.Top;
        if(x<area.Left+near)x=area.Left;else if(r.Right>area.Right-near)x=area.Right-r.Width;
        if(y<area.Top+near)y=area.Top;else if(r.Bottom>area.Bottom-near)y=area.Bottom-r.Height;
        return new Rect(x,y,r.Width,r.Height);
    }
    internal static Rect Fit(Rect rest,Size size,Rect area){
        double x=Math.Max(area.Left,Math.Min(Left0(rest,size.Width,area),area.Right-size.Width));
        double y=Math.Max(area.Top,Math.Min(Top0(rest,size.Height,area),area.Bottom-size.Height));
        return new Rect(new Point(x,y),size);
    }
    // Both tabs and all pages have this height, so the tabs do not move under the pointer. Only a long list makes it higher.
    double Room{get{return Math.Min(Math.Max(400,Math.Min(600,visible.Count*RowHeight+12)),area.Height*100/scale-150);}}

    void Put(UIElement face,double width){Content=face;Lay();}
    void Lay(){
        if(preview||hwnd==IntPtr.Zero)return;
        var source=PresentationSource.FromVisual(this);var face=Content as FrameworkElement;if(source==null||source.CompositionTarget==null||face==null)return;
        var screen=Forms.Screen.FromHandle(hwnd).WorkingArea;var back=source.CompositionTarget.TransformFromDevice;var to=source.CompositionTarget.TransformToDevice;
        area=new Rect(back.Transform(new Point(screen.Left,screen.Top)),back.Transform(new Point(screen.Right,screen.Bottom)));
        UpdateLayout();face.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
        var r=Fit(rest,face.DesiredSize,area);var a=to.Transform(r.TopLeft);var b=to.Transform(new Point(r.Width,r.Height));
        int x=(int)Math.Round(a.X),y=(int)Math.Round(a.Y),w=(int)Math.Ceiling(b.X),d=(int)Math.Ceiling(b.Y);Box now;
        // Place and size change in one call, so no frame shows the new size at the old place.
        if(!GetWindowRect(hwnd,out now)||now.Left!=x||now.Top!=y||now.Right-now.Left!=w||now.Bottom-now.Top!=d)SetWindowPos(hwnd,IntPtr.Zero,x,y,w,d,0x0214);
        face.InvalidateMeasure();
    }
    // Drag from any place on Relay. A short press is still a click.
    void Drags(){
        PreviewMouseLeftButtonDown+=(s,e)=>{pressAt=e.GetPosition(this);pressed=!Inside<TextBox>(e.OriginalSource)&&!Inside<ScrollBar>(e.OriginalSource);};
        PreviewMouseLeftButtonUp+=(s,e)=>pressed=false;
        PreviewMouseMove+=(s,e)=>{
            if(!pressed||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(this)-pressAt).Length<7)return;
            pressed=false;Mouse.Capture(null);
            try{DragMove();}catch{return;}
            rest=new Rect(Left,Top,ActualWidth,ActualHeight);Lay();
            var at=Snap(rest,area);if(at!=rest){rest=at;Lay();}Render(true);Save();
        };
    }
    static bool Inside<T>(object at)where T:DependencyObject{
        for(var d=at as DependencyObject;d!=null;d=d is Visual?VisualTreeHelper.GetParent(d):LogicalTreeHelper.GetParent(d))if(d is T)return true;
        return false;
    }
}
}
