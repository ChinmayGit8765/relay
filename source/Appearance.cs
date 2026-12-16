using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

namespace Relay {
internal sealed class Skin {
    public string Name{get;set;} public string Background{get;set;} public string Panel{get;set;}
    public string Border{get;set;} public string Metal{get;set;} public string Text{get;set;} public string Muted{get;set;}
    public string Waiting{get;set;} public string Working{get;set;} public string Ready{get;set;} public string Failed{get;set;}
    public string Heading{get;set;} public bool Ornate{get;set;}
    internal static Skin Default(){return new Skin{Name="Ember",Background="#171415",Panel="#2A211C",Border="#825D38",Metal="#DCAB68",
        Text="#FFF0D3",Muted="#C5B49E",Waiting="#FFB64D",Working="#76C9FF",Ready="#80DDBC",Failed="#FF7967",Heading="Palatino Linotype",Ornate=true};}
    internal static Skin[] Parse(string json){
        var list=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=8}.Deserialize<Skin[]>(json);
        if(list==null||list.Length<1||list.Length>12)throw new FormatException();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var theme in list){
            if(theme==null||!Regex.IsMatch(theme.Name??"",@"^[\p{L}\p{N}][\p{L}\p{N} \-]{0,21}$")||!names.Add(theme.Name)||
                !Regex.IsMatch(theme.Heading??"",@"^[\p{L}\p{N} \-]{1,55}$"))throw new FormatException();
            foreach(var value in new[]{theme.Background,theme.Panel,theme.Border,theme.Metal,theme.Text,theme.Muted,
                theme.Waiting,theme.Working,theme.Ready,theme.Failed})if(!Regex.IsMatch(value??"",@"^#[0-9a-fA-F]{6}$"))throw new FormatException();
        }
        return list;
    }
}
internal partial class Dock {
    internal static Skin skin=Skin.Default();
    static string ink{get{return skin.Background;}} static string line{get{return skin.Border;}}
    static string white{get{return skin.Text;}} static string gold{get{return skin.Waiting;}}
    static string muted{get{return skin.Muted;}} static string blue{get{return skin.Working;}}
    static string green{get{return skin.Ready;}} static string red{get{return skin.Failed;}}
    const string paint="M9,1.5 A7.5,7.5 0 1 0 9,16.5 Q11,16.5 10,14 Q8.5,11 12,11 H13.5 Q17,11 16,7 Q15,2 9,1.5 Z M5,8 v0.5 M8,5.5 v0.5 M12,6 v0.5";
    const string stepsIcon="M2,4 H4 M7,4 H16 M2,9 H4 M7,9 H16 M2,14 H4 M7,14 H16";
    static readonly string themesPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"themes.json");
    readonly string styleFile=Path.Combine(folder,"appearance.txt");
    Skin[] styles=new[]{skin};
    string styleName="Ember",styleError="";
    bool styling,smallRows,largeBars,largerText;
    DateTime loadedStyle;
    void LoadAppearance(){
        try{var p=File.ReadAllLines(styleFile);
            if(p.Length==4){styleName=p[0];smallRows=p[1]=="True";largeBars=p[2]=="True";largerText=p[3]=="True";}
        }catch{}
        ReadStyles(true);
    }
    // The four themes are inside the program. A themes.json next to it replaces them.
    static Skin[] BuiltIn(){
        try{using(var s=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("themes.json"))
            using(var r=new StreamReader(s))return Skin.Parse(r.ReadToEnd());}catch{return new[]{Skin.Default()};}
    }
    bool ReadStyles(bool force){
        DateTime stamp;try{stamp=File.Exists(themesPath)?File.GetLastWriteTimeUtc(themesPath):DateTime.MinValue;}catch{return false;}
        if(!force&&stamp==loadedStyle)return false;
        loadedStyle=stamp; // a broken file is read once, then again only after a change
        try{
            if(stamp!=DateTime.MinValue&&new FileInfo(themesPath).Length>65536)throw new FormatException();
            styles=stamp==DateTime.MinValue?BuiltIn():Skin.Parse(File.ReadAllText(themesPath));styleError="";
        }catch{styleError="themes.json has an error. The last good themes stay.";if(styles.Length<2)styles=BuiltIn();}
        skin=styles.FirstOrDefault(x=>x.Name==styleName)??styles[0];styleName=skin.Name;colors.Clear();return true;
    }
    void StyleChanged(){
        if(!preview)try{Directory.CreateDirectory(folder);Store(styleFile,new[]{styleName,smallRows.ToString(),largeBars.ToString(),largerText.ToString()});}
        catch{styleError="Unable to save appearance.";}
        double at=pageScroll==null?0:pageScroll.VerticalOffset;var f=Keyboard.FocusedElement as FrameworkElement;string tag=f==null?null:f.Tag as string;
        Appearance();pageScroll.ScrollToVerticalOffset(at);if(tag!=null)Refocus(tag);
    }
    void Appearance(){
        Page("Appearance");styling=true;
        var sample=new Session{Id="example",Name="Preview  ·  Import orders",Host="Codex",Folder="Demo",State=Phase.Busy,
            Since=DateTime.UtcNow.AddMinutes(-7),Plan=new Steps(5,8,"Sample")};
        var row=Row(sample,1,true);options.Children.Add(row);
        options.Children.Add(Rule());
        foreach(var choice in styles){
            var s=choice;
            var g=G(-1,78,26);g.Height=40;g.Margin=new Thickness(11,0,9,0);
            Put(g,T(s.Name,15,white,s.Name==styleName),0);
            var swatches=H();
            foreach(var color in new[]{s.Metal,s.Working,s.Ready,s.Failed})
                swatches.Children.Add(new Border{Width=11,Height=11,Margin=new Thickness(3,0,3,0),Background=B(color),CornerRadius=new CornerRadius(s.Ornate?2:6)});
            Put(g,swatches,1);
            if(styleName==s.Name)Put(g,Icon("M2,9 L7,14 16,4",skin.Metal,2),2);
            var b=Click(g,s.Name+(styleName==s.Name?", selected":""),()=>{styleName=s.Name;skin=s;StyleChanged();});
            b.Tag="style"+s.Name;buttons["style"+s.Name]=b;options.Children.Add(b);
        }
        options.Children.Add(Rule());
        Flag("Smaller rows",smallRows,()=>{smallRows=!smallRows;StyleChanged();});
        Flag("Larger text",largerText,()=>{largerText=!largerText;StyleChanged();});
        Flag("Thicker progress bars",largeBars,()=>{largeBars=!largeBars;StyleChanged();});
        if(styleError!=""){var error=Wrap(styleError,12.5,red,2);error.Margin=new Thickness(8);options.Children.Add(error);}
        Choice("Done",Back,"M2,9 L7,14 16,4");
    }
}
}
