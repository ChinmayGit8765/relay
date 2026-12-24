using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Text.RegularExpressions;

namespace Relay {
internal class Target {
    public IntPtr Handle;
    public int Pid, Pane=-1;
    public string Title, App, Rid="";
    public AutomationElement Tab;
    // Proven: a check tied this place to the session. Chosen: the person picked it. Only these mark a reply as read.
    public bool Proven, Chosen;
    // The UI Automation id belongs to the tab itself. It survives a new title and a new position.
    public string Key{get{return Handle+"/"+(Tab==null?"window":Rid);}}
}
// Lists windows and tabs, and moves the person to one. Reports success only after it looks.
internal static class Switch {
    [DllImport("user32.dll")]internal static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")]internal static extern bool UnregisterHotKey(IntPtr h,int id);
    delegate bool EnumProc(IntPtr h,IntPtr lp);
    [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc p,IntPtr arg);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int mode);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int max);
    [StructLayout(LayoutKind.Sequential)]struct LastInput{public uint Size,Tick;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput i);

    internal static string FrontTitle(){
        var b=new StringBuilder(512);GetWindowText(GetForegroundWindow(),b,b.Capacity);return b.ToString();
    }
    internal static DateTime InputTime(){
        var i=new LastInput{Size=8};
        return GetLastInputInfo(ref i)?DateTime.UtcNow.AddMilliseconds(-(double)unchecked((uint)Environment.TickCount-i.Tick)):DateTime.MinValue;
    }
    static readonly string[] terminals={"windowsterminal","windowsterminalpreview","openconsole","conhost","wezterm-gui","alacritty","mintty","powershell","pwsh","cmd","warp","tabby","code","cursor","conemu64","wezterm","ghostty"};
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int max);
    static string Kind(IntPtr h){var b=new StringBuilder(256);GetClassName(h,b,b.Capacity);return b.ToString();}
    // Each visible window with a title: its process, its class and its title.
    internal static void EachWindow(Action<int,string,string> see){
        EnumWindows(delegate(IntPtr h,IntPtr p){
            var b=new StringBuilder(512);
            if(!IsWindowVisible(h)||GetWindowText(h,b,b.Capacity)==0)return true;
            int pid;GetWindowThreadProcessId(h,out pid);see(pid,Kind(h),b.ToString());return true;
        },IntPtr.Zero);
    }
    internal static Target Describe(IntPtr h,string group){
        if(!IsWindowVisible(h))return null;
        try{
            var b=new StringBuilder(512);
            if(GetWindowText(h,b,b.Capacity)==0)return null;
            int pid;GetWindowThreadProcessId(h,out pid);
            string app;using(var proc=Process.GetProcessById(pid))app=proc.ProcessName;
            return (group=="Terminal"?terminals.Contains(app.ToLowerInvariant()):Apps.App(app,Kind(h),b.ToString())==group)?new Target{Title=Reader.Clean(b.ToString()),App=app,Handle=h,Pid=pid}:null;
        }catch{return null;}
    }
    internal static List<Target> Windows(string group){
        var targets=new List<Target>();
        EnumWindows(delegate(IntPtr h,IntPtr p){var t=Describe(h,group);if(t!=null)targets.Add(t);return true;},IntPtr.Zero);
        return targets;
    }
    // UI Automation is called on a worker thread only.
    internal static List<Target> RawTabs(Target w){
        var list=new List<Target>();
        if(!w.App.StartsWith("WindowsTerminal",StringComparison.OrdinalIgnoreCase))return list;
        try{
            foreach(AutomationElement tab in AutomationElement.FromHandle(w.Handle).FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)))
                list.Add(new Target{Handle=w.Handle,Pid=w.Pid,App=w.App,Tab=tab,Title=tab.Current.Name??"",Rid=String.Join(".",tab.GetRuntimeId())});
        }catch{}
        return list;
    }
    internal static List<Target> Tabs(List<Target> windows){
        var choices=new List<Target>();
        foreach(var w in windows){
            var tabs=RawTabs(w);
            foreach(var t in tabs){t.Title=Reader.Clean(t.Title);if(t.Title=="")t.Title="Untitled tab";}
            if(tabs.Count==0)choices.Add(w);else choices.AddRange(tabs);
        }
        return choices;
    }
    internal static bool Selected(Target t){
        try{return ((SelectionItemPattern)t.Tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected;}catch{return false;}
    }
    internal static bool SelectTab(Target t) {
        if(t.Tab==null)return true;
        // Selecting the tab that is already open moves keyboard focus to the tab strip.
        if(Selected(t))return true;
        try{((SelectionItemPattern)t.Tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();}catch{return false;}
        return Wait(()=>Selected(t),300);
    }
    internal static bool Wait(Func<bool> done,int ms){
        var clock=Stopwatch.StartNew();
        while(!done()){if(clock.ElapsedMilliseconds>ms)return false;Thread.Sleep(15);}
        return true;
    }
    internal static bool Raise(Target t){
        int pid;GetWindowThreadProcessId(t.Handle,out pid);
        if(pid!=t.Pid||!IsWindowVisible(t.Handle))return false;
        if(IsIconic(t.Handle))ShowWindowAsync(t.Handle,9);
        SetForegroundWindow(t.Handle);
        return true;
    }
    internal enum Arrival { Here, WindowOnly, Refused, Closed }
    // SetForegroundWindow returns "allowed", not "done". Look at the result before saying so.
    internal static bool FrontIs(string group){return Describe(GetForegroundWindow(),group)!=null;}
    internal static Arrival Go(Target t,Session x,Func<bool> stop){
        if(!Monitor.TryEnter(Locate.Trip,3000))return Arrival.WindowOnly;
        try{return stop()?Arrival.Refused:Travel(t,x);}finally{Monitor.Exit(Locate.Trip);}
    }
    static Arrival Travel(Target t,Session x){
        if(!Raise(t))return Arrival.Closed;
        if(!SelectTab(t))return Arrival.WindowOnly;
        if(!Wait(()=>GetForegroundWindow()==t.Handle,700)){
            SetForegroundWindow(t.Handle);
            if(!Wait(()=>GetForegroundWindow()==t.Handle,300))return Arrival.Refused;
        }
        if(t.Tab==null&&t.Pane<0){t.Proven|=t.Chosen;return Arrival.Here;}
        return FocusPane(t,x)?Arrival.Here:Arrival.WindowOnly;
    }
    // Typing must reach the session at once, so a pane of the tab must hold keyboard focus.
    static bool FocusPane(Target t,Session x){
        try{
            Func<List<bool>> focus=()=>Locate.Panes(t.Handle).Select(p=>p.Current.HasKeyboardFocus).ToList();
            var panes=Locate.Panes(t.Handle);
            // In a split tab the pane with focus can be the other session, so check which one is ours.
            bool ask=panes.Count>1&&t.Pane<0&&!t.Proven&&x!=null&&x.Pid>0;
            int at=t.Pane>=0?t.Pane:ask?Locate.PaneOf(x,t.Handle):-1;
            if(ask)t.Proven=at>=0;else t.Proven|=t.Chosen;
            if(at<0){
                if(Wait(()=>focus().Contains(true),250))return true;
                panes=Locate.Panes(t.Handle);
                at=panes.Count==1?0:x!=null&&x.Pid>0?Locate.PaneOf(x,t.Handle):-1;
            }
            if(at<0||at>=panes.Count)return false;
            panes[at].SetFocus();
            return Wait(()=>{var f=focus();return at<f.Count&&f[at];},400);
        }catch{return false;}
    }
    internal static bool Launch(string url){
        try{
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true,ErrorDialog=false});return true;
        }catch{return false;}
    }
    internal static string ThreadLink(string id){
        Guid valid;
        if(!Guid.TryParseExact(id,"D",out valid))throw new ArgumentException("Invalid thread");
        return "codex://threads/"+valid;
    }
    // Opens a closed Claude session again. The ";" of a folder name would start a second command in Windows Terminal.
    internal static string ResumeLine(string folder,string id,string claude){
        Guid valid;
        if(!Guid.TryParseExact(id,"D",out valid)||folder.IndexOf('"')>=0)throw new ArgumentException("Invalid session");
        return "-d \""+(folder.EndsWith("\\")?folder+".":folder).Replace(";","\\;")+"\" \""+claude+"\" --resume "+valid;
    }
    internal static bool Resume(string folder,string id){
        try{
            if(!Directory.Exists(folder))return false;
            string claude=(Environment.GetEnvironmentVariable("PATH")??"").Split(';').Where(p=>p.Trim()!=""&&p.IndexOfAny(Path.GetInvalidPathChars())<0)
                .Select(p=>Path.Combine(p.Trim(),"claude.exe")).FirstOrDefault(File.Exists)??"claude";
            Process.Start(new ProcessStartInfo("wt.exe",ResumeLine(folder,id,claude)){UseShellExecute=true,ErrorDialog=false});return true;
        }catch{return false;}
    }
    internal static string Brief(bool tickets,string folder,bool claude,string ticket=""){
        string brief=tickets?(ticket==""?"":"The ticket is "+ticket+". ")+
            "Draft an update for an existing ticket only. Identify its tracker from the issue link or project context. If no issue is linked, ask for the link. Never create a ticket. Use the appropriate connected tracker to read its acceptance criteria. Check this work against the actual diff, PR, build and UAT evidence available. Separate verified results from gaps. Write a short, paste-ready comment with a link to evidence and the next action. If the issue key or scope is ambiguous, ask me first. Do not post, edit or transition anything until I approve the specific update.":
            "Test this work. Confirm the build, what must be true when it works, and a safe place to test. If one is missing, ask me first. Choose the check that fits and say why: a regression run, a walk through the app in a browser, a check against the acceptance criteria, or an independent review of the change. Use made-up data and a local or staging copy only. Cover the main path and one path that must fail. Look at results, not only at clicks. Return expected and actual, the build, where the evidence is, and pass, fail or blocked for each point. Do not change production, publish results or change the product to make a test pass.";
        var url=(claude?"claude://code/new?q=":"codex://new?prompt=")+Uri.EscapeDataString(brief);
        if(!String.IsNullOrWhiteSpace(folder)&&Regex.IsMatch(folder,@"^[a-zA-Z]:\\")&&Directory.Exists(folder))
            url+=(claude?"&folder=":"&path=")+Uri.EscapeDataString(folder);
        return url;
    }
}
}
