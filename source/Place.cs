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
    internal static Rect Fit(Rect rest,Size size,Rect area){
        double x=Math.Max(area.Left,Math.Min(Left0(rest,size.Width,area),area.Right-size.Width));
        double y=Math.Max(area.Top,Math.Min(rest.Top,area.Bottom-size.Height));
        return new Rect(new Point(x,y),size);
    }
    // The list scrolls before the window has to move up.
    double Room{get{return Math.Min(Math.Min(640,area.Height-140),Math.Max(380,area.Bottom-rest.Top-135));}}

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
            rest=new Rect(Left,Top,ActualWidth,ActualHeight);Lay();Save();
        };
    }
    static bool Inside<T>(object at)where T:DependencyObject{
        for(var d=at as DependencyObject;d!=null;d=d is Visual?VisualTreeHelper.GetParent(d):LogicalTreeHelper.GetParent(d))if(d is T)return true;
        return false;
    }
}
}
