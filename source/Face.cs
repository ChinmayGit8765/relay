using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;

namespace Relay {
// Draws the list, the strip and the small parts they share. No state changes here.
internal partial class Dock : Window {
    const string down="M3,6 L9,12 15,6",up="M3,12 L9,6 15,12",arrow="M4,14 L14,4 M5,4 H14 V13";
    const string cog="M7.6,3.6 L7.8,1.2 L10.2,1.2 L10.4,3.6 L11.8,4.2 L13.6,2.6 L15.4,4.4 L13.8,6.2 L14.4,7.6 L16.8,7.8 L16.8,10.2 L14.4,10.4 L13.8,11.8 L15.4,13.6 L13.6,15.4 L11.8,13.8 L10.4,14.4 L10.2,16.8 L7.8,16.8 L7.6,14.4 L6.2,13.8 L4.4,15.4 L2.6,13.6 L4.2,11.8 L3.6,10.4 L1.2,10.2 L1.2,7.8 L3.6,7.6 L4.2,6.2 L2.6,4.4 L4.4,2.6 L6.2,4.2 Z M9,6.4 A2.6,2.6 0 1 0 9,11.6 A2.6,2.6 0 1 0 9,6.4 Z";
    const string clock="M9,2 A7,7 0 1 0 9,16 A7,7 0 1 0 9,2 Z M9,5 V9 L12,11",pencil="M3,15 L4,11 12,3 15,6 7,14 Z",undo="M4,3 V7 H8 M4,7 A6,6 0 1 1 4,12",swap="M3,6 H14 L11,3 M15,12 H4 L7,15",drop="M4,14 H14";
    const string ticket="M2,4 H16 V7 A2,2 0 0 0 16,11 V14 H2 V11 A2,2 0 0 0 2,7 Z M11,5 V6 M11,8 V9 M11,11 V12";
    const string test="M3,4 L3,14 Q3,16 5,16 H14 Q16,16 16,14 V10 M3,4 Q3,2 5,2 H11 M7,8 L10,11 17,3";
    const string windows="M2,5 H13 V15 H2 Z M6,2 H16 V12";
    const string terminal="M2,5 L6,9 2,13 M9,13 H15";
    const string close="M4,4 L14,14 M14,4 L4,14";
    static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
    readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
    TextBlock headline;
    static SolidColorBrush B(string hex){
        SolidColorBrush brush;
        if(!colors.TryGetValue(hex,out brush)){
            brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));brush.Freeze();colors[hex]=brush;
        }
        return brush;
    }
    static string Tone(Session x){
        if(x.Gone)return muted;
        switch(x.State){
            case Phase.Ask:return gold;
            case Phase.Failed:return red;
            case Phase.Ready:return green;
            case Phase.Busy:return blue;
            case Phase.Unknown:return gold;
            default:return muted;
        }
    }
    static string AgeText(DateTime since){
        TimeSpan elapsed=DateTime.UtcNow-since;
        return elapsed.TotalSeconds<60?"now":elapsed.TotalHours<1?(int)elapsed.TotalMinutes+"m":
               elapsed.TotalDays<1?(int)elapsed.TotalHours+"h "+elapsed.Minutes+"m":(int)elapsed.TotalDays+"d";
    }
    static TextBlock T(string s,double size,string hex,bool bold=false){
        var t=new TextBlock{Text=s,Foreground=B(hex),FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        TextOptions.SetTextFormattingMode(t,scale==100?TextFormattingMode.Display:TextFormattingMode.Ideal);return t;
    }
    static StackPanel H(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
    static Grid G(params double[] widths){
        var g=new Grid();
        foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?new GridLength(-w,GridUnitType.Star):new GridLength(w)});
        return g;
    }
    static void Put(Grid g,UIElement el,int col){Grid.SetColumn(el,col);g.Children.Add(el);}
    new static FrameworkElement Icon(string geo,string hex,double weight=1.55,double size=18){
        return new Path{Data=Geometry.Parse(geo),Stroke=B(hex),StrokeThickness=weight,Width=size,Height=size,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    }
    static FrameworkElement Signal(Session x) {
        string color=Tone(x);
        if(x.Gone||x.State==Phase.Idle||x.State==Phase.Paused)return Icon("M4,10 H16","#777B80",1.4,20);
        if(x.State==Phase.Busy)return Icon("M3,8 V12 M7,5 V15 M11,3 V17 M15,6 V14 M19,8 V12",color,2,20);
        if(x.State==Phase.Ready)return Icon("M3,10 L8,15 17,5",color,2,20);
        if(x.State==Phase.Failed)return Icon("M5,5 L15,15 M15,5 L5,15",color,2,20);
        if(x.State==Phase.Unknown)return Icon("M7,7 Q7,4 10,4 Q13,4 13,7 Q13,9 10,10.5 V12 M10,15.5 V15.6",color,1.9,20);
        return Icon("M10,2 L18,10 10,18 2,10 Z M10,6.5 V10 M10,13 V13.1",color,1.7,20);
    }
    static Border Rule(){return new Border{Height=1,Background=B(line),Margin=new Thickness(17,0,17,0)};}
    Button Small(string geometry,string title,Action call,double weight=1.55){
        var b=Click(Icon(geometry,muted,weight),title,call,title);b.Height=b.Width=36;b.VerticalAlignment=VerticalAlignment.Center;return b;
    }
    static string Spoken(DateTime since){
        var t=DateTime.UtcNow-since;
        return t.TotalMinutes<1?"less than a minute":t.TotalHours<1?(int)t.TotalMinutes+" minutes":(int)t.TotalHours+" hours "+t.Minutes+" minutes";
    }
    // The second line says what matters for this state, in the words of the agent or of the person.
    string LineFor(Session x){
        Story s;if(!stories.TryGetValue(x.Id,out s))return x.Host;
        string text=x.State==Phase.Ask&&s.Need!=""?Talk.First(s.Need):x.State==Phase.Busy?s.Asked:s.Line;
        return text==""?x.Host:x.Host+"  ·  "+text;
    }
    double RowHeight{get{return (smallRows?44:54)+(largerText?5:0);}}
    FrameworkElement Row(Session item,int number,bool sample=false){
        var plan=item.Gone?null:ProgressFor(item);
        var color=Tone(item);
        var g=G(49,-1);
        g.Height=RowHeight+(plan==null?0:largeBars?18:14);g.Opacity=item.Gone?.45:1;
        var sigil=G(-1);
        Put(sigil,Art.Jewel(skin,color,false),0);
        if(keys&&number<=9&&!sample){
            var n=T(number.ToString(),17,skin.Ornate?"#FFF8EA":color,true);n.HorizontalAlignment=HorizontalAlignment.Center;Put(sigil,n,0);
        }else{
            var signal=(System.Windows.Shapes.Path)Signal(item);
            if(skin.Ornate)signal.Stroke=B("#FFF5DA");
            signal.StrokeThickness=1.75;signal.RenderTransformOrigin=new Point(.5,.5);signal.RenderTransform=new ScaleTransform(.88,.88);
            Put(sigil,signal,0);
        }
        Put(g,sigil,0);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,4,0)};
        var title=G(-1,0);title.ColumnDefinitions[1].Width=GridLength.Auto;
        Put(title,T(item.Title,largerText?17:15,white,true),0);
        var time=T(AgeText(item.Since),largerText?13.5:12,muted);time.Margin=new Thickness(9,0,1,0);
        Put(title,time,1);text.Children.Add(title);
        var detail=G(0,-1,0);detail.ColumnDefinitions[0].Width=detail.ColumnDefinitions[2].Width=GridLength.Auto;
        detail.Margin=new Thickness(0,smallRows?0:2,0,plan==null?0:4);
        Put(detail,T(item.Label,largerText?14:12.5,color,true),0);
        Put(detail,T("  ·  "+(sample?item.Host:LineFor(item)),largerText?14:12.5,muted),1);
        if(plan!=null){
            var count=T(plan.Count,largerText?14:13,white,true);
            count.Margin=new Thickness(6,0,0,0);Put(detail,count,2);
        }
        text.Children.Add(detail);
        if(plan!=null)text.Children.Add(Art.Meter(skin,plan,color,largeBars?14:10));
        Put(g,text,1);
        if(sample)return g;
        var btn=Click(g,item.Title+", "+item.Label+", "+Spoken(item.Since)+", "+item.Host+(item.Place==item.Host?"":", "+item.Place)+(plan==null?"":", "+plan.Spoken),()=>Open(item),
            item.Title+"\n"+item.Host+", "+item.Label.ToLowerInvariant()+" since "+item.Since.ToLocalTime().ToString("HH:mm")+"\n"+item.Folder);
        btn.Tag=item.Key;buttons[item.Key]=btn;
        btn.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;if(!item.Gone)RowMenu(item);};
        var line=G(-1,34);Put(line,btn,0);
        if(item.Gone)return line;
        bool open=opened.Contains(item.Key);
        var more=Click(Icon(open?up:down,muted,1.5,18),(open?"Hide":"Show")+" details of "+item.Title,()=>Flip(item.Key),open?"Hide details":"What happened, links and files");
        more.Tag="more"+item.Key;buttons["more"+item.Key]=more;Put(line,more,1);
        if(!open)return line;
        Story story;stories.TryGetValue(item.Id,out story);
        var all=new StackPanel();all.Children.Add(line);all.Children.Add(Details(story,item));return all;
    }
    static string Summary(List<Session> rows,bool loading,out string color){
        int ask=rows.Count(x=>!x.Gone&&x.State==Phase.Ask),failed=rows.Count(x=>!x.Gone&&x.State==Phase.Failed),ready=rows.Count(x=>!x.Gone&&x.State==Phase.Ready),
            quiet=rows.Count(x=>!x.Gone&&x.State==Phase.Unknown),busy=rows.Count(x=>!x.Gone&&x.State==Phase.Busy);
        int need=ask+failed; // a failure next to a question also needs the person
        color=ask>0?gold:failed>0?red:ready>0?green:quiet>0?gold:busy>0?blue:muted;
        return loading?"Starting":ask>0?need+(need==1?" needs you":" need you"):failed>0?failed+" failed":ready>0?ready+" ready":
            quiet>0?quiet+" to check":busy>0?busy+" working":"All quiet";
    }
    FrameworkElement Head(List<Session> rows){
        string color,label=Summary(rows,loading,out color);
        var go=target;
        var g=compact?G(46,-1,0,0,36):G(49,-1,36,36,36);
        g.Height=compact?65:67;g.Margin=new Thickness(12,3,9,0);
        Put(g,Art.Jewel(skin,skin.Ornate?"#E64F39":skin.Metal,true),0);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,3,0)};
        headline=T(label,compact?16:20,color,true);headline.FontFamily=new FontFamily(skin.Heading);System.Windows.Documents.Typography.SetNumeralStyle(headline,FontNumeralStyle.Lining);
        AutomationProperties.SetLiveSetting(headline,AutomationLiveSetting.Polite);
        var bars=H();bars.Margin=new Thickness(10,0,4,0);
        if(compact&&rows.Count>1){
            foreach(var row in rows.Where(x=>!x.Gone).Take(8)){
                int rank=Order.Rank(row);
                bars.Children.Add(new Rectangle{Fill=B(Tone(row)),Width=3,Height=rank==0?16:rank==1?12:rank==4||rank==5?4:8,
                    RadiusX=1.5,RadiusY=1.5,Margin=new Thickness(1.5,0,1.5,0)});
            }
            if(rows.Count>8)bars.Children.Add(T(" +"+(rows.Count-8),12,muted));
        }
        var top=G(-1,0);top.ColumnDefinitions[1].Width=GridLength.Auto;Put(top,headline,0);Put(top,bars,1);text.Children.Add(top);
        // The strip names one session: the one that waits, or else the one that works.
        var named=go??(compact?rows.FirstOrDefault(x=>!x.Gone&&(x.State==Phase.Unknown||x.State==Phase.Busy)):null);
        var plan=named==null||!compact?null:ProgressFor(named);
        text.Children.Add(named!=null?T(named.Title+(plan==null?"":"  ·  "+plan.Count),12.5,white):T(rows.Count==0?"Relay":"Relay  ·  "+rows.Count(x=>!x.Gone)+" open",12.5,muted));
        var inner=G(-1);Put(inner,text,0);
        string does=go!=null?"Go to "+go.Title:compact?"Show the full list":"Nothing waits for you";
        var quick=Click(inner,label+". "+does,()=>{if(go!=null)Open(go);else if(compact)Toggle();},does);
        quick.Tag="head";buttons["head"]=quick;quick.Height=compact?62:60;Put(g,quick,1);
        if(!compact)Put(g,Small(cog,"Settings",MenuPage,1.3),2);
        Put(g,Small(compact==Low?up:down,compact?"Show the full list":"Show the small strip",Toggle),compact?4:3);
        if(!compact&&(preview||tray!=null))Put(g,Small(close,"Hide in the tray",Hide),4);
        g.Background=Brushes.Transparent;
        g.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Toggle();};
        return g;
    }
    void Announce(){
        if(preview||headline==null||headline.Text==announced)return;
        announced=headline.Text;
        try{var peer=UIElementAutomationPeer.CreatePeerForElement(headline);if(peer!=null)peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);}catch{}
    }
    Border Shell(UIElement content,bool mini){
        // The margin keeps the frame off the edges of the screen, as in the standard version.
        var surface=G(-1);surface.Margin=new Thickness(Gap);
        Put(surface,Art.Frame(skin,mini),0);
        if(content is FrameworkElement)((FrameworkElement)content).Margin=new Thickness(0,skin.Ornate?3:0,0,mini?5:3);
        Put(surface,content,0);
        // The holder is scaled with its margin inside, so the shadow is not cut off.
        double k=scale/100.0;var holder=G(-1);holder.Width=mini?Narrow:Wide;holder.Children.Add(surface);
        if(scale!=100)holder.LayoutTransform=new ScaleTransform(k,k);
        return new Border{Width=holder.Width*k,Child=holder,SnapsToDevicePixels=true};
    }
    Button TabButton(string name,int n,bool on){
        var g=G(-1);var t=T(name,13.5,on?skin.Metal:muted,true);t.HorizontalAlignment=HorizontalAlignment.Center;Put(g,t,0);
        if(on)Put(g,new Border{Height=2,Width=54,Background=B(skin.Metal),CornerRadius=new CornerRadius(1),VerticalAlignment=VerticalAlignment.Bottom},0);
        var b=Click(g,name+(on?", selected":""),()=>Tab(n==1));b.Height=38;b.Tag="tab"+n;buttons["tab"+n]=b;return b;
    }
    Border Face(List<Session> rows){
        buttons.Clear();
        var stack=new StackPanel();stack.Children.Add(Head(rows));
        if(!compact){
            stack.Children.Add(Art.Divider(skin));
            // Two tabs at a fixed place. The list below changes and nothing moves under the pointer.
            var tabs=G(-1,-1);tabs.Margin=new Thickness(15,2,15,2);
            Put(tabs,TabButton("Now",0,!past),0);Put(tabs,TabButton("Previous",1,past),1);stack.Children.Add(tabs);
            var list=new StackPanel{Margin=new Thickness(12,1,17,3)};
            if(past)PastList(list);
            else if(rows.Count==0){
                var title=T(loading?"Looking for sessions":"No sessions are open",15,white,true);title.Margin=new Thickness(13,14,6,3);list.Children.Add(title);
                var desc=T(loading?"This takes a moment.":"Open an AI app or its command-line tool. It shows here.",13,muted);desc.Margin=new Thickness(13,0,6,15);list.Children.Add(desc);
            }else{int n=0;foreach(var x in rows){if(n!=0)list.Children.Add(new Border{Height=1,Background=B(line),Opacity=.32,Margin=new Thickness(55,0,11,0)});list.Children.Add(Row(x,++n));}}
            if(!String.IsNullOrWhiteSpace(warning)){var alert=T(warning,13,gold);alert.Margin=new Thickness(13,5,8,7);list.Children.Add(alert);}
            var scroller=Scroll(list,Room);scroller.Margin=new Thickness(0,0,0,7);
            scroller.ScrollChanged+=(s,e)=>{if(e.VerticalChange!=0)scroll=e.VerticalOffset;};
            scroller.ScrollToVerticalOffset(scroll);stack.Children.Add(scroller);
        }
        return Shell(stack,compact);
    }
}
}
