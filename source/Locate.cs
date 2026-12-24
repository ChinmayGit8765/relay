using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace Relay {
internal class Found {
    public Target Target;
    public string How="";
    public List<Target> Choices=new List<Target>();
}
// Finds the terminal tab and pane that hold one Claude process. Runs on a worker thread.
//   mark    add invisible characters to that console's title, see which tab shows them, put the title back
//   screen  compare the text on that console with each pane (renamed tabs, split panes)
internal static class Locate {
    [DllImport("kernel32.dll")]static extern bool AttachConsole(int pid);
    [DllImport("kernel32.dll")]static extern bool FreeConsole();
    [DllImport("kernel32.dll")]static extern bool SetConsoleCtrlHandler(IntPtr handler,bool add);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern int GetConsoleTitle(StringBuilder s,int max);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool SetConsoleTitle(string s);
    [DllImport("kernel32.dll")]static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateFile(string name,uint access,uint share,IntPtr sec,uint mode,uint flags,IntPtr t);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [StructLayout(LayoutKind.Sequential)]struct Info{public short Width,Height,X,Y,Attr,Left,Top,Right,Bottom,MaxW,MaxH;}
    [DllImport("kernel32.dll")]static extern bool GetConsoleScreenBufferInfo(IntPtr h,out Info i);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool ReadConsoleOutputCharacter(IntPtr h,StringBuilder s,uint n,int at,out uint read);

    static readonly object gate=new object();
    // Each attachment lasts about one millisecond. Ctrl+C in that terminal must not stop Relay.
    static bool Console(int pid,string start,Action work){
        lock(gate){
            if(pid<=0||!Reader.Live(pid,start))return false;
            SetConsoleCtrlHandler(IntPtr.Zero,true);
            try{
                if(!AttachConsole(pid))return false;
                try{SetConsoleCtrlHandler(IntPtr.Zero,true);work();return true;}finally{FreeConsole();}
            }finally{SetConsoleCtrlHandler(IntPtr.Zero,false);}
        }
    }
    static string TitleNow(){var b=new StringBuilder(2048);GetConsoleTitle(b,b.Capacity);return b.ToString();}
    internal static string Title(int pid,string start,out IntPtr owner){
        string title="";IntPtr found=IntPtr.Zero;
        Console(pid,start,()=>{
            title=TitleNow();
            var h=GetConsoleWindow();var root=GetAncestor(h,3);
            found=IsWindowVisible(root)?root:IsWindowVisible(h)?h:IntPtr.Zero;
        });
        owner=found;return title;
    }

    // Claude animates a status glyph in front of the topic. Glyph sets change between versions, so drop any of them.
    internal static string Normalize(string s){
        s=Reader.Clean(s);
        string bare=Regex.Replace(s,@"^[^\p{L}\p{N}]+","");
        return bare.Length==0?s:bare;
    }
    internal static Target ByTitle(List<Target> all,string title){
        string key=Normalize(title);
        if(key.Length<2)return null;
        var same=all.Where(t=>Normalize(t.Title)==key).ToList();
        return same.Count==1?same[0]:null;
    }

    // One trip at a time. Two searches in one window would each read the tab that the other one opened.
    internal static readonly object Trip=new object();
    internal static Found Find(Session x,string pinned,Func<bool> stop){
        if(!Monitor.TryEnter(Trip,4000))return new Found();
        try{return stop()?new Found():Search(x,pinned,stop);}finally{Monitor.Exit(Trip);}
    }
    static Found Search(Session x,string pinned,Func<bool> stop){
        var result=new Found();
        IntPtr owner;string title=Title(x.Pid,x.Start,out owner);
        var home=owner==IntPtr.Zero?null:Switch.Describe(owner,"Terminal");
        if(home==null){
            var windows=Switch.Windows("Terminal");
            // No owner window: another terminal app, an elevated one, or a session with no process id.
            result.Choices=Switch.Tabs(windows);
            result.Target=result.Choices.FirstOrDefault(t=>t.Key==pinned);result.How="remembered";
            if(result.Target==null&&(x.Claude||title!="")){result.Target=ByTitle(result.Choices,title==""?x.Name:title);result.How="title";}
            return result;
        }
        Switch.Raise(home); // the right window comes forward at once, the tab follows
        var only=new List<Target>{home};
        var tabs=Switch.Tabs(only);
        if(!home.App.StartsWith("WindowsTerminal",StringComparison.OrdinalIgnoreCase)){
            // A plain console window holds one session. An editor window can hold several terminals.
            home.Proven=new[]{"conhost","openconsole","powershell","pwsh","cmd"}.Contains(home.App.ToLowerInvariant());
            result.Choices=tabs;result.Target=home;result.How="window";return result;
        }
        // A window that just came back can show no tabs for a moment.
        if(tabs[0].Tab==null)Switch.Wait(()=>(tabs=Switch.Tabs(only))[0].Tab!=null,400);
        result.Choices=tabs;
        if(tabs[0].Tab==null){home.Pane=PaneOf(x,home.Handle);home.Proven=home.Pane>=0;result.Target=home;result.How="window";return result;}
        if(tabs.Count==1&&Panes(home.Handle).Count==1){tabs[0].Proven=true;result.Target=tabs[0];result.How="only tab";return result;}
        var known=tabs.FirstOrDefault(t=>t.Key==pinned);
        // A remembered tab is a first guess, not a proof. A wrong choice must not last.
        if(known!=null){result.Target=Compare(x,home,new List<Target>{known},stop);result.How="remembered";}
        if(result.Target==null&&!stop()){result.Target=Mark(x,home,stop);result.How="mark";}
        if(result.Target==null&&!stop()){result.Target=Compare(x,home,tabs,stop);result.How="screen";}
        if(result.Target==null&&known!=null){result.Target=known;result.How="remembered";}
        if(result.Target==null)result.Choices=Switch.Tabs(Switch.Windows("Terminal"));
        return result;
    }

    internal static Target Mark(Session x,Target home,Func<bool> stop){
        string mark=new string(Guid.NewGuid().ToByteArray().Take(10).Select(n=>n%2==0?'\u2063':'\u2064').ToArray());
        string original=null;Target hit=null;
        var clock=Stopwatch.StartNew();
        try{
            while(hit==null&&!stop()&&clock.ElapsedMilliseconds<600){
                // A busy session writes its title again and again, so set the mark again and again.
                if(!Console(x.Pid,x.Start,()=>{
                    string now=TitleNow();
                    if(!now.Contains(mark)){original=now;SetConsoleTitle(now+mark);}
                }))return null;
                Thread.Sleep(15);
                hit=Switch.RawTabs(home).FirstOrDefault(t=>t.Title.Contains(mark));
            }
        }finally{
            Console(x.Pid,x.Start,()=>{if(original!=null&&TitleNow().Contains(mark))SetConsoleTitle(original);});
        }
        if(hit!=null){hit.Title=Reader.Clean(hit.Title);hit.Proven=true;}
        return hit;
    }

    internal static List<AutomationElement> Panes(IntPtr window){
        return AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ClassNameProperty,"TermControl")).Cast<AutomationElement>().ToList();
    }
    // Screen text stays in memory for this comparison only.
    // Overlapping pieces of eight letters. Line breaks do not matter: after a split, the terminal and the
    // console wrap the same text at different columns.
    internal static HashSet<string> Pieces(string text){
        string bare=Regex.Replace(text,@"[^\p{L}\p{N}]+","");
        var set=new HashSet<string>();
        for(int i=0;i+8<=bare.Length;i++)set.Add(bare.Substring(i,8));
        return set;
    }
    static HashSet<string> Screen(Session x){
        var text=new StringBuilder();
        Console(x.Pid,x.Start,()=>{
            IntPtr h=CreateFile("CONOUT$",0xC0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
            if(h==new IntPtr(-1))return;
            try{
                Info i;if(!GetConsoleScreenBufferInfo(h,out i))return;
                for(int y=i.Top;y<=i.Bottom;y++){
                    var line=new StringBuilder(i.Width+1);uint read;
                    ReadConsoleOutputCharacter(h,line,(uint)i.Width,y<<16,out read);
                    text.Append(line.ToString()).Append('\n');
                }
            }finally{CloseHandle(h);}
        });
        return Pieces(text.ToString());
    }
    internal static int Score(ICollection<string> mine,ICollection<string> pane){
        return mine.Count<30?0:100*mine.Count(pane.Contains)/mine.Count;
    }
    // A clear winner or nothing: at least 60 percent equal and 20 points ahead of the next pane.
    internal static int Winner(List<int> scores){
        if(scores.Count==0)return -1;
        int best=scores.Max(),at=scores.IndexOf(best);
        int second=scores.Where((s,i)=>i!=at).DefaultIfEmpty(0).Max();
        return best>=60&&best-second>=20?at:-1;
    }
    static string Text(AutomationElement pane){
        try{
            object p;
            return pane.TryGetCurrentPattern(TextPattern.Pattern,out p)?String.Join("\n",((TextPattern)p).GetVisibleRanges().Select(r=>r.GetText(-1))):"";
        }catch{return "";}
    }
    // Scores each pane of the selected tab. A pane has no text for a moment after its tab opens, so wait for it.
    static List<int> Scores(Session x,IntPtr window){
        var clock=Stopwatch.StartNew();
        while(true){
            var mine=Screen(x);var text=Panes(window).Select(p=>Pieces(Text(p))).ToList();
            if((text.Count>0&&text.All(t=>t.Count>0))||clock.ElapsedMilliseconds>500)return text.Select(t=>Score(mine,t)).ToList();
            Thread.Sleep(40);
        }
    }
    internal static int PaneOf(Session x,IntPtr window){return Winner(Scores(x,window));}
    static Target Compare(Session x,Target home,List<Target> tabs,Func<bool> stop){
        var panes=new List<Target>();var scores=new List<int>();
        var before=Switch.RawTabs(home).FirstOrDefault(Switch.Selected);
        foreach(var tab in tabs){
            if(stop())break;
            // A pane exists for UI Automation only while its tab is selected.
            if(!Switch.Selected(tab)){if(!Switch.SelectTab(tab))continue;Thread.Sleep(60);}
            var found=Scores(x,home.Handle);
            for(int i=0;i<found.Count;i++)
                panes.Add(new Target{Handle=tab.Handle,Pid=tab.Pid,App=tab.App,Title=tab.Title,Tab=tab.Tab,Rid=tab.Rid,Pane=found.Count>1?i:-1,Proven=true});
            scores.AddRange(found);
            Dock.Trace("scores tab "+tabs.IndexOf(tab)+": "+String.Join(",",found));
        }
        int win=stop()?-1:Winner(scores);
        if(win>=0){Switch.SelectTab(panes[win]);return panes[win];}
        if(before!=null)Switch.SelectTab(before);
        return null;
    }
}
}