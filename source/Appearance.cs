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
    internal const string Windows="System"; // the choice that follows Windows. No theme can have this name.
    public string Name{get;set;} public string Background{get;set;} public string Panel{get;set;}
    public string Border{get;set;} public string Metal{get;set;} public string Text{get;set;} public string Muted{get;set;}
    public string Waiting{get;set;} public string Working{get;set;} public string Ready{get;set;} public string Failed{get;set;}
    public string Heading{get;set;}
    internal static Skin Default(){return new Skin{Name="Dark",Background="#242424",Panel="#333333",Border="#454545",Metal="#60CDFF",
        Text="#FFFFFF",Muted="#C5C5C5",Waiting="#FFC83D",Working="#60CDFF",Ready="#6CCB5F",Failed="#FF99A4",Heading="Segoe UI Variable Display"};}
    internal static Skin[] Parse(string json){
        var list=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=8}.Deserialize<Skin[]>(json);
        if(list==null||list.Length<1||list.Length>12)throw new FormatException();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var theme in list){
            if(theme==null||!Regex.IsMatch(theme.Name??"",@"^[\p{L}\p{N}][\p{L}\p{N} \-]{0,21}$")||theme.Name.Equals(Windows,StringComparison.OrdinalIgnoreCase)||!names.Add(theme.Name)||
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
    string styleName=Skin.Windows,styleError="";
    bool styling,sizing,smallRows,largeBars,largerText;
    internal static readonly int[] Sizes={80,90,100,110,125,150};
    static int scale=100; // percent of the normal size, for all of Relay
    DateTime loadedStyle;
    void LoadAppearance(){
        try{var p=File.ReadAllLines(styleFile);
            if(p.Length>=4){int n;styleName=p[0];smallRows=p[1]=="True";largeBars=p[2]=="True";largerText=p[3]=="True";
                if(p.Length>4&&Int32.TryParse(p[4],out n)&&Sizes.Contains(n))scale=n;}
        }catch{}
        ReadStyles(true);
    }
    // The two themes are inside the program. A themes.json next to it replaces them.
    static Skin[] BuiltIn(){
        try{using(var s=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("themes.json"))
            using(var r=new StreamReader(s))return Skin.Parse(r.ReadToEnd());}catch{return new[]{Skin.Default()};}
    }
    static bool LightApps(){
        try{return !0.Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1));}catch{return true;}
    }
    // An unknown name, for example from an older Relay, follows Windows.
    internal static Skin Choose(Skin[] all,string name,bool light){
        return all.FirstOrDefault(x=>x.Name==name)??all.FirstOrDefault(x=>x.Name==(light?"Light":"Dark"))??all[0];
    }
    bool Wear(){
        var next=Choose(styles,styleName,LightApps());if(next.Name!=styleName)styleName=Skin.Windows;
        if(next==skin)return false;
        skin=next;colors.Clear();return true;
    }
    bool ReadStyles(bool force){
        DateTime stamp;try{stamp=File.Exists(themesPath)?File.GetLastWriteTimeUtc(themesPath):DateTime.MinValue;}catch{return false;}
        if(!force&&stamp==loadedStyle)return Wear();
        loadedStyle=stamp; // a broken file is read once, then again only after a change
        try{
            if(stamp!=DateTime.MinValue&&new FileInfo(themesPath).Length>65536)throw new FormatException();
            styles=stamp==DateTime.MinValue?BuiltIn():Skin.Parse(File.ReadAllText(themesPath));styleError="";
        }catch{styleError="themes.json has an error. The last good themes stay.";if(styles.Length<2)styles=BuiltIn();}
        Wear();return true;
    }
    // One step larger, one step smaller, or 0 for the normal size.
    void Resize(int step){
        if(page&&!sizing)return; // other pages can hold text that you type
        int at=Array.IndexOf(Sizes,scale),next=step==0?100:Sizes[Math.Max(0,Math.Min(Sizes.Length-1,at+step))];
        if(next==scale)return;
        scale=next;SaveLook();var f=Keyboard.FocusedElement as FrameworkElement;string tag=f==null?null:f.Tag as string;
        if(page){MenuPage();if(tag!=null)Refocus(tag);}else Render(true);
    }
    void SizeRow(){
        var g=G(32,-1,36,52,36);g.Height=40;g.Margin=new Thickness(10,0,6,0);
        Put(g,Icon("M3,7 V3 H7 M3,3 L8,8 M15,11 V15 H11 M15,15 L10,10",muted),0);Put(g,T("Size",14,white),1);
        var n=T(scale+"%",13,muted);n.HorizontalAlignment=HorizontalAlignment.Center;Put(g,n,3);
        foreach(int way in new[]{-1,1}){
            int step=way;bool can=step<0?scale>Sizes[0]:scale<Sizes[Sizes.Length-1];
            var b=Small(step<0?"M4,9 H14":"M4,9 H14 M9,4 V14",(step<0?"Smaller":"Larger")+", now "+scale+" percent",()=>Resize(step));
            b.Height=b.Width=34;b.Opacity=can?1:.35;b.Tag="size"+step;buttons["size"+step]=b;Put(g,b,step<0?2:4);
        }
        options.Children.Add(g);
    }
    void SaveLook(){
        if(!preview)try{Directory.CreateDirectory(folder);Store(styleFile,new[]{styleName,smallRows.ToString(),largeBars.ToString(),largerText.ToString(),scale.ToString()});}
        catch{styleError="Unable to save appearance.";}
    }
    void StyleChanged(){
        SaveLook();
        double at=pageScroll==null?0:pageScroll.VerticalOffset;var f=Keyboard.FocusedElement as FrameworkElement;string tag=f==null?null:f.Tag as string;
        Appearance();pageScroll.ScrollToVerticalOffset(at);if(tag!=null)Refocus(tag);
    }
    void Appearance(){
        Page("Appearance");styling=true;parent=MenuPage;
        var sample=new Session{Id="example",Name="Preview  ·  Import orders",Host="Codex",Folder="Demo",State=Phase.Busy,
            Since=DateTime.UtcNow.AddMinutes(-7),Plan=new Steps(5,8,"Sample")};
        var row=Row(sample,1,true);options.Children.Add(row);
        options.Children.Add(Rule());
        foreach(string name in new[]{Skin.Windows}.Concat(styles.Select(x=>x.Name))){
            string pick=name;bool on=pick==styleName;string label=pick==Skin.Windows?"Same as Windows":pick;
            var g=G(32,-1);g.Height=38;g.Margin=new Thickness(8,0,8,0);
            if(on)Put(g,Icon("M2,9 L7,14 16,4",skin.Metal,1.8,18),0);
            Put(g,T(label,14,white),1);
            var b=Click(g,label+(on?", selected":""),()=>{styleName=pick;Wear();StyleChanged();});
            b.Tag="style"+pick;buttons["style"+pick]=b;options.Children.Add(b);
        }
        options.Children.Add(Rule());
        Flag("Smaller rows",smallRows,()=>{smallRows=!smallRows;StyleChanged();});
        Flag("Larger text",largerText,()=>{largerText=!largerText;StyleChanged();});
        Flag("Thicker progress bars",largeBars,()=>{largeBars=!largeBars;StyleChanged();});
        if(styleError!=""){var error=Wrap(styleError,12.5,red,2);error.Margin=new Thickness(8);options.Children.Add(error);}
    }
}
}
