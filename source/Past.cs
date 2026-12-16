using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Relay {
// The Previous tab, and the details that open under a row: what happened, what it made, where to go next.
internal partial class Dock {
    const string pinIcon="M6,2 H12 L11,8 14,11 H4 L7,8 Z M9,11 V16";
    readonly string pinFile=Path.Combine(folder,"pins.txt");
    readonly List<Output> pins=new List<Output>();
    readonly HashSet<string> opened=new HashSet<string>();
    Dictionary<string,Story> stories=new Dictionary<string,Story>();
    List<Story> earlier=new List<Story>();
    bool past,pastRead,pastDue;int pastMax=8;
    DateTime pastAt;

    void LoadPins(){
        try{foreach(var l in File.ReadAllLines(pinFile)){var p=l.Split('\t');if(p.Length==3)pins.Add(new Output{Kind=p[0],Label=p[1],Where=p[2]});}}catch{}
    }
    void Pin(Output o){
        if(pins.RemoveAll(p=>p.Where==o.Where)==0)pins.Add(o);
        if(!preview)try{Directory.CreateDirectory(folder);Store(pinFile,pins.Select(p=>p.Kind+"\t"+p.Label+"\t"+p.Where));}catch{warning="Could not save the pin";}
        Render(true);Refocus("pin"+o.Where);
    }
    void Flip(string key){if(!opened.Remove(key))opened.Add(key);Render(true);Refocus("more"+key);}
    void Tab(bool previous){
        if(past!=previous){past=previous;pastMax=8;scroll=0;pastDue=previous;}
        Render(true);Refocus(past?"tab1":"tab0");
        if(past&&!preview)Poll();
    }
    static string Ago(DateTime t){
        var d=DateTime.UtcNow-t;
        return d.TotalMinutes<1?"just now":d.TotalHours<1?(int)d.TotalMinutes+"m ago":d.TotalHours<24?(int)d.TotalHours+"h ago":(int)d.TotalDays+"d ago";
    }
    static string Day(DateTime t){
        int days=(DateTime.Today-t.ToLocalTime().Date).Days;
        return days<1?"Today":days==1?"Yesterday":t.ToLocalTime().ToString("dddd");
    }
    static TextBlock Wrap(string s,double size,string hex,int lines){
        var t=T(s,size,hex);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=Math.Ceiling(size*1.4);t.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        t.MaxHeight=t.LineHeight*lines;return t;
    }
    static TextBlock Caption(string s){var t=T(s,12,muted,true);t.Margin=new Thickness(0,9,0,2);return t;}

    // The same details for a live row and for a closed session.
    FrameworkElement Details(Story s,Session live){
        var box=new StackPanel{Margin=new Thickness(live==null?13:56,0,10,10)};
        string need=live!=null&&live.State==Phase.Ask&&s!=null?s.Need:"";
        if(need!=""){box.Children.Add(Caption("Waiting for"));box.Children.Add(Wrap(Talk.Cut(Talk.Plain(need),260),13.5,gold,5));}
        string text=s==null?"":Talk.Cut(Talk.Plain(s.Happened),360);
        box.Children.Add(Caption("What happened"));
        box.Children.Add(Wrap(text==""?"No reply yet.":text,13.5,white,8));
        if(s!=null&&s.Asked!=""){box.Children.Add(Caption("You asked"));box.Children.Add(Wrap(s.Asked,12.5,muted,2));}
        if(s!=null&&s.Made.Count>0){box.Children.Add(Caption("Made or linked"));foreach(var o in s.Made)box.Children.Add(Made(o));}
        var row=H();row.Margin=new Thickness(-8,8,0,0);
        if(live!=null){row.Children.Add(Word("Go to session",()=>Open(live),true));row.Children.Add(Word("More",()=>RowMenu(live),false));}
        else row.Children.Add(Word(s.Claude?"Continue in a terminal":"Open in Codex",()=>Continue(s),true));
        box.Children.Add(row);return box;
    }
    Button Word(string text,Action act,bool main){
        var t=T(text,13.5,main?skin.Metal:muted,true);t.Margin=new Thickness(8,0,8,0);
        var b=Click(t,text,act);b.Height=36;return b;
    }
    FrameworkElement Made(Output o){
        var g=G(-1,34);g.Margin=new Thickness(-8,0,0,0);
        var inner=G(0,-1);inner.ColumnDefinitions[0].Width=GridLength.Auto;inner.Margin=new Thickness(8,0,4,0);
        var kind=T(o.Kind,12.5,muted);kind.Margin=new Thickness(0,0,8,0);Put(inner,kind,0);Put(inner,T(o.Label,13,blue,true),1);
        var b=Click(inner,"Open "+o.Kind.ToLowerInvariant()+" "+o.Label,()=>OpenMade(o),o.Where);b.Height=34;Put(g,b,0);
        bool on=pins.Any(p=>p.Where==o.Where);
        var pin=Click(Icon(pinIcon,on?gold:muted,on?2:1.3,18),(on?"Unpin ":"Pin ")+o.Label,()=>Pin(o),on?"Unpin":"Pin. It stays at the top of Previous.");
        pin.Height=pin.Width=34;pin.Tag="pin"+o.Where;buttons["pin"+o.Where]=pin;Put(g,pin,1);
        return g;
    }
    // Documents open. Anything that could run is only shown in its folder.
    static readonly string[] readable={".md",".txt",".html",".htm",".pdf",".png",".jpg",".jpeg",".gif",".webp",".csv",".xlsx",".docx",".pptx",".json",".log"};
    internal static bool Opens(string file){return readable.Contains(Path.GetExtension(file).ToLowerInvariant());}
    void OpenMade(Output o){
        bool ok=false;Uri u;
        try{
            if(o.Web){if(Uri.TryCreate(o.Where,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https"))ok=Switch.Launch(u.AbsoluteUri);}
            else if(File.Exists(o.Where)){
                if(Opens(o.Where))ok=Switch.Launch(o.Where);
                if(!ok){Process.Start("explorer.exe","/select,\""+o.Where+"\"");ok=true;}
            }
        }catch{}
        if(!ok){Page("That did not open",o.Web?"Windows has no app for this link.":"The file is moved or deleted.");Choice("Back to the list",Back);}
    }
    void Continue(Story s){
        if(s.Claude?Switch.Resume(s.Folder,s.Id):Switch.Launch(Switch.ThreadLink(s.Id))){past=false;Back();return;}
        Page("It did not open",s.Claude?"The folder of this session is gone, or Windows Terminal is not installed.":"Install the Codex app to open this chat.");
        Choice("Back to the list",Back);
    }

    void PastList(StackPanel list){
        Action<string> title=s=>{var t=Caption(s);t.Margin=new Thickness(13,10,0,4);list.Children.Add(t);};
        if(pins.Count>0){title("Pinned");foreach(var p in pins.ToList()){var m=Made(p);m.Margin=new Thickness(5,0,4,0);list.Children.Add(m);}}
        if(earlier.Count==0){
            var none=Wrap(pastRead||preview?"No closed sessions in the last 7 days. A session shows here after you close it.":"Reading the last 7 days",13.5,muted,3);
            none.Margin=new Thickness(13,12,10,14);list.Children.Add(none);return;
        }
        string day="";
        foreach(var item in earlier.Take(pastMax)){
            var s=item;bool open=opened.Contains(s.Id);
            if(Day(s.Last)!=day){day=Day(s.Last);title(day);}
            string name=labels.Where(l=>l.Key==s.Id).Select(l=>l.Value).FirstOrDefault()??s.Name;
            var g=G(-1,34);g.Margin=new Thickness(11,0,0,0);g.Height=54+(largerText?5:0);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            text.Children.Add(T(name,largerText?16:14.5,white,true));
            var sub=T(Ago(s.Last)+"  ·  "+s.Line,largerText?14:12.5,muted);sub.Margin=new Thickness(0,2,0,0);text.Children.Add(sub);
            Put(g,text,0);Put(g,Icon(open?up:down,muted,1.5,18),1);
            var b=Click(g,name+", "+Ago(s.Last)+", "+(s.Claude?"Claude Code":"Codex")+", details "+(open?"open":"closed"),()=>Flip(s.Id));
            b.Tag="more"+s.Id;buttons["more"+s.Id]=b;list.Children.Add(b);
            if(open)list.Children.Add(Details(s,null));
        }
        if(earlier.Count>pastMax){
            var m=Word("Show more",()=>{pastMax+=10;pastDue=true;Render(true);if(!preview)Poll();},false);
            m.HorizontalAlignment=HorizontalAlignment.Left;m.Margin=new Thickness(3,2,0,4);list.Children.Add(m);
        }
    }
}
}
