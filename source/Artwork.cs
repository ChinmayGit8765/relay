using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


namespace Relay {
// All ornament is drawn at device-independent size. No bitmaps, external fonts or web views.
internal sealed class Art : FrameworkElement {
    readonly Action<DrawingContext,double,double> paint;
    public Art(Action<DrawingContext,double,double> draw){paint=draw;IsHitTestVisible=false;}
    protected override void OnRender(DrawingContext dc){if(ActualWidth>=1&&ActualHeight>=1)paint(dc,ActualWidth,ActualHeight);}
    static Color C(string x){return (Color)ColorConverter.ConvertFromString(x);}
    static Color Mix(Color a,Color b,double weight){return Color.FromRgb((byte)(a.R+(b.R-a.R)*weight),(byte)(a.G+(b.G-a.G)*weight),(byte)(a.B+(b.B-a.B)*weight));}
    static Color Shade(Color c,double k){return Mix(c,k<0?Colors.Black:Colors.White,Math.Abs(k));}
    static Color Fade(Color c,double alpha){c.A=(byte)(alpha*255);return c;}
    static SolidColorBrush Fill(Color c){var solid=new SolidColorBrush(c);solid.Freeze();return solid;}
    static Pen Stroke(Color c,double size=1){var pen=new Pen(Fill(c),size);pen.Freeze();return pen;}
    static LinearGradientBrush Ramp(bool vertical,params Color[] colors){
        var a=new LinearGradientBrush{StartPoint=new Point(),EndPoint=vertical?new Point(0,1):new Point(1,0)};
        for(int i=0;i<colors.Length;i++)a.GradientStops.Add(new GradientStop(colors[i],i/(colors.Length-1.0)));
        a.Freeze();return a;
    }
    static RadialGradientBrush Glow(double x,double y,double r,params Color[] colors){
        var b=new RadialGradientBrush{Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=r,RadiusY=r};
        for(int i=0;i<colors.Length;i++)b.GradientStops.Add(new GradientStop(colors[i],i/(colors.Length-1.0)));
        b.Freeze();return b;
    }
    static void Line(DrawingContext d,Color c,double x1,double y1,double x2,double y2,double width=1){
        d.DrawLine(Stroke(c,width),new Point(x1,y1),new Point(x2,y2));
    }
    static void Shape(DrawingContext d,Brush fill,Pen pen,params double[] pairs){
        var g=new StreamGeometry();
        using(var s=g.Open()){s.BeginFigure(new Point(pairs[0],pairs[1]),fill!=null,fill!=null);
            for(int i=2;i<pairs.Length;i+=2)s.LineTo(new Point(pairs[i],pairs[i+1]),true,false);}
        g.Freeze();d.DrawGeometry(fill,pen,g);
    }
    static void Cut(DrawingContext d,double x,double y,double a,double b,Color col){
        var light=Shade(col,.56);var dark=Shade(col,-.65);
        Shape(d,Ramp(true,light,col,dark),Stroke(dark,.75),x-a,y,x,y-b,x+a,y,x,y+b);
        Shape(d,Fill(col),null,x-a*.7,y,x,y+b*.65,x+a*.7,y,x,y-b*.65);
        Line(d,light,x-a*.55,y,x,y-b*.58,.8);
    }
    static Brush grain;
    static Brush Grain(){
        if(grain!=null)return grain;
        var bytes=new byte[96*96*4];var rng=new Random(52);
        for(int i=0;i<bytes.Length;i+=4){
            byte val=(byte)(rng.Next(2)*255);
            bytes[i]=bytes[i+1]=bytes[i+2]=val;bytes[i+3]=(byte)rng.Next(val==0?26:8);
        }
        var tex=System.Windows.Media.Imaging.BitmapSource.Create(96,96,96,96,PixelFormats.Bgra32,null,bytes,96*4);
        tex.Freeze();
        var brush=new ImageBrush(tex){Viewport=new Rect(0,0,96,96),ViewportUnits=BrushMappingMode.Absolute,TileMode=TileMode.Tile};
        brush.Freeze();return grain=brush;
    }
    internal static Art Frame(Skin s,bool mini){
        return new Art((d,w,h)=>{
            var bg=C(s.Background);var metal=C(s.Metal);var edge=C(s.Border);var panel=C(s.Panel);
            double radius=s.Ornate?10:mini?22:16;
            Rect outer=new Rect(1,1,w-2,h-2);
            d.DrawRoundedRectangle(Ramp(true,panel,bg,Shade(bg,-.14),bg,Mix(bg,panel,.47)),Stroke(edge,1.5),outer,radius,radius);
            if(!s.Ornate||w<100||h<45)return;
            d.DrawRoundedRectangle(Grain(),null,outer,radius,radius);
            var trim=Ramp(true,Shade(metal,.21),edge,Shade(edge,-.34),edge,metal);
            d.DrawRoundedRectangle(null,new Pen(trim,1),new Rect(3.5,3.5,w-7,h-7),7,7);
            d.DrawRoundedRectangle(null,Stroke(Fade(edge,.6),.8),new Rect(6,6,w-12,h-12),5,5);
            foreach(int a in new[]{1,-1})foreach(int b in new[]{1,-1}){
                d.PushTransform(new MatrixTransform(a,0,0,b,a<0?w:0,b<0?h:0));
                var dark=Shade(edge,-.56);var shine=Shade(metal,.35);
                Shape(d,Ramp(true,metal,edge,dark),Stroke(dark,.8),2,11,11,2,47,2,30,5,17,5,5,17,5,30,2,39);
                Shape(d,null,Stroke(shine,.9),2,23,3,12,12,3,41,3);
                Shape(d,null,Stroke(metal,.9),6,21,11,12,20,7,27,7);
                Shape(d,Fill(dark),Stroke(edge,.8),9,11,11,9,21,5,14,13,5,21);
                Cut(d,10,10,3.8,3.8,metal);
                Line(d,edge,22,8,64,5,.7);
                d.Pop();
            }
            if(!mini){
                var streak=Ramp(false,Fade(edge,0),metal,Fade(edge,0));
                d.DrawRectangle(streak,null,new Rect(w*.25,3,w*.5,1.5));
                Cut(d,w/2,h-4.6,10,3.9,metal);Cut(d,w/2-14,h-4.6,2.4,2.4,edge);Cut(d,w/2+14,h-4.6,2.4,2.4,edge);
            }
        });
    }
    internal static Art Divider(Skin s){
        return new Art((d,w,h)=>{
            var light=C(s.Metal);var line=C(s.Border);
            d.DrawRectangle(Ramp(false,Fade(line,.05),line,Fade(light,.88),line,Fade(line,.05)),null,new Rect(0,h/2-.5,w,1));
            if(!s.Ornate)return;
            Cut(d,w/2,h/2,6,3.5,light);Cut(d,w/2-10,h/2,2,1.8,light);Cut(d,w/2+10,h/2,2,1.8,light);
        }){Height=8,Margin=new Thickness(14,0,14,0)};
    }
    internal static Art Jewel(Skin s,string tone,bool crest){
        var art=new Art((d,w,h)=>{
            var accent=C(tone);var metal=C(s.Metal);var edge=C(s.Border);var dark=Shade(edge,-.77);
            double x=w/2,y=h/2;
            d.PushTransform(new TranslateTransform(x,y));
            double scale=Math.Min(w,h)/48;
            d.PushTransform(new ScaleTransform(scale,scale));
            var p=new Point();
            if(!s.Ornate){
                d.DrawEllipse(Fill(Fade(accent,.12)),Stroke(Fade(accent,.55)),p,16.5,16.5);
                if(crest)for(int k=-1;k<=1;k++)Line(d,accent,-3+6*k,k==0?8:6,3+6*k,k==0?-8:-6,2.8);
                d.Pop();d.Pop();return;
            }
            var rim=Ramp(true,Shade(metal,.51),metal,Shade(edge,-.25),Shade(metal,-.47),metal);
            if(crest){
                for(int k=0;k<8;k++){
                    d.PushTransform(new RotateTransform(45*k));double r=k%2==0?23:19;
                    Shape(d,rim,Stroke(dark,1),-5,-12,0,-r,5,-12);
                    Shape(d,Fill(Shade(edge,-.21)),null,0,-r+1,5,-12,0,-14);
                    d.Pop();
                }
            }
            d.DrawEllipse(Glow(.5,.5,.5,Fade(accent,.45),Fade(accent,.15),Fade(accent,0)),null,p,24,24);
            d.DrawEllipse(rim,Stroke(dark,1),p,17.5,17.5);
            d.DrawEllipse(Fill(dark),Stroke(Shade(edge,-.22),1.1),p,15.6,15.6);
            d.DrawEllipse(Glow(.38,.20,.84,Shade(accent,.15),Shade(accent,-.27),Shade(accent,-.77),Shade(accent,-.41)),Stroke(metal,.75),p,13.6,13.6);
            d.DrawEllipse(Glow(.5,.95,.69,Fade(accent,.67),Fade(accent,.1),Fade(accent,0)),null,p,13,13);
            d.DrawEllipse(Ramp(true,Fade(Colors.White,.31),Fade(Colors.White,0)),null,new Point(-1,-7),9.5,5.25);
            for(int k=0;k<4;k++){
                d.PushTransform(new RotateTransform(90*k));
                if(!crest)Cut(d,0,-17.5,2.5,4.5,metal);
                else Cut(d,0,-17.5,2.3,2.7,accent);
                d.Pop();
            }
            if(crest){
                var light=Shade(accent,.83);
                Shape(d,Ramp(true,light,accent,Shade(accent,-.32)),Stroke(light,.85),0,-11,7,0,0,11,-7,0);
                Shape(d,Fill(Shade(accent,-.55)),null,0,-9,5.5,0,0,2);
                Shape(d,Fill(light),null,0,-9,0,2,-5.5,0);
                Shape(d,Fill(Shade(accent,.27)),null,0,2,0,10,-5.5,0);
            }
            d.Pop();d.Pop();
        });
        art.Width=art.Height=crest?46:42;return art;
    }
    internal static Border Switch(Skin s,bool on){
        var knob=new Border{Width=on?12:10,Height=on?12:10,CornerRadius=new CornerRadius(6),Background=Fill(C(on?s.Background:s.Muted)),
            HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3,0,3,0)};
        return new Border{Width=38,Height=20,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=Fill(C(on?s.Metal:s.Muted)),
            Background=on?Fill(C(s.Metal)):Brushes.Transparent,Child=knob,VerticalAlignment=VerticalAlignment.Center};
    }
    internal static FrameworkElement Meter(Skin s,Steps steps,string tone,double height){
        return new Art((d,w,h)=>{
            if(w<22||h<4)return;
            Color color=C(tone);Color metal=C(s.Metal);Color edge=C(s.Border);
            double pad=s.Ornate?5:1,y=h*.5,len=w-2*pad,thickness=h-3,portion=(double)steps.Done/steps.Total;
            var slot=new Rect(pad,1.5,len,thickness);
            var outline=s.Ornate?Ramp(true,Shade(edge,-.5),edge,metal):Ramp(true,edge,edge);
            d.DrawRoundedRectangle(Fill(Shade(C(s.Background),-.7)),new Pen(outline,.9),new Rect(pad-.5,1,len+1,h-2),2,2);
            d.PushClip(new RectangleGeometry(slot,1,1));
            if(portion>0){
                var tint=Ramp(true,Shade(color,.5),color,Shade(color,-.25),Shade(color,-.54),Shade(color,-.1));
                d.DrawRectangle(s.Ornate?(Brush)tint:Fill(color),null,new Rect(pad,1.5,len*portion,thickness));
                Line(d,Fade(Colors.White,.45),pad,2.4,pad+len*portion,2.4,.7);
                if(portion<1)Line(d,Shade(color,.68),pad+len*portion-.6,1.5,pad+len*portion-.6,h-1.5,1.4);
            }
            if(steps.Total<=24&&len/steps.Total>8)
                for(int n=1;n<steps.Total;n++)Line(d,Fade(Colors.Black,.72),pad+n*len/steps.Total,1,pad+n*len/steps.Total,h-1,1.5);
            d.Pop();
            if(s.Ornate){
                Cut(d,pad,y,4.2,Math.Min(y,4.2),metal);Cut(d,w-pad,y,4.2,Math.Min(y,4.2),metal);
            }
        }){Height=height};
    }
}
}
