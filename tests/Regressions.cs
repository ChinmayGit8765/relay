using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// One file, two builds. BASELINE compiles it with the source as received; the normal build uses the source folder.
// A FIXED case must fail on the baseline and pass now. A GUARD case protects behaviour that must not break.
// All data is synthetic, in a scratch folder. No real session, account or window is touched.
namespace Relay {
internal partial class Dock {
    internal List<Session> Show(params Session[] list){rows=list.ToList();Render(true);return visible;}
    internal void HideRow(Session x){hidden.Add(x.Stamp);}
#if !BASELINE
    internal void View(bool small,bool numbers){compact=small;keys=numbers;Render(true);}
    internal void Menu(){RowMenu(visible[0]);}
    internal void Home(){Back();}
    internal string Headline(){return headline.Text;}
    internal string SpokenRow(){return System.Windows.Automation.AutomationProperties.GetName(buttons[visible[0].Key]);}
#endif
    internal void Snapshot(string file){
        var el=(FrameworkElement)Content;
        el.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));el.Arrange(new Rect(el.DesiredSize));el.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth*2),(int)Math.Ceiling(el.ActualHeight*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(el);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var s=File.Create(file))png.Save(s);
    }
}
internal static partial class Regressions {
    static readonly List<string> log=new List<string>();
    static int failed;
    static string box;
    static void Case(string id,string kind,string claim,string note,Func<bool> check){
        bool ok;string why="";
        try{ok=check();}catch(Exception e){ok=false;why="  ("+e.GetType().Name+": "+e.Message+")";}
        if(!ok)failed++;
        log.Add((ok?"PASS ":"FAIL ")+id+" "+kind+"  "+claim+why);
        if(note!="")log.Add("         "+note);
    }
    static string Normal(string s){
#if BASELINE
        return Switch.Normalize(s);
#else
        return Locate.Normalize(s);
#endif
    }
    static long Ms(DateTime t){return (long)(t-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;}
    static string Rec(int pid,string id,string status,DateTime since,DateTime started,string start){
        return "{\"pid\":"+pid+",\"sessionId\":\""+id+"\",\"cwd\":\"C:\\\\lab\\\\shop\",\"startedAt\":"+Ms(started)+",\"procStart\":\""+start+"\",\"kind\":\"interactive\",\"name\":\"Picking\",\"status\":\""+status+"\",\"statusUpdatedAt\":"+Ms(since)+"}";
    }
    static string Ev(DateTime t,string name,string extra=""){return "{\"timestamp\":\""+t.ToString("o")+"\",\"ordinal\":6,\"type\":\"event_msg\",\"payload\":{\"type\":\""+name+"\""+extra+"}}\n";}
    static string Bulk(DateTime t,int count){var b=new StringBuilder();for(int n=0;n<count;n++)b.Append(Ev(t,"item_completed",",\"x\":\""+new string('x',2000)+"\""));return b.ToString();}
    static string Head(string id,string extra=""){return "{\"timestamp\":\"2026-01-01T00:00:00.000Z\",\"type\":\"session_meta\",\"payload\":{\"id\":\""+id+"\",\"cwd\":\"C:\\\\lab\\\\stock\",\"source\":\"vscode\""+extra+"}}";}
    static string LogFile(string id,DateTime day){
        string dir=Path.Combine(box,"codex","sessions",day.ToString("yyyy"),day.ToString("MM"),day.ToString("dd"));Directory.CreateDirectory(dir);
        return Path.Combine(dir,"rollout-2026-01-01T00-00-00-"+id+".jsonl");
    }
    static Reader Fresh(){
        if(Directory.Exists(box))Directory.Delete(box,true);
        Directory.CreateDirectory(Path.Combine(box,"claude","sessions"));Directory.CreateDirectory(Path.Combine(box,"codex","sessions"));
        return new Reader();
    }
    static string Json(int pid){return Path.Combine(box,"claude","sessions",pid+".json");}
    static string Id(){return Guid.NewGuid().ToString();}

    [STAThread]
    static int Main(string[] args){
        string root=args[0],fake=args[1],exe=args[2],outFile=args[3];
        box=Path.Combine(root,"box");
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR",Path.Combine(box,"claude"));
        Environment.SetEnvironmentVariable("CODEX_HOME",Path.Combine(box,"codex"));
        string stop=Path.Combine(root,"stop");File.Delete(stop);
        var kids=Enumerable.Range(0,2).Select(i=>Process.Start(new ProcessStartInfo(fake,"Lab quiet \""+stop+"\" \""+Path.Combine(root,"k"+i)+"\""){UseShellExecute=false,CreateNoWindow=true})).ToList();
        try{Thread.Sleep(400);Run(kids,exe,root);}
        finally{File.WriteAllText(stop,"");foreach(var k in kids)if(!k.WaitForExit(3000))k.Kill();}
        log.Add("");log.Add(failed==0?"ALL PASS ("+log.Count(l=>l.StartsWith("PASS"))+")":failed+" FAILED, "+log.Count(l=>l.StartsWith("PASS"))+" passed");
        File.WriteAllLines(outFile,log,new UTF8Encoding(false));
        return failed==0?0:1;
    }
    static void Run(List<Process> kids,string exe,string root){
        var now=DateTime.UtcNow;now=new DateTime(now.Ticks-now.Ticks%TimeSpan.TicksPerSecond,DateTimeKind.Utc);string id=Id();
        Func<Reader,string,DateTime,Session> claude=(r,s,t)=>r.FromClaude(Rec(42,id,s,t,now.AddHours(-2),""),42,t,false);
        Func<Process,string> born=p=>p.StartTime.ToUniversalTime().ToFileTimeUtc().ToString();
        Func<string,Session> codex=s=>new Reader().FromCodex(id,Head(id),s,now,null);
        var dock=new Dock(true);

        // ---- which tab ----
        Case("R01","FIXED","A busy title matches after its glyph changes","FIXED: the glyph list missed ◐ ◑, which Claude 2.1.348 uses. Any leading symbol is dropped now.",
            ()=>Normal("\u25D0 Picking")=="Picking"&&Normal("\u25D1 Picking")=="Picking"&&Normal("\u2733 Picking")=="Picking"&&Normal("\u280B Picking")=="Picking");
        Case("R02","FIXED","A remembered target keeps its identity when its title changes","FIXED: the memory key held the title and its moving glyph. It holds the UI Automation id now.",
            ()=>new Target{Handle=new IntPtr(7),Pid=1,Title="\u25D0 A"}.Key==new Target{Handle=new IntPtr(7),Pid=1,Title="\u25D1 A"}.Key);

        // ---- Claude state ----
        Case("R03","FIXED","A turn that starts and ends between two polls shows as ready","FIXED: a newer idle time proves a finished turn, even when no poll saw it busy.",
            ()=>{var r=new Reader();claude(r,"waiting",now.AddMinutes(-5));return claude(r,"idle",now.AddMinutes(-4)).State==Phase.Ready;});
        Case("R04","FIXED","A reply that ended before Relay opened shows as ready","FIXED: first sight compares the idle time with the session start.",
            ()=>claude(new Reader(),"idle",now.AddMinutes(-3)).State==Phase.Ready);
        Case("R05","FIXED","A half-written record keeps the row and shows no warning","FIXED: the last good row stays. A warning needs three bad reads in a row.",
            ()=>{var r=Fresh();int p=kids[0].Id;string good=Rec(p,id,"busy",now,now,born(kids[0]));File.WriteAllText(Json(p),good);
                 if(r.Scan().Count!=1)throw new Exception("setup");
                 File.WriteAllText(Json(p),good.Substring(0,90));var rows=r.Scan();return rows.Count==1&&rows[0].State==Phase.Busy&&r.Warning=="";});
        Case("R06","FIXED","Two terminals on the same conversation give two rows","FIXED: a Claude row is keyed by its process, not by the session id.",
            ()=>{var r=Fresh();foreach(var k in kids)File.WriteAllText(Json(k.Id),Rec(k.Id,id,"busy",now,now,born(k)));return r.Scan().Count==2;});
        Case("R07","GUARD","A dead process never shows","",
            ()=>{var r=Fresh();File.WriteAllText(Json(999999),Rec(999999,id,"busy",now,now,"134000000000000000"));return r.Scan().Count==0;});
        Case("R08","GUARD","/clear does not invent a ready reply","",
            ()=>{var r=new Reader();claude(r,"busy",now.AddMinutes(-5));return r.FromClaude(Rec(42,Id(),"idle",now,now.AddHours(-2),""),42,now,false).State==Phase.Idle;});
        Case("R09","GUARD","New session is idle, waiting needs you, busy then idle is ready","",
            ()=>{var r=new Reader();var first=r.FromClaude(Rec(43,Id(),"idle",now,now,""),43,now,false);
                 return first.State==Phase.Idle&&claude(r,"waiting",now.AddMinutes(-2)).State==Phase.Ask&&claude(r,"busy",now.AddMinutes(-1)).State==Phase.Busy&&claude(r,"idle",now).State==Phase.Ready;});

        // ---- Codex state ----
        Case("R10","FIXED","A long turn shows as working from its real start","FIXED: Relay looks back up to 16 MB for the turn start. Real turns on this PC reach 2 MB; the old limit was 192 KB.",
            ()=>{var r=Fresh();string i=Id();var t0=now.AddMinutes(-20);
                 File.WriteAllText(LogFile(i,DateTime.Today),Head(i)+"\n"+Ev(t0.AddMinutes(-5),"task_complete")+Ev(t0,"task_started")+Bulk(now,700));
                 var row=r.Scan().Single();return row.State==Phase.Busy&&row.Since==t0;});
        Case("R11","FIXED","New work after a reply is not hidden by a large burst","FIXED: the log is read forward from the last known line, so no record is skipped.",
            ()=>{var r=Fresh();string i=Id(),f=LogFile(i,DateTime.Today);File.WriteAllText(f,Head(i)+"\n"+Ev(now.AddMinutes(-2),"task_started")+Ev(now.AddMinutes(-1),"task_complete"));
                 if(r.Scan().Single().State!=Phase.Ready)throw new Exception("setup");
                 File.AppendAllText(f,Ev(now,"task_started")+Bulk(now,150));return r.Scan().Single().State==Phase.Busy;});
        Case("R12","FIXED","A live chat with an old file time stays on the list","FIXED: the last record gives the time. Windows was up to 26 minutes late on real open logs.",
            ()=>{var r=Fresh();string i=Id(),f=LogFile(i,DateTime.Today.AddDays(-2));File.WriteAllText(f,Head(i)+"\n"+Ev(now,"task_started"));
                 File.SetLastWriteTimeUtc(f,now.AddHours(-10));return r.Scan().Count==1;});
        Case("R13","FIXED","A silent Codex job stays on the list","FIXED: it vanished after 6 minutes. It now shows as quiet for an hour, above working rows.",
            ()=>{var t=now.AddMinutes(-9);return dock.Show(Reader.Age(new Reader().FromCodex(id,Head(id),Ev(t,"task_started"),t,null),now)).Count==1;});
        Case("R14","FIXED","An interrupted Codex turn shows for 25 minutes","FIXED: the list filter dropped stopped work at once.",
            ()=>dock.Show(codex(Ev(now.AddMinutes(-1),"turn_aborted"))).Count==1);
        Case("R15","FIXED","Codex system threads do not show as your chats","FIXED: only threads with source 'user', or none, are listed.",
            ()=>new Reader().FromCodex(id,Head(id,",\"thread_source\":\"onboarding_checklist\""),"",now,null)==null);
        Case("R16","FIXED","A hidden row stays hidden while its work continues","FIXED: without a turn start in view, each event made a new stamp and the row came back.",
            ()=>{var r=new Reader();var one=r.FromCodex(id,Head(id),Ev(now.AddMinutes(-2),"item_completed"),now,null);dock.HideRow(one);
                 return dock.Show(r.FromCodex(id,Head(id),Ev(now.AddMinutes(-1),"item_completed"),now,one)).Count==0;});
        Case("R17","FIXED","A Codex error event shows as failed","FIXED: the event was ignored. The event name is an assumption: no log on this PC holds one.",
            ()=>codex(Ev(now,"task_started")+Ev(now,"error")).State==Phase.Failed);
        Case("R18","GUARD","Start, completion, interruption, and no invented completion","",
            ()=>codex(Ev(now,"task_started")).State==Phase.Busy&&codex(Ev(now,"task_started")+Ev(now,"task_complete")).State==Phase.Ready&&
                codex(Ev(now,"turn_aborted")).State==Phase.Paused&&codex(Ev(now,"item_completed")).State!=Phase.Ready);
        Case("R19","GUARD","A turn end split across two writes is not lost","",
            ()=>{var r=Fresh();string i=Id(),f=LogFile(i,DateTime.Today),end=Ev(now,"task_complete");File.WriteAllText(f,Head(i)+"\n"+Ev(now.AddMinutes(-1),"task_started")+end.Substring(0,60));
                 if(r.Scan().Single().State!=Phase.Busy)throw new Exception("half line counted");
                 File.AppendAllText(f,end.Substring(60));return r.Scan().Single().State==Phase.Ready;});
        Case("R20","GUARD","Subagents, old chats and bad ids stay out","",
            ()=>{bool refused=false;try{Switch.ThreadLink("x/new");}catch(ArgumentException){refused=true;}
                 return refused&&new Reader().FromCodex(id,Head(id).Replace("\"vscode\"","{}"),"",now,null)==null&&Reader.Age(codex(Ev(now,"task_started")),now.AddHours(9))==null;});

        // ---- window ----
        Case("R21","FIXED","The program asks Windows for sharp text on every monitor","FIXED: the file had no manifest, so Windows stretched a bitmap on a second scale.",
            ()=>Encoding.ASCII.GetString(File.ReadAllBytes(exe)).Contains("PerMonitorV2"));
#if !BASELINE
        NewOnly(dock,root,exe);
#endif
    }
#if !BASELINE
    static Session S(string name,Phase p,int minutes,int pid,string host="Claude Code",string place="web-shop"){
        var t=DateTime.UtcNow.AddMinutes(-minutes);return new Session{Id=Id(),Name=name,Host=host,Pid=pid,State=p,Since=t,Changed=t,Folder="C:\\lab\\"+place};
    }
    // These rules lived inside the window code before, so the baseline has nothing to call.
    static void NewOnly(Dock dock,string root,string exe){
        Session a=S("A",Phase.Ask,9,1),b=S("B",Phase.Busy,5,2),c=S("C",Phase.Ready,1,3),d=S("D",Phase.Ask,2,4),cart=S("Cart",Phase.Ready,1,3);
        Func<List<Session>,string> names=l=>String.Join("",l.Select(x=>x.Title+(x.Gone?"-":"")));
        Case("N01","FIXED","A row that ends does not move the rows under the pointer","FIXED: an ended row keeps its place, dimmed, until the pointer leaves. Before, the rows below moved up.",
            ()=>names(Order.Hold(new List<Session>{a,b,c},new List<Session>{c,b,d}))=="A-BCD");
        Case("N02","FIXED","Next visits each waiting session, then starts again","FIXED: a second click on the summary opened the same session again.",
            ()=>{var l=new List<Session>{a,d,c,b};return Order.Next(l,"")==a&&Order.Next(l,a.Key)==d&&Order.Next(l,d.Key)==c&&Order.Next(l,c.Key)==a;});
        Case("N03","GUARD","Order is waiting, ready, quiet, working, idle","",
            ()=>names(dock.Show(S("5",Phase.Idle,1,5),S("4",Phase.Busy,1,6),S("3",Phase.Unknown,1,7),S("2",Phase.Ready,1,8),S("1",Phase.Ask,1,9)))=="12345");
        Case("N04","FIXED","A reply you read in its own terminal is no longer announced","FIXED: only a click in Relay counted as read. Front tab plus keyboard or mouse use counts now.",
            ()=>Order.SeenInFront(new List<Session>{cart,b},"\u2733 Cart",cart.Since.AddSeconds(9))==cart);
        Case("N05","GUARD","A reply is not read when you are away, or when two sessions share the title","",
            ()=>Order.SeenInFront(new List<Session>{cart},"\u2733 Cart",cart.Since.AddMinutes(-4))==null&&Order.SeenInFront(new List<Session>{cart,S("Cart",Phase.Ready,1,12)},"Cart",DateTime.UtcNow)==null);
        Case("N06","FIXED","A label survives /clear in the same terminal","FIXED: labels use the process key, and they are saved to disk.",
            ()=>{var x=S("A",Phase.Busy,1,20);var y=x.Copy();y.Id=Id();return x.Key==y.Key;});
        Case("N07","GUARD","Screen text picks a clear winner or nobody","",
            ()=>Locate.Winner(new List<int>{0,88,10})==1&&Locate.Winner(new List<int>{90,85})==-1&&Locate.Winner(new List<int>{55,0})==-1&&Locate.Winner(new List<int>())==-1&&Locate.Score(new[]{"one"},new[]{"one"})==0);
        Case("N10","FIXED","The same screen matches after a split changes the line breaks","FIXED: the first version compared whole lines and lost split panes in the desktop test.",
            ()=>{string s=String.Join(" ",Enumerable.Range(0,40).Select(i=>"word"+i*7919));var wrapped=new StringBuilder();for(int i=0;i<s.Length;i+=29)wrapped.Append(s.Substring(i,Math.Min(29,s.Length-i))).Append("\n");
                 return Locate.Score(Locate.Pieces(s),Locate.Pieces(wrapped.ToString()))==100;});
        Case("N11","FIXED","A Codex error that recovers goes back to working from the same start","FIXED after review: an error stayed red until the turn ended, also when Codex tried again and went on.",
            ()=>{var t=DateTime.UtcNow.AddMinutes(-9);string i=Id(),go="{\"timestamp\":\""+t.AddMinutes(2).ToString("o")+"\",\"type\":\"response_item\",\"payload\":{\"type\":\"reasoning\"}}\n";
                 string start=Ev(t,"task_started")+Ev(t.AddMinutes(1),"error");
                 var back=new Reader().FromCodex(i,Head(i),start+go,t,null);
                 return back.State==Phase.Busy&&back.Since==t&&new Reader().FromCodex(i,Head(i),start+Ev(t.AddMinutes(1),"token_count")+Ev(t.AddMinutes(2),"task_complete"),t,null).State==Phase.Failed;});
        Case("N12","FIXED","One damaged Codex log does not hide the other chats","FIXED after review: one bad record stopped the read of every chat after it.",
            ()=>{var r=Fresh();var t=DateTime.UtcNow;
                 for(int n=0;n<3;n++){string i=Id();File.WriteAllText(LogFile(i,DateTime.Today),(n==1?Head(i).Replace("stock","\\stock").Replace("\\\\\\stock","\\\\\\qstock"):Head(i))+"\n"+Ev(t,"task_started"));}
                 var rows=r.Scan();return rows.Count==2&&r.Warning=="A Codex chat could not be read";});
        Case("N13","FIXED","The newest 60 labels are kept","FIXED after review: the old code could drop the label that you just typed.",
            ()=>{var l=new List<KeyValuePair<string,string>>();for(int n=0;n<70;n++)Order.Relabel(l,"k"+n,"v");Order.Relabel(l,"k20","new");Order.Relabel(l,"k21","");
                 return l.Count==59&&l.Last().Key=="k20"&&l.Last().Value=="new"&&l[0].Key=="k10";});
        Case("N14","FIXED","The headline counts a failure together with a question","FIXED after review: with one question and one failure it said 1 needs you.",
            ()=>{dock.Show(S("Cart",Phase.Ask,4,2),S("Feed",Phase.Failed,4,3));return dock.Headline()=="2 need you";});
        Case("N08","GUARD","A title match needs exactly one tab","",
            ()=>{var one=new Target{Title="\u25D0 Same"};return Locate.ByTitle(new List<Target>{one,new Target{Title="Same"}},"Same")==null&&Locate.ByTitle(new List<Target>{one},"\u25D1 Same")==one;});
        Case("N09","FIXED","Every row says its state, age, app and place to a screen reader","FIXED: two sessions with one name sounded the same.",
            ()=>{dock.Show(S("Checkout",Phase.Ask,4,2));return dock.SpokenRow()=="Checkout, Needs you, 4 minutes, Claude Code, web-shop";});
        Case("P01","NEW","Codex plan reads status counts, preserves them during work and resets on the next turn","",
            ()=>{var id=Id();var t=DateTime.UtcNow;var r=new Reader();
                string call="{\"timestamp\":\""+t.ToString("o")+"\",\"type\":\"response_item\",\"payload\":{\"type\":\"function_call\",\"name\":\"update_plan\",\"arguments\":\"{\\\"plan\\\":[{\\\"status\\\":\\\"completed\\\"},{\\\"status\\\":\\\"in_progress\\\"},{\\\"status\\\":\\\"pending\\\"}]}\"}}\n";
                var p=r.FromCodex(id,Head(id),Ev(t,"task_started")+call,t,null);
                var keep=r.FromCodex(id,Head(id),Ev(t,"item_completed"),t,p);
                var next=r.FromCodex(id,Head(id),Ev(t,"task_started"),t,keep);
                return p.Plan.Count=="1 / 3"&&keep.Plan==p.Plan&&next.Plan==null;});
        Case("P02","NEW","Claude counts task files, ignores deleted steps and rejects malformed data","",
            ()=>{var r=Fresh();string id=Id(),dir=Path.Combine(r.Claude,"tasks",id);Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"1.json"),"{\"status\":\"completed\"}");
                File.WriteAllText(Path.Combine(dir,"2.json"),"{\"status\":\"pending\"}");
                File.WriteAllText(Path.Combine(dir,"3.json"),"{\"status\":\"deleted\"}");
                var plans=new Plans();var count=plans.Claude(r.Claude,id);
                File.WriteAllText(Path.Combine(dir,"2.json"),"{");
                return count.Count=="1 / 2"&&plans.Claude(r.Claude,id)==null&&plans.Claude(r.Claude,"../")==null;});
        Case("P03","NEW","No plan is inferred from a regular activity event","",()=>{
            string id=Id();var t=DateTime.UtcNow;
            return new Reader().FromCodex(id,Head(id),Ev(t,"task_started")+Ev(t,"item_completed"),t,null).Plan==null;});
        Case("P04","NEW","Reject broken palettes","",()=>{try{Skin.Parse("[{}]");return false;}catch(FormatException){return true;}});
        Case("P05","NEW","A partial plan stays partial on a ready reply","",()=>{
            var item=S("Test",Phase.Ready,1,112);item.Plan=new Steps(3,7,"Codex plan");dock.Show(item);
            return dock.SpokenRow().Contains("3 of 7 steps");});
        dock.LoadTestStyles();
        var examples=new[]{S("Orders · Reconcile returns",Phase.Ask,3,13),S("Checkout · Guest payment",Phase.Ready,2,15,"Codex"),
            S("Catalog · Match supplier SKUs",Phase.Busy,11,14),S("Search · Check filters",Phase.Busy,7,16,"Codex"),
            S("Inventory · Export exceptions",Phase.Busy,4,17)};
        examples[0].Detail="Needs permission";examples[0].Plan=new Steps(3,5,"Claude task list");
        examples[1].Plan=new Steps(6,6,"Codex plan");examples[2].Plan=new Steps(9,12,"Claude task list");
        examples[3].Plan=new Steps(2,7,"Codex plan");
        dock.Show(examples);dock.Snapshot(Path.Combine(root,"ember.png"));
        dock.View(true,false);dock.Snapshot(Path.Combine(root,"small.png"));dock.View(false,false);
        Case("P06","NEW","All theme buttons, sizing, step validation, increment and automatic reset","",
            ()=>{dock.Inspect(root);return true;});
        Detect(dock);
        Stories(dock,root,exe);
        // Pictures for a person to look at. They prove nothing on their own.
        var demo=new[]{S("Checkout, guest payment",Phase.Ask,4,2),S("Update inventory sync",Phase.Ready,2,3,"Codex","stock-sync"),S("Supplier import",Phase.Failed,1,6,"Claude Code","imports"),
            S("Nightly price export",Phase.Unknown,9,5,"Codex","prices"),S("Search filter regression",Phase.Busy,13,4),S("Reconcile supplier SKUs",Phase.Idle,46,7,"Claude Code","imports")};
        demo[0].Detail="Needs permission";demo[3].Detail="Tool open, check it";
        Func<string,string> at=n=>Path.Combine(root,n+".png");
        dock.Show(demo);dock.Snapshot(at("list"));dock.View(false,true);dock.Snapshot(at("keys"));
        dock.View(true,false);dock.Snapshot(at("strip"));dock.Show();dock.Snapshot(at("strip-empty"));dock.View(false,false);dock.Snapshot(at("empty"));
        dock.Show(demo);dock.Menu();dock.Snapshot(at("menu"));dock.Home();
    }
#endif
}
}
