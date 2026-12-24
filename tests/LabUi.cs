using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

// The desktop test of the window itself: place, themes, tabs, drag, Previous. It clicks only inside the Relay that it starts.
// Run on 2.1 first ("ui-old"), then on the new build ("ui"). The stand-in sessions are hidden processes.
static partial class Lab {
    [StructLayout(LayoutKind.Sequential)]struct R{public int Left,Top,Right,Bottom;public override string ToString(){return Left+","+Top+" "+(Right-Left)+"x"+(Bottom-Top);}}
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out R r);
    [DllImport("user32.dll")]static extern bool SystemParametersInfo(int a,int b,out R r,int c);
    [DllImport("user32.dll")]static extern int GetDpiForSystem();
    static readonly Dictionary<string,string> uiNotes=new Dictionary<string,string>{
        {"U01","FIXED: one resting place, and place and size change in one call."},
        {"U02","GUARD: 2.1 passed this one."},
        {"U03","FIXED: the page was built again on each click and the focus went to the first theme."},
        {"U04","FIXED: Previous is a tab at a fixed place. It was a link at the bottom that moved away."},
        {"U05","FIXED: no moving stripes. Nothing moves when nothing changes."},
        {"U06","FIXED: the themes are inside the program."},
        {"U07","FIXED: Relay can be dragged from any place. Only small gaps worked before."},
        {"U08","NEW: pins are saved."},{"U09","NEW: tested with a stand-in, not with a real session."},{"U10","NEW: closed Claude and Codex sessions, with a recap."},{"U11","GUARD"},{"U12","NEW: the size is saved."}};
    static void Ui(string id,string claim,bool ok,string facts){Case(id,claim,ok,facts);if(!old)Say("         "+uiNotes[id]);}
    static R Frame(){R r;GetWindowRect(new IntPtr(widget.Current.NativeWindowHandle),out r);return r;}
    static AutomationElement Button(string start){AutomationElement b=null;Wait(()=>(b=Buttons().FirstOrDefault(x=>x.Current.Name.StartsWith(start)||x.Current.Name.Contains(" \u00b7 "+start)))!=null,4000);return b;}
    static bool Do(string start){var b=Button(start);if(b==null)return false;((InvokePattern)b.GetCurrentPattern(InvokePattern.Pattern)).Invoke();Thread.Sleep(350);return true;}
    static bool Near(R a,R b){return Math.Abs(a.Left-b.Left)<3&&Math.Abs(a.Top-b.Top)<3&&Math.Abs(a.Right-b.Right)<3&&Math.Abs(a.Bottom-b.Bottom)<3;}
    static string Iso(DateTime t){return t.ToString("o");}
    static string Esc(string s){return s.Replace("\\","\\\\");}

    static void RunUi(string exe){
        string claude=Path.Combine(box,"claude"),codex=Path.Combine(box,"codex"),profile=Path.Combine(box,"profile"+DateTime.Now.Ticks);
        Directory.CreateDirectory(profile);var now=DateTime.UtcNow;
        foreach(var one in new[]{Add("w","Waiting one","quiet","shop"),Add("b","Busy one","quiet","stock"),Add("i","Idle one","quiet","stock")}){
            var p=Process.Start(new ProcessStartInfo(fake,"x quiet \""+Path.Combine(box,one.File+".stop")+"\" \""+Path.Combine(box,one.File+".pid")+"\""){UseShellExecute=false,CreateNoWindow=true});
            one.Pid=p.Id;one.Start=p.StartTime.ToUniversalTime().ToFileTimeUtc().ToString();one.Since=now.AddMinutes(-9);one.Status=one.File=="w"?"waiting":one.File=="b"?"busy":"idle";Write(one);
        }
        // One closed Claude session in a folder with a space and a semicolon, and four closed Codex chats.
        string shop=Path.Combine(Path.GetDirectoryName(exe),"lab-box","my shop;new"),id=Guid.NewGuid().ToString(),dir=Path.Combine(claude,"projects","C--lab");Directory.CreateDirectory(shop);Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,id+".jsonl"),"{\"type\":\"ai-title\",\"aiTitle\":\"Closed claude work\"}\n{\"parentUuid\":\"x\",\"isSidechain\":false,\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"The returns page is ready at http://localhost:5199/returns now.\"}]},\"timestamp\":\""+Iso(now.AddMinutes(-30))+"\",\"entrypoint\":\"cli\",\"cwd\":\""+Esc(shop)+"\"}\n");
        string day=Path.Combine(codex,"sessions",DateTime.Today.ToString("yyyy"),DateTime.Today.ToString("MM"),DateTime.Today.ToString("dd"));Directory.CreateDirectory(day);
        for(int i=0;i<4;i++){
            string c=Guid.NewGuid().ToString(),t=Iso(now.AddMinutes(-100-i));
            File.WriteAllText(Path.Combine(day,"rollout-2026-01-01T00-00-00-"+c+".jsonl"),"{\"timestamp\":\""+t+"\",\"type\":\"session_meta\",\"payload\":{\"id\":\""+c+"\",\"cwd\":\"C:\\\\lab\\\\stock\",\"source\":\"vscode\"}}\n{\"timestamp\":\""+t+"\",\"ordinal\":6,\"type\":\"event_msg\",\"payload\":{\"type\":\"task_complete\",\"last_agent_message\":\"Stock part "+i+" is done.\"}}\n");
        }
        R work;SystemParametersInfo(0x30,0,out work,0);double k=GetDpiForSystem()/96.0;
        Func<string,string[],Process> start=(program,view)=>{
            if(relay!=null&&!relay.HasExited){relay.Kill();relay.WaitForExit(3000);}
            if(view!=null)File.WriteAllLines(Path.Combine(profile,"view.txt"),view);
            var s=new ProcessStartInfo(program){UseShellExecute=false};
            s.EnvironmentVariables["CLAUDE_CONFIG_DIR"]=claude;s.EnvironmentVariables["CODEX_HOME"]=codex;s.EnvironmentVariables["RELAY_PROFILE"]=profile;
            s.EnvironmentVariables["PATH"]=Path.GetDirectoryName(fake)+";"+Environment.GetEnvironmentVariable("PATH");
            relay=Process.Start(s);widget=null;
            if(!Wait(()=>(widget=AutomationElement.RootElement.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,relay.Id)))!=null&&Buttons().Count>0,15000))throw new Exception("no widget");
            Thread.Sleep(2500);return relay;
        };
        string trace=Path.Combine(profile,"trace.txt");
        bool locked=Front(GetForegroundWindow())=="LockApp"||Process.GetProcessesByName("LogonUI").Length>0;
        Func<double,double,bool,string[]> view0=(x,y,small)=>new[]{((int)(x/k)).ToString(),((int)(y/k)).ToString(),small.ToString(),"False","True",(small?306:424).ToString(),"70"};

        start(exe,view0(work.Right-345*k,work.Bottom-95*k,true));
        var rest=Frame();R open=rest,end=rest;
        for(int i=0;i<3;i++){Do("Show the full list");Thread.Sleep(300);open=Frame();Do("Show the small strip");Thread.Sleep(300);end=Frame();}
        Ui("U01","A strip near the bottom edge is back in its place after three openings",Near(rest,end),"before "+rest+", after "+end);
        Ui("U02","The open list keeps the right edge and stays on the screen",Math.Abs(open.Right-rest.Right)<3&&open.Bottom<=work.Bottom+1&&open.Top>=work.Top-1,"strip "+rest+", list "+open);

        start(exe,view0(work.Left+260*k,work.Top+60*k,false));Away();
        var prev=Button("Previous");var a=prev.Current.BoundingRectangle;if(locked)Do("Previous");else Click(prev);Thread.Sleep(3200);
        var after=Button(old?"Current sessions":"Previous, selected");var b2=after==null?new System.Windows.Rect():after.Current.BoundingRectangle;
        Ui("U04","The Previous button stays under the pointer when its list opens",after!=null&&Math.Abs(a.Top-b2.Top)<3&&Math.Abs(a.Left-b2.Left)<3,"moved "+(after==null?"away":Math.Round(b2.Top-a.Top)+" px down"));
        if(!old){
            bool both=Button("Closed claude work")!=null&&Buttons().Count(x=>x.Current.Name.Contains(", Codex, details"))==4&&!Buttons().Any(x=>x.Current.Name.StartsWith("Waiting one,"));
            Ui("U10","Previous shows the closed sessions of both apps, and no live row",both,both?"":String.Join(" | ",Buttons().Select(x=>x.Current.Name)));
            Do("Closed claude work");bool pinned=Do("Pin localhost:5199/returns");
            start(exe,null);Do("Previous");bool kept=Button("Unpin localhost:5199/returns")!=null;Ui("U08","A pinned link is still there after Relay restarts",pinned&&kept,"");
            string proof=Path.Combine(Path.GetDirectoryName(fake),"resumed.txt");File.Delete(proof);
            Do("Closed claude work");Do("Continue in a terminal");
            bool ran=Wait(()=>File.Exists(proof)&&File.ReadAllText(proof).Length>10,15000);string got=ran?File.ReadAllText(proof).Trim():"nothing started";
            Ui("U09","Continue starts claude --resume with the right session in the right folder",got.StartsWith("--resume "+id+"|")&&got.EndsWith("\\lab-box\\my shop;new"),ran?"":got);
            Thread.Sleep(600);
        }
        start(exe,view0(work.Left+260*k,work.Top+60*k,false));
        if(!locked){
        // Focus after a theme change.
        if(!old)Do("Settings");Do("Appearance");string look=old?"Frost":"Light";var frost=Button(look);
        Click(frost);Thread.Sleep(500);
        string focus="";Wait(()=>(focus=AutomationElement.FocusedElement.Current.Name).StartsWith(look),1500);
        Ui("U03","After a theme change the keyboard is still on that theme",focus.StartsWith(look),"focus on "+(AutomationElement.FocusedElement.Current.ProcessId==relay.Id?focus:"another app"));
        if(old){Do("Ember");Do("Done");}else{Do("Same as Windows");Do("Back");Do("Back");}Esc();Away();
        // Drag from the middle of a row.
        var row=Button("Waiting one").Current.BoundingRectangle;var from=Frame();int dx=-(int)(70*k),dy=(int)(50*k);
        Func<int> opens=()=>File.Exists(trace)?File.ReadAllLines(trace).Count(l=>l.Contains("open ")):0;int count=opens();
        SetCursorPos((int)(row.Left+row.Width*.45),(int)(row.Top+row.Height/2));Thread.Sleep(80);
        P at;GetCursorPos(out at);int pid;GetWindowThreadProcessId(WindowFromPoint(at),out pid);if(pid!=relay.Id)throw new Exception("the pointer is not over Relay, so the lab did not drag");
        mouse_event(2,0,0,0,IntPtr.Zero);
        try{for(int i=1;i<=10;i++){Thread.Sleep(25);SetCursorPos(at.X+dx*i/10,at.Y+dy*i/10);}Thread.Sleep(60);}
        finally{
            // Let go over Relay only. If Relay did not follow, return the pointer to it first.
            GetCursorPos(out at);GetWindowThreadProcessId(WindowFromPoint(at),out pid);if(pid!=relay.Id)SetCursorPos(at.X-dx,at.Y-dy);
            mouse_event(4,0,0,0,IntPtr.Zero);
        }
        Thread.Sleep(600);var to=Frame();
        Ui("U07","A drag that starts on a row moves Relay and opens nothing",Math.Abs(to.Left-from.Left-dx)<12&&Math.Abs(to.Top-from.Top-dy)<12&&opens()==count,"moved "+(to.Left-from.Left)+","+(to.Top-from.Top)+" of "+dx+","+dy+", opened "+(opens()-count));
        }else Say("SKIP U03 and U07  the screen is locked, so there is no mouse and no keyboard focus");
        Esc();Away();Thread.Sleep(1500);
        relay.Refresh();var cpu=relay.TotalProcessorTime;Thread.Sleep(15000);relay.Refresh();double used=(relay.TotalProcessorTime-cpu).TotalMilliseconds/150;
        Ui("U05","With a session at work Relay uses under 1 percent of one core",used<1,used.ToString("0.0")+" percent, "+(relay.WorkingSet64>>20)+" MB");
        if(!old){
            start(exe,view0(work.Right-424*k,work.Bottom-560*k,false).Take(6).Concat(new[]{"560"}).ToArray());
            Do("Settings");var normal=Frame();Do("Larger");var large=Frame();start(exe,null);var again=Frame();
            Ui("U12","A larger Relay keeps its corner, stays on the screen, and has the same size after a restart",
                large.Right-large.Left>normal.Right-normal.Left+20&&Math.Abs(large.Right-normal.Right)<3&&large.Top>=work.Top-1&&large.Bottom<=work.Bottom+1&&again.Right-again.Left==large.Right-large.Left,
                "normal "+normal+", larger "+large+", after restart "+again);
            Do("Settings");Do("Smaller");
        }
        string bare=Path.Combine(box,"bare");Directory.CreateDirectory(bare);File.Copy(exe,Path.Combine(bare,"Relay.exe"),true);
        start(Path.Combine(bare,"Relay.exe"),null);if(!old)Do("Settings");Do("Appearance");
        int themes=Buttons().Count(x=>(old?new[]{"Ember","Frost","Dusk","Graphite"}:new[]{"Same as Windows","Light","Dark"}).Any(n=>x.Current.Name.StartsWith(n)));
        Ui("U06","Relay has its themes when themes.json is not next to it",themes==(old?4:3),themes+" themes");
        try{Directory.Delete(Path.GetDirectoryName(shop),true);}catch{}
        if(!old)Ui("U11","Relay is still running after every step",!relay.HasExited&&!(File.Exists(trace)&&File.ReadAllText(trace).Contains("fault ")),"");
    }
}
