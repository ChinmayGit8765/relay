#if !BASELINE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Relay {
// Cases for 2.2: Previous, names, tickets, window place, themes. All logs are made up here.
internal partial class Dock {
    internal void Tell(Dictionary<string,Story> live,List<Story> closed){stories=live;earlier=closed;}
    internal void ShowTab(bool previous){past=previous;Render(true);}
    internal void OpenDetails(string key){if(!opened.Add(key))opened.Remove(key);Render(true);}
    internal void PinFor(Output o){Pin(o);}
    internal string RowTitle(){return visible[0].Title;}
    internal void SetLabel(string key,string text){Order.Relabel(labels,key,text);}
    internal string Themes(string json){ // writes themes.json, or deletes it for null
        if(json==null)File.Delete(themesPath);else{File.WriteAllText(themesPath,json);File.SetLastWriteTimeUtc(themesPath,DateTime.UtcNow.AddSeconds(themeTick++));}
        bool first=ReadStyles(false),again=ReadStyles(false);return styles.Length+"|"+(styleError==""?"ok":"error")+"|"+first+"|"+again;
    }
    static int themeTick=1;
}
internal static partial class Regressions {
    static string J(string s){return s.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\n","\\n");}
    static string Rec(string type,DateTime t,string rest){return "{\"type\":\""+type+"\","+rest+",\"timestamp\":\""+t.ToString("o")+"\"}\n";}
    static string Says(DateTime t,string text,string entry="cli"){
        return "{\"parentUuid\":\"x\",\"isSidechain\":false,\"type\":\"assistant\",\"message\":{\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\""+J(text)+"\"}]},\"timestamp\":\""+t.ToString("o")+"\",\"entrypoint\":\""+entry+"\",\"cwd\":\""+J(home)+"\"}\n";
    }
    static string Uses(DateTime t,string tool,string input){
        return "{\"parentUuid\":\"x\",\"isSidechain\":false,\"type\":\"assistant\",\"message\":{\"role\":\"assistant\",\"content\":[{\"type\":\"tool_use\",\"name\":\""+tool+"\",\"input\":{"+input+"}}]},\"timestamp\":\""+t.ToString("o")+"\",\"entrypoint\":\"cli\"}\n";
    }
    static string Title(string s){return "{\"type\":\"ai-title\",\"aiTitle\":\""+s+"\"}\n";}
    static string Asks(string s){return "{\"type\":\"last-prompt\",\"lastPrompt\":\""+J(s)+"\"}\n";}
    static string Recap(DateTime t,string s){return Rec("system",t,"\"subtype\":\"away_summary\",\"content\":\""+J(s)+"\"");}
    static string Edits(string file){return "{\"type\":\"file-history-delta\",\"trackingPath\":\""+J(file)+"\"}\n";}
    static readonly string home=Environment.GetEnvironmentVariable("USERPROFILE");
    static string Talks(string id,string text){
        string dir=Path.Combine(box,"claude","projects","C--lab");Directory.CreateDirectory(dir);string f=Path.Combine(dir,id+".jsonl");File.WriteAllText(f,text);return f;
    }
    static Story One(string text){var r=Fresh();string id=Id();Talks(id,text);return new Recall(r).Past(new string[0],DateTime.UtcNow.AddDays(-7),9).Single();}
    static double Light(string hex){var c=(Color)ColorConverter.ConvertFromString(hex);Func<byte,double> f=v=>{double x=v/255.0;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);};return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
    static double Contrast(string a,string b){double x=Light(a),y=Light(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}

    static void Stories(Dock dock,string root,string exe){
        var t=DateTime.UtcNow.AddMinutes(-40);var all=new[]{Phase.Ask};
        // ---- what happened ----
        Case("H01","NEW","The recap that Claude wrote is used until a newer reply exists","2.1 had no summary at all.",()=>{
            string first=Says(t,"Long reply.")+Recap(t.AddMinutes(1),"You fixed the cart. Next: deploy it.  (disable recaps in /config)");
            return One(first).Happened=="You fixed the cart. Next: deploy it."&&One(first+Says(t.AddMinutes(2),"Deployed.")).Happened=="Deployed.";});
        Case("H02","NEW","Links are found and named by what they are","2.1 kept no link.",()=>{
            var l=Talk.Links("See **http://localhost:5173/cart**, [PR](https://github.com/acme/shop/pull/42). Also https://me:secret@evil.example/x and <https://acme.example/docs>.");
            return String.Join(";",l.Select(o=>o.Kind+" "+o.Where))=="Demo http://localhost:5173/cart;Pull request https://github.com/acme/shop/pull/42;Link https://acme.example/docs";});
        Case("H03","NEW","Only files that still exist are listed, and no scratch files","",()=>{
            string real=Path.Combine(Path.GetDirectoryName(exe),"README.md");
            return String.Join(";",One(Edits(real)+Edits(real+".gone.md")+Edits(home+"\\AppData\\Local\\Temp\\a.py")+Says(t,"Done.")).Made.Select(o=>o.Label))=="README.md";});
        Case("H04","FIXED","Previous shows closed sessions only, newest first, without program runs","FIXED: the 2.1 drop-down put old Codex rows between the live rows, sorted them again, and never showed Claude.",()=>{
            var r=Fresh();string a=Id(),b=Id(),live=Id(),robot=Id();
            Talks(a,Title("Older")+Says(t,"A."));Talks(b,Title("Newer")+Says(t.AddMinutes(9),"B."));Talks(live,Says(t,"C."));Talks(robot,Says(t,"D.","sdk-py"));
            Talks(Id(),Says(t,"E.").Replace(J(home),J(home+"\\AppData\\Local\\Temp\\run1")));Talks(Id(),Title("Older")+Says(t,"A."));
            return String.Join(",",new Recall(r).Past(new[]{live},t.AddDays(-1),9).Select(s=>s.Title))=="Newer,Older";});
        Case("H05","NEW","New lines are added, a half line waits, and a shorter file is read again","",()=>{
            var r=Fresh();string id=Id(),f=Talks(id,Says(t,"One."));var recall=new Recall(r);Func<string> now=()=>recall.Read(f,id,true).Reply;
            if(now()!="One.")return false;string next=Says(t.AddMinutes(1),"Two.");
            File.AppendAllText(f,next.Substring(0,90));if(now()!="One.")return false;File.AppendAllText(f,next.Substring(90));if(now()!="Two.")return false;
            File.WriteAllText(f,Says(t,"3."));return now()=="3.";});
        Case("H06","NEW","A reply that is 3 MB back in the log is found","",()=>{
            var b=new StringBuilder(Title("Deep")+Says(t,"Far back."));string pad="{\"type\":\"progress\",\"x\":\""+new string('x',4000)+"\"}\n";for(int i=0;i<800;i++)b.Append(pad);
            var s=One(b.ToString());return s.Reply=="Far back."&&s.Title=="Deep";});
        Case("H07","NEW","A waiting row says what it waits for, and stops when you answer","2.1 said only Needs you.",()=>{
            string q=Says(t,"Hm.")+Uses(t,"AskUserQuestion","\"questions\":[{\"question\":\"Ship it now?\"}]");
            string tool=Says(t,"Hm.")+Uses(t,"mcp__shop__send-order","\"description\":\"Send order 7\"");
            string answer="{\"parentUuid\":\"x\",\"isSidechain\":false,\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"tool_result\",\"content\":\"ok\"}]}}\n";
            return One(q).Need=="Ship it now?"&&One(tool).Need=="Wants to use send-order: Send order 7"&&One(q+answer).Need=="";});
        Case("H08","NEW","Codex chats give their last message and changed files, and helper threads stay out","",()=>{
            var r=Fresh();string id=Id(),helper=Id(),real=Path.Combine(Path.GetDirectoryName(exe),"README.md");
            File.WriteAllText(LogFile(id,DateTime.Today),Head(id)+"\n"+Ev(t,"item_completed",",\"item\":{\"type\":\"FileChange\",\"changes\":{\""+J(real)+"\":{}}}")+Ev(t,"task_complete",",\"last_agent_message\":\"Stock is in step.\""));
            File.WriteAllText(LogFile(helper,DateTime.Today),Head(helper,",\"thread_source\":\"subagent\"")+"\n"+Ev(t,"task_complete",",\"last_agent_message\":\"x\""));
            var s=new Recall(r).Past(new string[0],t.AddDays(-1),9).Single();return s.Happened=="Stock is in step."&&!s.Claude&&s.Made.Single().Label=="README.md";});
        Case("H09","GUARD","Odd records and locked or missing logs do not stop the list","",()=>{
            var r=Fresh();string id=Id(),shut=Id();Talks(id,"not json at all, but long enough\n{\"type\":\"ai-title\",\"aiTitle\":7}\n[\n"+Says(t,"Fine."));
            using(new FileStream(Talks(shut,Says(t,"x")),FileMode.Open,FileAccess.Read,FileShare.None)){var recall=new Recall(r);
                return recall.Past(new string[0],t.AddDays(-1),9).Single().Reply=="Fine."&&recall.Live(new[]{new Session{Id=Id(),Host="Claude Code"}}).Count==0;}});
        // ---- names and tickets ----
        Case("N20","NEW","Names are Project · Objective, and only weak names are replaced","",()=>{
            var s=new Story{Title="Guest payment",Project="Shop",Asked="please add the size filter to search. thanks"};var bare=new Story{Project="Shop",Asked="please add the size filter to search. thanks"};
            return Talk.Name("Fix cart total",s)=="Shop · Fix cart total"&&Talk.Name("web-shop-4f",s)=="Shop · Guest payment"&&Talk.Name("New session",bare)=="Shop · Please add the size filter to search"&&
                Talk.Name("Shop cart",s)=="Shop cart"&&Talk.Name("Picking",null)=="Picking";});
        Case("N21","NEW","The project comes from the folder, or from the files that the session edits","Every real session here starts in the home folder, so the folder alone gives no project.",()=>
            Talk.Project("C:\\stock-sync",new string[0],home)=="Stock sync"&&Talk.Project(home,new[]{"C:\\shop\\a.cs","C:\\shop\\b.cs","C:\\other\\c.cs"},home)=="Shop"&&Talk.Project(home,new[]{home+"\\Cockpit\\a.cs"},home)=="Cockpit"&&Talk.Project(home,new[]{home+"\\notes.txt","C:\\Windows\\x\\y"},home)=="");
        Case("N22","FIXED","Your own name wins, also after the session closes","FIXED: a Claude name was lost when its terminal closed.",()=>{
            var x=S("Auto name",Phase.Busy,1,71);dock.Tell(new Dictionary<string,Story>{{x.Id,new Story{Project="Shop"}}},new List<Story>());
            dock.Show(x);bool auto=dock.RowTitle()=="Shop · Auto name";dock.SetLabel(x.Id,"Mine");dock.Show(x);bool mine=dock.RowTitle()=="Mine";dock.SetLabel(x.Id,"");dock.Tell(new Dictionary<string,Story>(),new List<Story>());return auto&&mine;});
        Case("N23","NEW","Tickets from four trackers are known, and look-alikes are not","2.1 offered a ticket draft for every session.",()=>
            Talk.Ticket("done in https://acme.atlassian.net/browse/SHOP-12.",false).EndsWith("SHOP-12")&&Talk.Ticket("https://linear.app/acme/issue/ENG-9/cart",false).EndsWith("ENG-9")&&Talk.Ticket("https://github.com/acme/shop/issues/7",false).EndsWith("/7")&&
            Talk.Ticket("https://dev.azure.com/acme/shop/_workitems/edit/31",false).EndsWith("/31")&&Talk.Ticket("please do SHOP-12 next",true)=="SHOP-12"&&Talk.Ticket("SHOP-12",false)==""&&Talk.Ticket("use UTF-8 and SHA-256",true)=="");
        Case("N24","FIXED","A finished task list does not show on new work","FIXED: an old 6 / 6 stayed on the row during the next task.",()=>{
            var r=Fresh();string id=Id(),dir=Path.Combine(r.Claude,"tasks",id);Directory.CreateDirectory(dir);string f=Path.Combine(dir,"1.json");File.WriteAllText(f,"{\"status\":\"completed\"}");File.SetLastWriteTimeUtc(f,t);
            var n=DateTime.UtcNow;return r.FromClaude(Rec(42,id,"busy",n,t,""),42,n,false).Plan==null&&r.FromClaude(Rec(42,id,"busy",t.AddMinutes(-1),t,""),42,n,false).Plan.Count=="1 / 1";});
        // ---- safe actions ----
        Case("A01","NEW","Continue builds one safe command, and a bad id is refused","",()=>{
            string id=Id();bool no=false;try{Switch.ResumeLine("C:\\a","x & calc","claude");}catch(ArgumentException){no=true;}
            return no&&Switch.ResumeLine("C:\\my shop;new","" +id,"C:\\b\\claude.exe")=="-d \"C:\\my shop\\;new\" \"C:\\b\\claude.exe\" --resume "+id&&Switch.ResumeLine("C:\\",id,"c").StartsWith("-d \"C:\\.\"");});
        Case("A02","NEW","A file that can run is shown in its folder, never started","",()=>Dock.Opens("a.md")&&Dock.Opens("a.PDF")&&new[]{"a.exe","a.ps1","a.cmd","a.js","a.lnk","a"}.All(f=>!Dock.Opens(f)));
        // ---- window ----
        Case("W01","FIXED","The window returns to its place after it opens near an edge","FIXED: opening moved the window up, and closing did not move it back.",()=>{
            var area=new Rect(0,0,1920,1040);var rest=new Rect(1500,960,306,70);var open=Dock.Fit(rest,new Size(424,700),area);
            var left=Dock.Fit(new Rect(20,30,306,70),new Size(424,700),area);
            return open.Bottom==1030&&open.Right==1806&&Dock.Fit(rest,new Size(306,70),area)==rest&&left.Left==20&&left.Top==30;});
        Case("W02","NEW","A new Relay stands on the taskbar and grows up, and on the upper half it grows down","2.2 opened over the buttons of the window behind it.",()=>{
            var area=new Rect(0,0,1920,1040);var open=Dock.Fit(new Rect(1496,980,424,60),new Size(424,560),area);var high=Dock.Fit(new Rect(900,100,306,70),new Size(424,560),area);
            return open.Bottom==1040&&open.Right==1920&&high.Top==100;});
        Case("W03","NEW","Relay goes to the edge when you let go near it, and stays where it is elsewhere","",()=>{
            var area=new Rect(0,0,1920,1040);var free=new Rect(700,300,306,70);
            return Dock.Snap(new Rect(1600,962,306,70),area)==new Rect(1614,970,306,70)&&Dock.Snap(new Rect(-40,9,306,70),area)==new Rect(0,0,306,70)&&Dock.Snap(free,area)==free;});
        Case("W04","NEW","The size goes up and down in steps, stops at both ends, and 0 is the normal size","",()=>{
            dock.Home();double up=dock.WideAt(1);dock.Options();double most=0,least=0;for(int i=0;i<9;i++)most=dock.WideAt(1);for(int i=0;i<9;i++)least=dock.WideAt(-1);
            double normal=dock.WideAt(0);dock.Home();return up==466&&most==636&&least==339&&normal==424;});
        // ---- themes ----
        string good=File.ReadAllText(Path.Combine(root,"themes.json"));
        Case("T01","FIXED","Two themes with no file, a broken file keeps them, and a repaired file loads","FIXED: without the file there was one theme and an error. A broken file was read again every 2 seconds.",()=>{
            string none=dock.Themes(null),broken=dock.Themes("[{]"),back=dock.Themes(good);
            return none=="2|ok|True|False"&&broken=="2|error|True|False"&&back=="2|ok|True|False";});
        Case("T02","GUARD","Text in each theme has a contrast of 4.5 or more, also under the pointer","",()=>{
            var low=Skin.Parse(good).SelectMany(s=>new[]{s.Text,s.Muted,s.Metal,s.Waiting,s.Working,s.Ready,s.Failed}.SelectMany(c=>new[]{Contrast(c,s.Background),Contrast(c,s.Panel)})).Min();
            if(low<4.5)throw new Exception("lowest is "+low.ToString("0.0"));return true;});
        Case("T03","NEW","The look follows Windows until you choose one, and an old theme name follows Windows","",()=>{
            var both=Skin.Parse(good);return Dock.Choose(both,Skin.Windows,true).Name=="Light"&&Dock.Choose(both,Skin.Windows,false).Name=="Dark"&&Dock.Choose(both,"Ember",false).Name=="Dark"&&Dock.Choose(both,"Light",false).Name=="Light";});
        Pictures(dock,root);
    }
    static void Pictures(Dock dock,string root){
        var now=DateTime.UtcNow;Func<string,string> at=n=>Path.Combine(root,n+".png");
        Func<string,string,string,string,int,bool,Story> story=(title,project,asked,said,hours,claude)=>new Story{Id=Id(),Title=title,Project=project,Asked=asked,Reply=said,Last=now.AddHours(-hours),ReplyAt=now,Claude=claude,Folder="C:\\lab"};
        var rows=new[]{S("Guest payment",Phase.Ask,3,13),S("Match supplier SKUs",Phase.Ready,2,15,"Codex"),S("Size filter",Phase.Busy,11,14),S("Export exceptions for every warehouse in the region",Phase.Idle,44,17)};
        rows[0].Detail="Needs permission";rows[2].Plan=new Steps(5,8,"Claude task list");
        var live=rows.ToDictionary(x=>x.Id,x=>story("","Shop","Add the size filter to search and keep the old links working","The export runs. 12 of 480 lines need a warehouse code, and the list is in the report.",0,x.Claude));
        live[rows[0].Id].Need="Run the payment tests against the staging copy?";
        var made=new List<Output>{new Output{Kind="Demo",Label="localhost:5173/returns",Where="http://localhost:5173/returns"},new Output{Kind="Pull request",Label="#42  github.com",Where="https://github.com/acme/shop/pull/42"},new Output{Kind="File",Label="returns-report.md",Where="C:\\lab\\returns-report.md"}};
        var closed=new List<Story>{story("Reconcile returns","Orders","Check the June returns against the ledger","June returns match the ledger. Three orders had a double refund, and they are in the report. Next: send the list to the store team.",2,true),
            story("Nightly price export","Prices","Why did the export stop?","The export stopped because the key expired. It runs again now.",5,false),story("Supplier import","Stock","","Import is done for 3 of 4 suppliers.",30,true),story("Cart total rounding","Shop","","The total now rounds once, at the end.",55,true)};
        closed[0].Made=made;live[rows[1].Id].Made=made;
        dock.Tell(live,closed);
        foreach(string theme in new[]{"Light","Dark"}){
            dock.Pick(theme);dock.ShowTab(false);dock.Show(rows);dock.Snapshot(at("now-"+theme.ToLower()));
            dock.OpenDetails(rows[1].Key);dock.Snapshot(at("details-"+theme.ToLower()));dock.OpenDetails(rows[1].Key);
            dock.ShowTab(true);dock.OpenDetails(closed[0].Id);dock.Snapshot(at("previous-"+theme.ToLower()));dock.OpenDetails(closed[0].Id);dock.ShowTab(false);
            dock.View(true,false);dock.Snapshot(at("strip-"+theme.ToLower()));dock.View(false,false);
        }
        dock.Pick("Light");dock.OpenDetails(rows[0].Key);dock.Snapshot(at("details-waiting"));dock.OpenDetails(rows[0].Key);
        dock.ShowTab(true);dock.PinFor(made[0]);dock.PinFor(made[2]);dock.Snapshot(at("previous-pinned"));dock.PinFor(made[0]);dock.PinFor(made[2]);
        dock.Tell(live,new List<Story>());dock.ShowTab(true);dock.Snapshot(at("previous-empty"));dock.ShowTab(false);
        var many=Enumerable.Range(1,16).Select(i=>S("Task number "+i,i%3==0?Phase.Busy:Phase.Idle,i,200+i)).ToArray();dock.Show(many);dock.Snapshot(at("many"));
        dock.Show(rows);dock.Menu();dock.Snapshot(at("row-menu"));dock.Home();dock.Options();dock.Snapshot(at("options"));dock.Home();
        dock.WideAt(1);dock.WideAt(1);dock.Snapshot(at("size-125"));dock.WideAt(0);dock.WideAt(-1);dock.WideAt(-1);dock.Snapshot(at("size-80"));dock.WideAt(0);
        dock.Tell(new Dictionary<string,Story>(),new List<Story>());
    }
}
}
#endif
