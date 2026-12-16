using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

// The real desktop test. Real Relay.exe, real Windows Terminal, real mouse and keys, stand-in sessions.
// How it knows the truth: each stand-in prints its own id on its screen. After a click, the pane that has
// keyboard focus in the foreground window must show the id of the row that was clicked.
static partial class Lab {
    [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out P p);
    [DllImport("user32.dll")]static extern void mouse_event(uint f,int x,int y,uint d,IntPtr e);
    [DllImport("user32.dll")]static extern void keybd_event(byte k,byte s,uint f,IntPtr e);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int mode);
    [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
    struct P{public int X,Y;}
    class Sess{public string Name,File,Topic,Mode,Place,Id,Status="waiting";public int Pid;public IntPtr Window;public DateTime Since;public string Start;}
    static readonly List<string> log=new List<string>();
    static string box,fake;static int failed,passed;static bool old;
    static readonly List<Sess> all=new List<Sess>();
    static Process relay;static AutomationElement widget;

    static void Say(string s){log.Add(s);}
    static void Case(string id,string claim,bool ok,string facts){if(ok)passed++;else failed++;Say((ok?"PASS ":"FAIL ")+id+"  "+claim+(facts==""?"":"  ["+facts+"]"));string n;if(!old&&notes.TryGetValue(id,out n))Say("         "+n);}
    // What changed for each case. Printed next to the result of the new build.
    static readonly Dictionary<string,string> notes=new Dictionary<string,string>{
        {"L01","FIXED: an invisible mark in the title proves the tab. Two equal names no longer matter."},
        {"L02","GUARD: the received build passed this one."},
        {"L03","FIXED: the text on the screen finds a tab whose title the person changed."},
        {"L04","GUARD: the received build passed this one."},
        {"L05","FIXED: each half of a split tab is compared and gets keyboard focus."},
        {"L06","FIXED: same as L05, in the other direction."},
        {"L07","GUARD: the received build passed this one."},
        {"L08","FIXED: the tab is known by its own id, not by a title that moves. An open tab is not selected again."},
        {"L09","FIXED: the tab that the screen check found is remembered."},
        {"L10","GUARD: the mark is removed again."},
        {"L11","FIXED: the tab id does not change when its position changes."},
        {"L12","FIXED: rows keep their place while the pointer is on the list."},
        {"L13","NEW: Ctrl+Alt+N. The received build has no such key."},
        {"L14","GUARD: not run on the received build."},
        {"L15","FIXED: no animation at rest. Measured on the real sessions: 3.6 percent before, 0.3 after."},
        {"L17","GUARD: not run on the received build."},
        {"L18","FIXED after review: one search at a time, and a newer click stops an older one."},
        {"L19","FIXED after review: a choice made by hand is checked on each click."},
        {"L20","GUARD: not run on the received build."},
        {"L21","FIXED after review: read replies are saved."}};
    static long Ms(DateTime t){return (long)(t-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;}
    static bool Wait(Func<bool> f,int ms){var c=Stopwatch.StartNew();while(true){try{if(f())return true;}catch{}if(c.ElapsedMilliseconds>ms)return false;Thread.Sleep(25);}}
    static List<IntPtr> Terminals(){
        return AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ClassNameProperty,"CASCADIA_HOSTING_WINDOW_CLASS")).Cast<AutomationElement>().Select(e=>new IntPtr(e.Current.NativeWindowHandle)).ToList();
    }
    static string Cmd(Sess s){return "\""+fake+"\" \""+s.Topic+"\" "+s.Mode+" \""+Path.Combine(box,s.File+".stop")+"\" \""+Path.Combine(box,s.File+".pid")+"\"";}
    static Sess Add(string file,string topic,string mode,string place){
        var s=new Sess{File=file,Topic=topic,Name=topic,Mode=mode,Place=place,Id=Guid.NewGuid().ToString(),Since=DateTime.UtcNow.AddMinutes(-30+all.Count)};all.Add(s);return s;
    }
    static void Launch(string args,params Sess[] list){
        var before=Terminals();
        Process.Start(new ProcessStartInfo("wt.exe",args){UseShellExecute=true});
        if(!Wait(()=>list.All(s=>File.Exists(Path.Combine(box,s.File+".pid"))),20000))throw new Exception("stand-ins did not start");
        IntPtr w=IntPtr.Zero;Wait(()=>(w=Terminals().Except(before).FirstOrDefault())!=IntPtr.Zero,5000);
        Thread.Sleep(500);
        foreach(var s in list){
            s.Pid=int.Parse(File.ReadAllText(Path.Combine(box,s.File+".pid")));s.Window=w;
            s.Start=Process.GetProcessById(s.Pid).StartTime.ToUniversalTime().ToFileTimeUtc().ToString();Write(s);
        }
    }
    static void Write(Sess s){
        File.WriteAllText(Path.Combine(box,"claude","sessions",s.Pid+".json"),"{\"pid\":"+s.Pid+",\"sessionId\":\""+s.Id+"\",\"cwd\":\"C:\\\\lab\\\\"+s.Place+"\",\"startedAt\":"+Ms(s.Since.AddHours(-1))+
            ",\"procStart\":\""+s.Start+"\",\"kind\":\"interactive\",\"name\":\""+s.Name+"\",\"status\":\""+s.Status+"\",\"statusUpdatedAt\":"+Ms(s.Since)+"}");
    }
    static void End(Sess s){File.WriteAllText(Path.Combine(box,s.File+".stop"),"");Wait(()=>{Process.GetProcessById(s.Pid);return false;},10);try{File.Delete(Path.Combine(box,"claude","sessions",s.Pid+".json"));}catch{}all.Remove(s);}

    // ---- look at the screen ----
    static List<AutomationElement> Buttons(){return widget.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)).Cast<AutomationElement>().ToList();}
    static List<AutomationElement> Rows(){
        // Row names start with a topic. The summary button does not.
        return Buttons().Where(b=>all.Any(s=>b.Current.Name.StartsWith(s.Name))).ToList();
    }
    static string FocusedText(IntPtr window){
        foreach(AutomationElement p in AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ClassNameProperty,"TermControl")))
            if(p.Current.HasKeyboardFocus)return ((TextPattern)p.GetCurrentPattern(TextPattern.Pattern)).DocumentRange.GetText(4000);
        return "";
    }
    static bool At(Sess s){return GetForegroundWindow()==s.Window&&FocusedText(s.Window).Contains(" of "+s.File+".pid ");}
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
    static string Front(IntPtr h){int p;GetWindowThreadProcessId(h,out p);try{return Process.GetProcessById(p).ProcessName+(p==relay.Id?" (the widget)":"");}catch{return "nothing";}}
    static string Where(){
        var f=GetForegroundWindow();var w=all.FirstOrDefault(s=>s.Window==f);if(w==null)return "in front: "+Front(f);
        string t=FocusedText(f);var hit=all.FirstOrDefault(s=>t.Contains(" of "+s.File+".pid "));return hit==null?"unknown pane":"landed on "+hit.File;
    }
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(P p);
    // A click may only go to the Relay that this lab started. Anything else belongs to the person at this PC.
    static void Tap(uint press,uint release){
        P at;GetCursorPos(out at);int pid;GetWindowThreadProcessId(WindowFromPoint(at),out pid);
        if(pid!=relay.Id)throw new Exception("the pointer is not over Relay, so the lab did not click. Pointer "+at.X+","+at.Y+" is over "+Front(WindowFromPoint(at))+", Relay is at "+widget.Current.BoundingRectangle);
        mouse_event(press,0,0,0,IntPtr.Zero);Thread.Sleep(30);mouse_event(release,0,0,0,IntPtr.Zero);
    }
    static void Click(AutomationElement e){
        var r=e.Current.BoundingRectangle;if(r.IsEmpty)throw new Exception("that row was drawn again");SetCursorPos((int)(r.Left+r.Width*.45),(int)(r.Top+r.Height/2));Thread.Sleep(60);
        Tap(2,4);
    }
    static void Away(){var r=widget.Current.BoundingRectangle;SetCursorPos((int)r.Left-60,(int)r.Top+10);Thread.Sleep(150);}
    static void Esc(){ // leave a picker page: the first button on a page is its close button
        var b=Buttons().FirstOrDefault(x=>x.Current.Name=="Back");if(b!=null)((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(250);
    }
    static bool Press(string name){
        AutomationElement b=null;if(!Wait(()=>(b=Buttons().FirstOrDefault(x=>x.Current.Name.Contains(name)))!=null,3000))return false;
        ((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(250);return true;
    }
    static int Index(Sess s){return all.OrderBy(x=>x.Since).ToList().IndexOf(s);}
    // All sessions wait, so the row order is the age order in both builds.
    static bool Visit(Sess s,out long ms,out string facts){
        Esc();Wait(()=>Rows().Count==all.Count,6000);
        var rows=Rows();ms=0;if(rows.Count!=all.Count){facts="rows "+rows.Count+" of "+all.Count;return false;}
        var c=Stopwatch.StartNew();Click(rows[Index(s)]);bool ok=Wait(()=>At(s),5000);ms=c.ElapsedMilliseconds;
        bool page=Buttons().Any(b=>b.Current.Name=="Back");
        facts=ok?ms+" ms":page?"Relay asked the person to choose, "+Where():Where();return ok;
    }
    static void Keys(params byte[] keys){foreach(var k in keys)keybd_event(k,0,0,IntPtr.Zero);foreach(var k in keys.Reverse())keybd_event(k,0,2,IntPtr.Zero);}

    static int Main(string[] a){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        string exe=a[0];fake=a[1];box=a[2];old=a[4].EndsWith("old");
        if(Directory.Exists(box))Directory.Delete(box,true);
        Directory.CreateDirectory(Path.Combine(box,"claude","sessions"));Directory.CreateDirectory(Path.Combine(box,"codex","sessions"));
        P mouse;GetCursorPos(out mouse);var front=GetForegroundWindow();
        try{if(a[4].StartsWith("ui"))RunUi(exe);else Run(exe);}catch(Exception e){failed++;Say("FAIL lab stopped: "+e);}
        finally{
            foreach(var s in all.ToList())File.WriteAllText(Path.Combine(box,s.File+".stop"),"");
            if(relay!=null&&!relay.HasExited){relay.Kill();relay.WaitForExit(3000);}
            SetCursorPos(mouse.X,mouse.Y);SetForegroundWindow(front);
            Say("");Say(passed+" passed, "+failed+" failed");File.WriteAllLines(a[3],log,new UTF8Encoding(false));
        }
        return failed==0?0:1;
    }
    static void Run(string exe){
        var one=Add("one","Same topic","idle","web-shop");var two=Add("two","Same topic","busy","stock-sync");
        var ren=Add("renamed","Hidden topic","idle","imports");var left=Add("left","Left pane","idle","prices");var right=Add("right","Right pane","busy","prices-api");
        var far=Add("far","Far window","busy","reports");var far2=Add("far2","Far second","idle","reports-ui");
        far2.Name="reports-ui-42"; // Claude can give a name that is not the tab title
        string tag=DateTime.Now.Ticks.ToString();
        Launch("-w labA"+tag+" new-tab "+Cmd(one)+" ; new-tab "+Cmd(two)+" ; new-tab --title \"My own name\" --suppressApplicationTitle "+Cmd(ren)+" ; new-tab "+Cmd(left)+" ; split-pane "+Cmd(right)+" ; focus-tab -t 0",one,two,ren,left,right);
        Launch("-w labB"+tag+" new-tab "+Cmd(far)+" ; new-tab "+Cmd(far2),far,far2);
        var start=new ProcessStartInfo(exe){UseShellExecute=false};
        start.EnvironmentVariables["CLAUDE_CONFIG_DIR"]=Path.Combine(box,"claude");start.EnvironmentVariables["CODEX_HOME"]=Path.Combine(box,"codex");
        start.EnvironmentVariables["RELAY_PROFILE"]=Path.Combine(box,"profile"+tag);
        Action open=()=>{
            relay=Process.Start(start);
            if(!Wait(()=>(widget=AutomationElement.RootElement.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,relay.Id)))!=null&&Rows().Count==all.Count,15000))throw new Exception("widget shows "+(widget==null?"nothing":Rows().Count+" rows"));
        };
        open();

        long ms;string f;bool ok;
        ok=Visit(one,out ms,out f);Case("L01","Duplicate name, idle tab",ok,f);
        ok=Visit(two,out ms,out f);Case("L02","Duplicate name, busy tab with a moving glyph",ok,f);
        ok=Visit(ren,out ms,out f);Case("L03","Tab that the person renamed",ok,f);
        ok=Visit(left,out ms,out f);Case("L04","Left half of a split tab",ok,f);
        ok=Visit(right,out ms,out f);Case("L05","Right half of a split tab",ok,f);
        ok=Visit(left,out ms,out f);Case("L06","Back to the left half",ok,f);
        ShowWindow(far.Window,6);Thread.Sleep(500);
        ok=Visit(far,out ms,out f);Case("L07","Minimised second window",ok,f);
        int hits=0;var times=new List<long>();var miss=new List<string>();
        for(int i=0;i<10;i++){if(Visit(i%2==0?two:far,out ms,out f)){hits++;times.Add(ms);}else miss.Add(f);}
        times.Sort();Case("L08","Ten clicks between two busy tabs",hits==10,hits+"/10"+(times.Count>0?", middle "+times[times.Count/2]+" ms, slowest "+times.Last()+" ms":"")+(miss.Count>0?", "+String.Join("; ",miss.Distinct()):""));
        ok=Visit(ren,out ms,out f);Case("L09","Renamed tab again",ok,f);
        Thread.Sleep(700);
        var dirty=Terminals().Where(w=>all.Any(s=>s.Window==w)).SelectMany(w=>AutomationElement.FromHandle(w).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)).Cast<AutomationElement>()).Count(t=>t.Current.Name.Any(ch=>ch=='\u2063'||ch=='\u2064'));
        Case("L10","Every tab title is back as it was",dirty==0,"");

        // A tab closes, so every later tab moves one place. Then the pointer rests on a row while a row above ends.
        Esc();Away();End(one);Wait(()=>Rows().Count==all.Count,8000);
        ok=Visit(two,out ms,out f);Case("L11","Tabs changed position",ok,f);
        Esc();Away();Thread.Sleep(2500);
        var target=Rows()[Index(left)];double y=target.Current.BoundingRectangle.Top;var rect=target.Current.BoundingRectangle;
        SetCursorPos((int)(rect.Left+rect.Width*.45),(int)(rect.Top+rect.Height/2));Thread.Sleep(300);
        End(two);Thread.Sleep(4500);
        Tap(2,4);
        ok=Wait(()=>At(left),4000);Case("L12","A row above ends while the pointer rests on a row",ok,ok?"":Where());
        Esc();Away();Thread.Sleep(2500);
        if(old){Say("SKIP L13 to L21  the received build has no next key and no separate profile");return;}

        // Keyboard: Ctrl+Alt+N from another app goes round the sessions that wait.
        var order=all.OrderBy(x=>x.Since).ToList();var got=new List<string>();
        for(int i=0;i<order.Count;i++){Keys(0x11,0x12,0x4E);Thread.Sleep(2200);var here=all.FirstOrDefault(At);got.Add(here==null?Where():here.File);}
        Case("L13","Ctrl+Alt+N visits every waiting session once",got.Distinct().Count()==order.Count&&got.All(g=>order.Any(o=>o.File==g)),String.Join(" > ",got));

        // A reply: ready on the list, then read by a click.
        Away();left.Status="busy";left.Since=DateTime.UtcNow;Write(left);Thread.Sleep(2600);
        Keys(0x11,0x12,0x4E);Thread.Sleep(1500); // stand on some other tab
        left.Status="idle";left.Since=DateTime.UtcNow.AddSeconds(2);Write(left);
        bool ready=Wait(()=>Buttons().Any(b=>b.Current.Name.StartsWith("Left pane, Reply ready")),6000);
        var row=Buttons().FirstOrDefault(b=>b.Current.Name.StartsWith("Left pane, Reply ready"));
        if(row!=null)Click(row);
        bool read=Wait(()=>At(left),4000)&&Wait(()=>Buttons().Any(b=>b.Current.Name.StartsWith("Left pane, Idle")),5000);
        Case("L14","A finished turn shows as ready, and a click marks it read",ready&&read,"ready "+ready+", read "+read);
        Away();
        var cpu=relay.TotalProcessorTime;Thread.Sleep(15000);relay.Refresh();double used=(relay.TotalProcessorTime-cpu).TotalMilliseconds/150;
        Case("L15","At rest Relay uses under 2 percent of one core",used<2,used.ToString("0.0")+" percent, "+(relay.WorkingSet64>>20)+" MB");

        // Found by the last reviewer.
        ok=Visit(far2,out ms,out f);Case("L17","Session name that differs from its tab title",ok,f);
        Esc();Wait(()=>Rows().Count==all.Count,6000);Rows()[Index(far)].SetFocus();Thread.Sleep(200);
        var rr=Rows()[Index(far)].Current.BoundingRectangle;SetCursorPos((int)(rr.Left+rr.Width*.45),(int)(rr.Top+rr.Height/2));Thread.Sleep(60);
        Tap(8,16);
        bool picked=Press("Choose its terminal tab")&&Press("Far second");
        bool wrong=picked&&Wait(()=>At(far2),4000);
        ok=Visit(far,out ms,out f);Case("L19","A wrong tab picked by hand is corrected by the next click",wrong&&ok,"picked wrong tab "+wrong+", "+f);
        Case("L20","Relay is still running after every step",!relay.HasExited,"");
        Away();relay.Kill();relay.WaitForExit(3000);open();Thread.Sleep(2500);
        bool still=Buttons().Any(b=>b.Current.Name.StartsWith("Left pane, Idle"));
        Case("L21","A reply that was read stays read after Relay restarts",still,"");
        hits=0;miss.Clear();int[] gaps={120,350,700};
        foreach(int gap in gaps){ // a new Relay remembers no tab, so the first search has to open every tab
            Away();relay.Kill();relay.WaitForExit(3000);open();
            Click(Rows()[Index(ren)]);Thread.Sleep(gap);Click(Rows()[Index(right)]);
            Thread.Sleep(5000);if(At(right))hits++;else miss.Add(gap+" ms: "+Where());
        }
        Case("L18","Two quick clicks: the second one wins",hits==gaps.Length,hits+"/"+gaps.Length+(miss.Count>0?", "+String.Join("; ",miss):""));
    }
}
