using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Forms=System.Windows.Forms;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8",FrameworkDisplayName=".NET Framework 4.8")]
[assembly:System.Reflection.AssemblyTitle("Relay")]
[assembly:System.Reflection.AssemblyVersion("2.4.0.0")]

namespace Relay {
// The window: polling, input, pages and the trip to a session. Face.cs draws it.
internal partial class Dock : Window {
    const int ShowKey=123,NextKey=124;
    const double Narrow=306,Wide=424,Gap=12; // the widths include the margin of the card on both sides
    bool compact, preview, page, loading=true, claudeBrief, scanning, showHot, nextHot, keys;
    volatile int sequence; // a worker compares it, so a newer click stops an older search
    string warning="",lastFace="",last="",announced="";
    DateTime scanStarted,pageOpened;
    Session target;
    string Assistant{get{return claudeBrief?"Claude":"Codex";}}
    // RELAY_PROFILE gives a test its own settings and its own single-instance lock.
    static readonly string profile=Environment.GetEnvironmentVariable("RELAY_PROFILE");
    static readonly string folder=String.IsNullOrWhiteSpace(profile)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RelayWidget"):profile;
    static string Lock(string name){return @"Local\RelayWidget."+name+(String.IsNullOrWhiteSpace(profile)?"":"."+Path.GetFileName(profile.TrimEnd('\\')));}
    readonly string preferences=Path.Combine(folder,"view.txt"),namesFile=Path.Combine(folder,"names.txt"),seenFile=Path.Combine(folder,"seen.txt");
    readonly Reader reader=new Reader();
    readonly Recall recall;
    Action parent;ScrollViewer pageScroll;
    readonly Dictionary<string,string> bound=new Dictionary<string,string>();
    readonly List<KeyValuePair<string,string>> labels=new List<KeyValuePair<string,string>>();
    readonly HashSet<string> hidden=new HashSet<string>();
    readonly HashSet<string> seen=new HashSet<string>();
    List<Session> rows=new List<Session>();
    List<Session> visible=new List<Session>();
    double scroll;
    IntPtr hwnd;
    Forms.NotifyIcon tray;
    DispatcherTimer timer;

    internal Dock(bool testMode){
        preview=testMode;recall=new Recall(reader);
        // A test sees its own records only. RELAY_APPS=1 adds the real apps and tools of this PC.
        if(!preview&&(String.IsNullOrWhiteSpace(profile)||Environment.GetEnvironmentVariable("RELAY_APPS")=="1"))reader.Look=global::Relay.Apps.Look;
        Title="Relay";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        SizeToContent=SizeToContent.WidthAndHeight;ResizeMode=ResizeMode.NoResize;Topmost=true;
        ShowInTaskbar=!preview;ShowActivated=false;UseLayoutRounding=true;
        Left=area.Right-Wide;Top=area.Bottom-60; // above the clock, where Windows shows its own panels
        if(preview){loading=false;return;}
        rest=new Rect(Left,Top,Wide,60);Load();LoadPins();LoadAppearance();LoadSteps();
        Content=Face(visible);
        SourceInitialized+=(s,e)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Messages);
            showHot=Switch.RegisterHotKey(hwnd,ShowKey,0x4003,0x52);
            nextHot=Switch.RegisterHotKey(hwnd,NextKey,0x4003,0x4E);
            try{
                tray=new Forms.NotifyIcon{Text="Relay",Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Visible=true};
                tray.MouseClick+=(o,m)=>{if(m.Button==Forms.MouseButtons.Left)Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible&&Topmost)Hide();else Reveal();}));};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("Show Relay",null,(o,m)=>Dispatcher.BeginInvoke(new Action(Reveal)));
                menu.Items.Add("Settings",null,(o,m)=>Dispatcher.BeginInvoke(new Action(()=>{Reveal();MenuPage();})));
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("Quit Relay",null,(o,m)=>Dispatcher.BeginInvoke(new Action(Close)));
                tray.ContextMenuStrip=menu;
            }catch{}
        };
        Loaded+=(s,e)=>{SizeToContent=SizeToContent.Manual;Lay();timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            timer.Tick+=(a,b)=>Poll();timer.Start();Poll();};
        EventHandler moved=(s,e)=>Dispatcher.BeginInvoke(new Action(Lay));
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=moved;
        DpiChanged+=(s,e)=>Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(Lay));
        Closed+=(s,e)=>{
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=moved;
            if(timer!=null)timer.Stop();Save();
            if(showHot)Switch.UnregisterHotKey(hwnd,ShowKey);if(nextHot)Switch.UnregisterHotKey(hwnd,NextKey);
            if(tray!=null)tray.Dispose();
        };
        // The list was held still under the pointer. Catch up when the pointer leaves.
        MouseLeave+=(s,e)=>{if(!page&&!Held)Render(true);};
        Deactivated+=(s,e)=>{bool had=keys;keys=false;if(had&&!page&&!Held)Render(true);};
        MouseRightButtonUp+=(s,e)=>{if(!e.Handled)MenuPage();};
        PreviewKeyDown+=OnKey;Drags();
        PreviewMouseWheel+=(s,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control){Resize(e.Delta>0?1:-1);e.Handled=true;}};
    }
    // Written only under a test profile. Holds row keys and timings, no titles and no text.
    internal static void Trace(string s){if(!String.IsNullOrWhiteSpace(profile))try{Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"trace.txt"),DateTime.Now.ToString("HH:mm:ss.fff ")+s+"\r\n");}catch{}}
    bool Held{get{return !preview&&(IsMouseOver||keys);}}

    void OnKey(object sender,KeyEventArgs e){
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(key==Key.Escape){if(page)Up();else if(!compact&&past)Tab(false);else if(!compact)Toggle();else if(tray!=null)Hide();e.Handled=true;return;}
        if(Keyboard.FocusedElement is TextBox)return;
        if(Keyboard.Modifiers==ModifierKeys.Control||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){
            int step=key==Key.OemPlus||key==Key.Add?1:key==Key.OemMinus||key==Key.Subtract?-1:0;
            if(step!=0||key==Key.D0||key==Key.NumPad0){Resize(step);e.Handled=true;return;}
        }
        if(page)return;
        var focused=Keyboard.FocusedElement as FrameworkElement;
        var row=focused==null?null:visible.FirstOrDefault(x=>x.Key==focused.Tag as string);
        if(row!=null&&(key==Key.Apps||(key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift))){RowMenu(row);e.Handled=true;return;}
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        // The first key press shows the numbers. A number works only while it is on screen.
        if(!keys){keys=true;Render(true);return;}
        int n=key>=Key.D1&&key<=Key.D9?key-Key.D1:key>=Key.NumPad1&&key<=Key.NumPad9?key-Key.NumPad1:-1;
        if(!compact&&!past&&n>=0&&n<visible.Count){Open(visible[n]);e.Handled=true;}
    }

    // ---- settings ----
    void Load(){
        try{
            string[] opts=File.ReadAllLines(preferences);
            compact=opts[2]=="True";claudeBrief=opts[3]=="True";Topmost=opts[4]=="True";
            // A file from before 2.3 has five lines. Its place was made for another shape, so Relay starts at the new place once.
            double x=Int32.Parse(opts[0]),y=Int32.Parse(opts[1]),w=Int32.Parse(opts[5]),d=Int32.Parse(opts[6]);
            if(w>0&&d>0&&x>=SystemParameters.VirtualScreenLeft&&x+230<SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth&&
               y>=SystemParameters.VirtualScreenTop&&y+45<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight){Left=x;Top=y;rest=new Rect(x,y,w,d);}
        }catch{}
        try{
            foreach(var line in File.ReadAllLines(namesFile)){int tab=line.IndexOf('\t');if(tab>0)Order.Relabel(labels,line.Substring(0,tab),Reader.Clean(line.Substring(tab+1)));}
        }catch{}
        try{foreach(var line in File.ReadAllLines(seenFile))if(line.IndexOf('|')>0)seen.Add(line);}catch{}
    }
    // A stop in the middle of a write must not cost the old file.
    static void Store(string file,IEnumerable<string> lines){
        string next=file+".new";File.WriteAllLines(next,lines);
        if(File.Exists(file))File.Replace(next,file,null);else File.Move(next,file);
    }
    void Save(){
        if(preview)return;
        try{
            Directory.CreateDirectory(folder);
            Store(preferences,new[]{((int)rest.Left).ToString(),((int)rest.Top).ToString(),compact.ToString(),claudeBrief.ToString(),Topmost.ToString(),((int)rest.Width).ToString(),((int)rest.Height).ToString()});
            Store(namesFile,labels.Select(x=>x.Key+"\t"+x.Value));
            Store(seenFile,seen);
        }catch{}
    }

    // ---- show, hide, next ----
    IntPtr Messages(IntPtr h,int code,IntPtr w,IntPtr l,ref bool handled){
        if(code==0x0312&&(int)w==ShowKey){handled=true;if(IsActive&&IsVisible&&!compact)Toggle();else{keys=true;Reveal();}}
        if(code==0x0312&&(int)w==NextKey){handled=true;Next();}
        return IntPtr.Zero;
    }
    void Next(){
        var x=Order.Next(visible,last);
        if(x!=null)Open(x);else{keys=true;Reveal();}
    }
    void Reveal(){
        if(!IsVisible)Show();compact=false;past=false;Back();Activate();
        var first=target??visible.FirstOrDefault();
        if(first!=null)Refocus(first.Key);
    }
    void Toggle(){compact=!compact;past=false;scroll=0;Back();Save();}
    void Up(){if(parent!=null)parent();else Back();}
    void Back(){sequence++;page=false;styling=sizing=false;Render(true);}

    // ---- polling ----
    async void Poll(){
        if(scanning){
            if(DateTime.UtcNow-scanStarted>TimeSpan.FromSeconds(10)){warning="Session data is slow to read";Render(false);}
            return;
        }
        scanning=true;scanStarted=DateTime.UtcNow;
        try{
            // Previous is read again only when it is open, and not while the pointer rests on it.
            bool want=past&&(pastDue||(!Held&&DateTime.UtcNow-pastAt>TimeSpan.FromSeconds(20)));int most=pastMax+1;
            Dictionary<string,Story> told=null;List<Story> closed=null;
            var data=await Task.Run(()=>{
                var now=reader.Scan();
                try{
                    told=recall.Live(now);
                    if(want)closed=recall.Past(new HashSet<string>(now.Where(x=>x.Claude||Order.Shown(x,DateTime.UtcNow)).Select(x=>x.Id)),DateTime.UtcNow.AddDays(-7),most);
                }catch{} // rows matter more than their recap
                return now;
            });
            rows=data;warning=reader.Warning;if(told!=null)stories=told;
            if(want){pastDue=past&&most!=pastMax+1;pastRead=true;pastAt=DateTime.UtcNow;if(closed!=null)earlier=closed;else warning="Previous could not be read";}
            if(warning==""||seen.Count+hidden.Count>500)Prune(); // a failed read is not proof that a session ended
            var front=Order.SeenInFront(rows,Switch.FrontTitle(),Switch.InputTime());
            if(front!=null&&seen.Add(front.Stamp))Save();
        }catch{warning="Check access to local session data";}
        finally{scanning=false;loading=false;}
        if(ReadStyles(false)){
            lastFace="";
            if(styling){Appearance();return;}
        }
        if(page&&!IsMouseOver&&!IsActive&&DateTime.UtcNow-pageOpened>TimeSpan.FromSeconds(30))Back();
        else Render(false);
    }
    void Prune(){
        var live=new HashSet<string>(rows.Select(x=>x.Key));
        foreach(var set in new[]{hidden,seen})set.RemoveWhere(s=>!live.Contains(s.Substring(0,s.IndexOf('|'))));
        foreach(var k in bound.Keys.Where(k=>!live.Contains(k)).ToList())bound.Remove(k);
        labels.RemoveAll(x=>x.Key.StartsWith("t")&&!live.Contains(x.Key)); // that terminal is closed
    }
    void Render(bool force){
        var next=Order.Visible(rows,hidden,seen,labels,false,DateTime.UtcNow);
        foreach(var x in next)if(x.Called==null){Story s;stories.TryGetValue(x.Id,out s);x.Called=Talk.Name(x.Name,s);}
        if(tray!=null)tray.Text="Relay  ·  "+next.Count(x=>Order.Rank(x)==0)+" waiting  ·  "+next.Count(x=>x.State==Phase.Ready)+" ready";
        if(page)return;
        if(!force&&Held&&visible.Count!=0)next=Order.Hold(visible,next);
        string sig=String.Join(";",next.Select(x=>x.Stamp+x.Title+x.Detail+x.Gone+AgeText(x.Since)+(compact?"":LineFor(x)+(opened.Contains(x.Key)&&stories.ContainsKey(x.Id)?stories[x.Id].Happened.GetHashCode()+"/"+stories[x.Id].Made.Count:""))+(x.Plan==null?"":x.Plan.Count)))+warning+loading+
            (past?pastRead+String.Join(";",earlier.Select(x=>x.Id+Ago(x.Last)+x.Line)):"");
        if(!force&&sig==lastFace)return;
        if(!force&&Mouse.LeftButton==MouseButtonState.Pressed&&IsMouseOver)return;
        visible=next;lastFace=sig;
        // Keep the named target under a resting pointer while it still waits.
        var kept=!force&&Held&&target!=null?next.FirstOrDefault(x=>x.Key==target.Key&&Order.Waiting(x)):null;
        target=kept??Order.Next(next,last);
        var focused=Keyboard.FocusedElement as FrameworkElement;string at=focused==null?null:focused.Tag as string;
        Put(Face(next),compact?Narrow:Wide);
        if(at!=null&&IsActive)Refocus(at);
        Announce();
    }
    void Refocus(string key){
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{Button b;if(buttons.TryGetValue(key,out b))b.Focus();}));
    }

    // ---- pages ----
    StackPanel options;
    void Page(string title,string sub=null){
        page=true;styling=sizing=false;parent=null;sequence++;pageOpened=DateTime.UtcNow;
        var container=new StackPanel();
        var h=G(40,-1);h.Height=50;h.Margin=new Thickness(8,0,16,0);
        Put(h,Small("M11,3 L5,9 11,15","Back",Up),0);var name=T(title,16,white,true);name.Margin=new Thickness(4,0,0,0);Put(h,name,1);
        container.Children.Add(h);container.Children.Add(Rule());
        options=new StackPanel{Margin=new Thickness(8,6,10,6)};
        if(sub!=null){
            var note=T(sub,13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(10,5,10,9);options.Children.Add(note);
        }
        pageScroll=Scroll(options,Room+50); // a page has no tabs, so its list is higher
        pageScroll.Margin=new Thickness(0,0,0,8);container.Children.Add(pageScroll);
        Put(Shell(container,false),Wide);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            Lay();if(IsActive&&!(Keyboard.FocusedElement is TextBox)){var first=options.Children.OfType<Button>().FirstOrDefault();if(first!=null)first.Focus();}
        }));
    }
    void Choice(string title,Action act,string icon=null,string desc=null){
        var g=G(32,-1);g.Height=desc==null?36:50;g.Margin=new Thickness(8,0,8,0);
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};stack.Children.Add(T(title,14,white));
        if(desc!=null)stack.Children.Add(T(desc,12.5,muted));
        if(icon!=null)Put(g,Icon(icon,muted),0);Put(g,stack,1);
        options.Children.Add(Click(g,desc==null?title:title+", "+desc,act));
    }
    // An option is a switch, and it says On or Off in words.
    void Flag(string title,bool on,Action act,string icon=null){
        var g=G(32,-1,0,46);g.ColumnDefinitions[2].Width=GridLength.Auto;g.Height=38;g.Margin=new Thickness(8,0,4,0);
        if(icon!=null)Put(g,Icon(icon,muted),0);Put(g,T(title,14,white),1);var t=T(on?"On":"Off",13,muted);t.Margin=new Thickness(0,0,4,0);Put(g,t,2);
        Put(g,Art.Switch(skin,on),3);
        var b=Click(g,title+(on?", on":", off"),act);b.Tag="flag"+title;buttons["flag"+title]=b;options.Children.Add(b);
    }
    void MenuPage(){
        Page("Settings",(nextHot?"Ctrl+Alt+N  go to the next session that waits\n":"")+(showHot?"Ctrl+Alt+R  show Relay, then 1 to 9":"Ctrl+Alt+R is in use by another app. Use the tray icon."));
        Choice(compact?"Show the full list":"Show the small strip",Toggle,compact==Low?up:down);
        Choice("See previous sessions",()=>{compact=false;page=false;Tab(true);},clock);
        sizing=true;SizeRow();
        Choice("Appearance",Appearance,paint);
        Flag("Always on top",Topmost,()=>{Topmost=!Topmost;Save();MenuPage();Refocus("flagAlways on top");},pinIcon);
        if(hidden.Count>0)Choice("Bring back hidden sessions",()=>{hidden.Clear();Back();},undo);
        Choice("Go to another window",Apps,windows);
        if(tray!=null)Choice("Hide in the tray",()=>{Back();Hide();},drop);
        Choice("Quit Relay",Close,close);
    }
    void RowMenu(Session x){
        if(x.Open){OpenMenu(x);return;}
        Story s;string key=stories.TryGetValue(x.Id,out s)?s.Ticket:"",named=key.Substring(key.LastIndexOf('/')+1);
        Page(x.Title,x.Folder);
        Choice("Go to this session",()=>Open(x),arrow);
        if(key!="")Choice("Draft an update for "+(Char.IsDigit(named[0])?"#":"")+named,()=>Brief(true,x),ticket,"In "+Assistant+". Nothing is posted.");
        Choice("Test this work",()=>Brief(false,x),test,"Starts a test plan in "+Assistant+".");
        StepChoices(x);
        Choice("Rename",()=>Rename(x),pencil);
        if(x.Terminal)Choice("Choose its terminal tab",()=>Find(x),terminal);
        Choice("Hide until something changes",()=>{hidden.Add(x.Stamp);foreach(var t in rows.Where(t=>t.Key==x.Key))hidden.Add(t.Stamp);Back();},close);
        if(key=="")Choice("Draft a ticket update",()=>Brief(true,x),ticket,"No ticket seen here. "+Assistant+" asks for the link.");
        Choice("Use "+(claudeBrief?"Codex":"Claude")+" for drafts and tests",()=>{claudeBrief=!claudeBrief;Save();RowMenu(x);},swap);
    }
    void Rename(Session x){
        Page("Rename","This name stays with the session, also in Previous. The name in the app does not change.");parent=()=>RowMenu(x);
        var input=new TextBox{Text=x.Title,FontSize=15,MaxLength=72,Padding=new Thickness(8),Margin=new Thickness(9,3,9,9),
            Background=B(ink),Foreground=B(white),CaretBrush=B(gold),BorderBrush=B(muted)};
        System.Windows.Automation.AutomationProperties.SetName(input,"New label");
        options.Children.Add(input);
        Action accept=()=>{string s=Reader.Clean(input.Text);Label(x,s);};
        Choice("Save name",accept);
        Choice("Use the original name",()=>{Label(x,"");},close);
        input.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;accept();}};
        input.Loaded+=(o,e)=>{input.Focus();input.SelectAll();};
    }
    // The terminal key survives /clear. The session id carries the name into Previous.
    void Label(Session x,string s){Order.Relabel(labels,x.Key,s);if(x.Key!=x.Id)Order.Relabel(labels,x.Id,s);Save();Back();}
    void Brief(bool jira,Session x){
        if(Switch.Launch(Switch.Brief(jira,x.Folder,claudeBrief,stories.ContainsKey(x.Id)?stories[x.Id].Ticket:"")))Back();
        else{Page(Assistant+" did not open","Windows has no app for this link. Install the desktop app, or use the other one.");Choice("Back to the session",()=>RowMenu(x));}
    }
    async void Apps(){
        int token=++sequence;
        var groups=await Task.Run(()=>global::Relay.Apps.Windowed.ToDictionary(g=>g,g=>Switch.Windows(g)));
        if(token!=sequence)return;
        Page("Go to another window");
        Choice("Terminal tabs",()=>Find(null),terminal);
        foreach(var group in groups.Keys){
            var targets=groups[group];int i=0;
            foreach(var w in targets){
                var t=w;i++;Choice(t.Title,()=>Arrive(t,null,false),windows,group+(targets.Count>1?", window "+i:""));
            }
        }
        Choice("New Codex chat",()=>Start("codex://threads/new"));
        Choice("New Claude Code chat",()=>Start("claude://code/new"));
    }
    void Start(string url){if(Switch.Launch(url))Back();else Page("The app did not open","Windows has no app for this link.");}

    // ---- the trip to a session ----
    void Acknowledge(Session x){
        if(x!=null&&x.State==Phase.Ready&&seen.Add(x.Stamp))Save();
        Back();
    }
    async void Open(Session x){
        if(x.Gone){Back();return;}
        last=x.Key;Trace("open "+x.Key);
        string pinned;bound.TryGetValue(x.Key,out pinned);
        if(!x.Terminal&&!x.Codex){Bring(x);return;}
        if(!x.Terminal){
            if(!Switch.Launch(Switch.ThreadLink(x.Id))){Apps();return;}
            // Windows accepts the link before the app shows. Count the reply as read only when the app is in front.
            int link=++sequence;
            bool front=await Task.Run(()=>Switch.Wait(()=>Switch.FrontIs("ChatGPT"),3000));
            if(link!=sequence)return;
            if(front)Acknowledge(x);else Back();
            return;
        }
        int token=++sequence;
        var work=Task.Run(()=>Locate.Find(x,pinned,()=>token!=sequence));
        bool done=await Task.WhenAny(work,Task.Delay(5000))==work&&!work.IsFaulted;
        Trace("find "+x.Key+" done="+done+" how="+(done?work.Result.How+(work.Result.Target==null?" none":" pane "+work.Result.Target.Pane):"")+" stale="+(token!=sequence)+(work.IsFaulted?" "+work.Exception.InnerException:""));
        if(token!=sequence)return; // the person has already done something else
        if(!done){Pick(x,null,"The terminal did not answer. Choose its window.");return;}
        var found=work.Result;
        if(found.Target==null){Pick(x,found.Choices,"Relay could not prove which tab holds “"+x.Title+"”. Choose it once and Relay remembers.");return;}
        if(found.How=="mark")bound.Remove(x.Key); // the proof replaces an older choice
        Arrive(found.Target,x,found.How=="screen");
    }
    async void Arrive(Target t,Session x,bool remember){
        int token=++sequence;
        var work=Task.Run(()=>Switch.Go(t,x,()=>token!=sequence));
        bool done=await Task.WhenAny(work,Task.Delay(4000))==work&&!work.IsFaulted;
        if(token!=sequence)return;
        var result=done?work.Result:Switch.Arrival.WindowOnly;
        Trace("arrive "+result+" done="+done+(work.IsFaulted?" "+work.Exception.InnerException:""));
        if(result==Switch.Arrival.Here){
            if(x!=null&&remember&&t.Tab!=null)bound[x.Key]=t.Key;
            if(t.Proven)Acknowledge(x);else Back();
            return;
        }
        // The reply stays "ready" here: nobody has seen it yet.
        if(result==Switch.Arrival.Closed)Page("That window is closed","Choose another window.");
        else if(result==Switch.Arrival.Refused)Page("Windows kept another app in front","The right tab is selected. Click its window, or try again.");
        else Page("Check the tab","The window opened. Relay could not confirm the tab.");
        Choice("Try again",()=>{if(x!=null)Open(x);else Arrive(t,null,false);});
        Choice("Choose a tab",()=>Find(x));
    }
    async void Find(Session x){
        int token=++sequence;
        var work=Task.Run(()=>Switch.Tabs(Switch.Windows("Terminal")));
        bool done=await Task.WhenAny(work,Task.Delay(2500))==work&&!work.IsFaulted;
        if(token!=sequence)return;
        Pick(x,done?work.Result:null,x==null?null:"For “"+x.Title+"”. Relay remembers your choice.");
    }
    async void Pick(Session x,List<Target> list,string note){
        int token=++sequence;
        var desktop=await Task.Run(()=>{
            if(list==null)list=Switch.Windows("Terminal");
            return x!=null&&x.Claude?Switch.Windows(global::Relay.Apps.ClaudeApp):new List<Target>();
        });
        if(token!=sequence)return;
        Page(x==null?"Terminal tabs":"Choose a tab",list.Count==0?"No terminal window is open.":note);if(x!=null&&visible.Any(v=>v.Key==x.Key))parent=()=>RowMenu(x);
        var windowsSeen=list.Select(t=>t.Handle).Distinct().ToList();
        foreach(var item in list){
            var t=item;var mates=list.Where(o=>o.Handle==t.Handle).ToList();
            string where=t.Tab==null?t.App:"Tab "+(mates.IndexOf(t)+1)+(windowsSeen.Count>1?", window "+(windowsSeen.IndexOf(t.Handle)+1):"");
            Choice(t.Title,()=>{t.Chosen=true;Arrive(t,x,true);},t.Tab==null?windows:terminal,where);
        }
        if(x!=null&&x.Codex)Choice("Open in Codex",()=>{bound.Remove(x.Key);Start(Switch.ThreadLink(x.Id));});
        foreach(var w in desktop){var t=w;Choice(t.Title,()=>{t.Chosen=true;Arrive(t,x,false);},windows,"Claude Desktop");}
    }

    [STAThread]
    static int Main(string[] args){
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        using(var notify=new EventWaitHandle(false,EventResetMode.AutoReset,Lock("Show.v1")))
        using(var mutex=new Mutex(false,Lock("User.v1"))){
            try{if(!mutex.WaitOne(0)){notify.Set();
                try{
                    var here=System.Reflection.Assembly.GetExecutingAssembly().Location;
                    foreach(var p in System.Diagnostics.Process.GetProcessesByName("Relay")){
                        using(p){if(p.Id!=System.Diagnostics.Process.GetCurrentProcess().Id&&
                            !String.Equals(p.MainModule.FileName,here,StringComparison.OrdinalIgnoreCase)){
                            MessageBox.Show("Another Relay build is already running. Choose Quit Relay from its menu, then open this version again.","Relay");break;}}
                    }
                }catch{}
                return 0;}}catch(AbandonedMutexException){}
            try{
                var app=new Application();
                var dock=new Dock(false);int faults=0;
                // One bad moment must not close the widget. Many of them must.
                app.DispatcherUnhandledException+=(o,e)=>{Trace("fault "+e.Exception.GetType().Name);dock.warning="Relay had a problem and went on";e.Handled=++faults<20;};
                var wait=ThreadPool.RegisterWaitForSingleObject(notify,(o,t)=>dock.Dispatcher.BeginInvoke(new Action(dock.Reveal)),null,-1,false);
                app.Run(dock);
                wait.Unregister(null);
            }catch(Exception ex){MessageBox.Show(ex.Message,"Relay stopped");return 1;}
            finally{mutex.ReleaseMutex();}
        }
        return 0;
    }
}
}
