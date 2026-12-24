#if !BASELINE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Relay {
// Cases for 2.3: apps and tools of Claude, GPT, Antigravity, Gemini and Grok. The shapes come from a real PC, the words are made up.
internal static partial class Regressions {
    static Proc Pr(int pid,int parent,string name,string path="",string line=""){return new Proc{Pid=pid,Parent=parent,Name=name,Path=path,Line=line,Born=1000+pid};}
    static string At(DateTime t){return t.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");}
    static string Agy(DateTime t,string type,string status="DONE",string more=""){return "{\"step_index\":1,\"source\":\"MODEL\",\"type\":\""+type+"\",\"status\":\""+status+"\",\"created_at\":\""+At(t)+"\""+more+"}\n";}
    static string Gk(DateTime t,string type,string more=""){return "{\"ts\":\""+At(t)+"\",\"type\":\""+type+"\""+more+"}\n";}
    static string Gm(DateTime t,string type,string content,string more=""){return "{\"id\":\"a\",\"timestamp\":\""+At(t)+"\",\"type\":\""+type+"\",\"content\":"+content+more+"}\n";}
    static void Put(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,text);}
    static World Runs(string host,params Proc[] list){var w=new World();if(list.Length>0)w.Tools[host]=list.ToList();else w.Open[host]=DateTime.UtcNow.AddHours(-3);return w;}
    static Reader With(World w){var r=Fresh();r.Look=()=>w;r.Others.GeminiHome=Path.Combine(box,"gemini");r.Others.GrokHome=Path.Combine(box,"grok");return r;}
    static Proc Self(int hours){using(var p=Process.GetCurrentProcess())return new Proc{Pid=p.Id,Name="x",Born=DateTime.UtcNow.AddHours(-hours).ToFileTimeUtc()};}
    static string Brain(string app,string id){return Path.Combine(box,"gemini",app,"brain",id,".system_generated","logs","transcript.jsonl");}

    static void Detect(Dock dock){
        var t=DateTime.UtcNow.AddMinutes(-3);t=new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerSecond,DateTimeKind.Utc);
        const string npm="C:\\u\\AppData\\Roaming\\npm\\node_modules\\",store="C:\\Program Files\\WindowsApps\\";
        // ---- what runs ----
        Case("D01","NEW","Each command-line tool is known, and its app and helpers are not taken for it","2.2 knew Claude Code and Codex records only.",()=>{
            var all=new[]{Pr(1,0,"powershell"),
                Pr(10,1,"claude",npm+"@anthropic-ai\\claude-code\\bin\\claude.exe","claude"),Pr(11,10,"claude",npm+"@anthropic-ai\\claude-code\\bin\\claude.exe","claude --ant-search-server"),
                Pr(12,0,"claude",store+"Claude_19.1_x64__p\\app\\claude.exe","claude.exe"),Pr(13,12,"claude","C:\\u\\AppData\\Roaming\\Claude\\claude-code\\2.1\\h\\claude.exe","claude.exe --verbose"),
                Pr(20,0,"ChatGPT",store+"OpenAI.Codex_26\\app\\ChatGPT.exe"),Pr(21,20,"codex",store+"OpenAI.Codex_26\\app\\resources\\codex.exe","codex.exe app-server"),
                Pr(22,20,"node","C:\\n\\node.exe"),Pr(23,22,"codex","C:\\copy\\codex.exe","codex --remote x"),
                Pr(24,1,"node","C:\\n\\node.exe","node "+npm+"@openai\\codex\\bin\\codex.js"),Pr(25,24,"codex",npm+"@openai\\codex\\vendor\\codex.exe","\"C:\\a b\\codex.exe\""),Pr(26,1,"codex","C:\\c\\codex.exe","codex app-server"),
                Pr(30,1,"agy","C:\\w\\agy.exe","agy"),Pr(40,1,"grok","C:\\u\\.grok\\bin\\grok.exe","grok"),Pr(41,999,"grok","C:\\u\\.grok\\bin\\grok.exe","grok.exe update --trigger"),
                Pr(50,1,"node","C:\\n\\node.exe","\"C:\\n\\node.exe\" --no-warnings \""+npm+"@google\\gemini-cli\\bundle\\gemini.js\""),Pr(51,50,"node","C:\\n\\node.exe","node "+npm+"@google\\gemini-cli\\bundle\\gemini.js"),
                Pr(60,1,"node","C:\\n\\node.exe","node C:\\t\\test.js claude gemini "+npm+"@google\\gemini-cli\\x.js")}.ToDictionary(p=>p.Pid);
            string got=String.Join(";",all.Values.Select(p=>new{p.Pid,Host=Apps.Tool(p,i=>all.ContainsKey(i)?all[i]:null)}).Where(x=>x.Host!=null).Select(x=>x.Pid+" "+x.Host));
            if(got!="10 Claude Code;25 Codex CLI;30 Antigravity CLI;40 Grok CLI;50 Gemini CLI")throw new Exception(got);return true;});
        Case("D02","NEW","Each app is known by its window, also an installed web app, and a browser tab or a console is not an app","",()=>
            Apps.App("claude","Chrome_WidgetWin_1","Fix cart")=="Claude app"&&Apps.App("ChatGPT","Chrome_WidgetWin_1","ChatGPT")=="ChatGPT"&&Apps.App("Antigravity","Chrome_WidgetWin_1","shop")=="Antigravity"&&
            Apps.App("Gemini","Chrome_WidgetWin_1","Gemini")=="Gemini app"&&Apps.App("msedge","Chrome_WidgetWin_1","Grok")=="Grok app"&&Apps.App("chrome","Chrome_WidgetWin_1","Grok - Google Chrome")==null&&
            Apps.App("chrome","Chrome_WidgetWin_1","How Claude works")==null&&Apps.App("claude","ConsoleWindowClass","claude")==null&&Apps.App("explorer","CabinetWClass","Claude")==null);
        Case("D03","NEW","An open app has one row at once, and its own session replaces that row","",()=>{
            var w=Runs("Antigravity");w.Open["Gemini app"]=t;w.Open["ChatGPT"]=t;w.Open["Claude app"]=t;w.Open["Grok app"]=t;var r=With(w);
            var first=r.Scan();if(first.Count!=5||!first.All(x=>x.Open&&x.Label=="Open")||dock.Show(first.ToArray()).Count!=5||dock.SpokenRow().Split(',').Length!=4)throw new Exception(first.Count+" rows");
            Put(Brain("antigravity",Id()),Agy(t,"USER_INPUT","DONE",",\"content\":\"<USER_REQUEST>\\nAdd a filter\\n</USER_REQUEST><ADDITIONAL_METADATA>x</ADDITIONAL_METADATA>\""));
            r=With(w);string f=Brain("antigravity",Id());Put(f,Agy(t,"USER_INPUT","DONE",",\"content\":\"<USER_REQUEST>\\nAdd a filter\\n</USER_REQUEST><ADDITIONAL_METADATA>x</ADDITIONAL_METADATA>\""));
            var rows=r.Scan();var x1=rows.Single(x=>x.Host=="Antigravity");return rows.Count==5&&!x1.Open&&x1.State==Phase.Busy&&x1.Name=="Add a filter"&&x1.Since==t;});
        Case("D04","NEW","An open tool has a row before its first message, with the process that leads to its tab","",()=>{
            var rows=With(Runs("Gemini CLI",Self(1))).Scan();return rows.Single().Open&&rows[0].Pid>0&&rows[0].Terminal&&rows[0].Host=="Gemini CLI";});
        // ---- Claude ----
        Case("D05","FIXED","A session of the Claude app is not taken for a terminal","FIXED: Relay looked for a terminal tab that does not exist.",()=>{
            string rec=Rec(42,Id(),"busy",t,t,"");Func<string,Session> read=s=>new Reader().FromClaude(s,42,t,false);
            var app=read(rec.Replace("\"kind\"","\"entrypoint\":\"claude-desktop\",\"kind\""));var cli=read(rec.Replace("\"kind\"","\"entrypoint\":\"cli\",\"kind\""));
            return app.Host=="Claude app"&&!app.Terminal&&app.Claude&&cli.Host=="Claude Code"&&cli.Terminal&&read(rec.Replace("\"kind\"","\"spare\":true,\"kind\""))==null;});
        Case("D06","FIXED","Claude at its prompt with a background command shows its reply","FIXED: the status shell was unknown, so Relay said Quiet, check it.",()=>{
            var r=new Reader();string id=Id();r.FromClaude(Rec(42,id,"busy",t,t.AddHours(-1),""),42,t,false);return r.FromClaude(Rec(42,id,"shell",t.AddMinutes(1),t.AddHours(-1),""),42,t,false).State==Phase.Ready;});
        // ---- GPT ----
        Case("D07","FIXED","A new Codex chat without a message is idle","FIXED: it said Quiet, check it, for an hour.",()=>{
            string id=Id(),head=Head(id,",\"originator\":\"Codex Desktop\"");var x=new Reader().FromCodex(id,head,head+"\n",t,null);
            return x.State==Phase.Idle&&x.Host=="ChatGPT"&&x.Codex&&!x.Terminal&&new Reader().FromCodex(id,head,head+"\n"+Ev(t,"task_started"),t,null).State==Phase.Busy;});
        // ---- Antigravity ----
        Case("D08","NEW","Antigravity: a tool call is work, an answer without one is a reply, a failed step is not a failed turn","",()=>{
            string ask=Agy(t,"USER_INPUT"),call=Agy(t.AddSeconds(5),"PLANNER_RESPONSE","DONE",",\"tool_calls\":[{\"name\":\"run\"}]"),bad=Agy(t.AddSeconds(9),"GENERIC","ERROR"),old=Agy(t.AddSeconds(9),"GENERIC","RUNNING"),end=Agy(t.AddSeconds(20),"PLANNER_RESPONSE","DONE",",\"content\":\"Done.\"");
            Func<string,Session> read=s=>Agents.Antigravity(Id(),"Antigravity",s,t);
            var open=read(ask+call);var done=read(ask+call+old+call+bad+end+Agy(t.AddSeconds(21),"SYSTEM_MESSAGE"));
            return open.State==Phase.Busy&&open.Since==t&&open.OpenTools==1&&read(ask+call+bad).State==Phase.Busy&&done.State==Phase.Ready&&done.Since==t.AddSeconds(20)&&done.Told.Reply=="Done."&&read(ask+Agy(t,"ERROR_MESSAGE")).State==Phase.Failed;});
        Case("D09","NEW","An Antigravity CLI session shows while its process runs, and an old presence file proves nothing","",()=>{
            string id=Id(),closed=Id();var p=Self(1);var w=Runs("Antigravity CLI",p);var r=With(w);
            foreach(var i in new[]{id,closed}){Put(Brain("antigravity-cli",i),Agy(t,"USER_INPUT"));Put(Path.Combine(box,"gemini","antigravity-cli","presence",i+".lock"),"");}
            w.Holders=f=>f.Contains(id)?new[]{p.Pid}:new int[0];
            var x=r.Scan().Single();if(x.Id!=id||x.Pid!=p.Pid||!x.Live)return false;
            w.Tools.Clear();return r.Scan().Count==0;});
        Case("D10","NEW","Antigravity folder names become Windows paths","",()=>Summary.Place("[\"file:///c%3A/lab/my%20shop\"]")=="C:\\lab\\my shop"&&Summary.Place("[\"file:///C:/lab\"]")=="C:\\lab"&&Summary.Place("")=="");
        // ---- Grok ----
        Case("D11","NEW","Grok: a permission that waits two seconds needs you, a quick one does not","",()=>{
            var n=DateTime.UtcNow;string go=Gk(t,"turn_started"),tool=Gk(t,"tool_started"),ask=Gk(n.AddSeconds(-9),"permission_requested"),yes=Gk(n.AddSeconds(-8),"permission_resolved");
            Func<string,Session> read=s=>Agents.Now(Agents.Grok(Id(),s,n),n);
            return read(go+tool+ask).State==Phase.Ask&&read(go+tool+ask).Label=="Needs permission"&&read(go+tool+Gk(n,"permission_requested")).State==Phase.Busy&&read(go+tool+ask+yes).State==Phase.Busy&&read(go+tool+ask+ask+yes).State==Phase.Ask&&
                read(go+Gk(t,"turn_ended",",\"outcome\":\"completed\"")).State==Phase.Ready&&read(go+ask+Gk(n,"turn_ended",",\"outcome\":\"cancelled\"")).State==Phase.Paused&&read(go+Gk(t,"turn_ended",",\"outcome\":\"error\"")).State==Phase.Failed;});
        Case("D12","NEW","Grok sessions come from its list, and a line with a dead or reused process stays out","",()=>{
            string id=Id();var p=Self(1);var r=With(Runs("Grok CLI",p));string home=Path.Combine(box,"grok");
            Func<string,int,DateTime,string> line=(i,pid,at)=>"{\"session_id\":\""+i+"\",\"pid\":"+pid+",\"cwd\":\"C:\\\\lab\\\\shop\",\"opened_at\":\""+At(at)+"\"}";
            Put(Path.Combine(home,"active_sessions.json"),"["+line(id,p.Pid,t)+","+line(Id(),999999,t)+","+line(Id(),p.Pid,t.AddDays(-9))+"]");
            string dir=Path.Combine(home,"sessions","C%3A%5Clab%5Cshop",id);Put(Path.Combine(dir,"events.jsonl"),Gk(t,"turn_started"));Put(Path.Combine(dir,"summary.json"),"{\"generated_title\":\"Fix stock\"}");
            var x=r.Scan().Single();return x.Id==id&&x.Name=="Fix stock"&&x.State==Phase.Busy&&x.Folder=="C:\\lab\\shop"&&x.Live;});
        // ---- Gemini ----
        Case("D13","NEW","Gemini CLI: a request is work, an answer is a reply, a tool call is not the end","The answer records follow the Gemini CLI source. This PC has none.",()=>{
            string ask=Gm(t,"user","[{\"text\":\"Sort the list\"}]"),say=Gm(t.AddSeconds(4),"gemini","\"Sorted.\"");Func<string,Session> read=s=>Agents.Gemini("s",s,t);
            string head="{\"sessionId\":\"x\",\"projectHash\":\"y\",\"startTime\":\""+At(t)+"\"}\n",set="{\"$set\":{\"lastUpdated\":\""+At(t)+"\"}}\n";
            return read(head+ask+set).State==Phase.Busy&&read(head+ask+set).Told.Asked=="Sort the list"&&read(head+ask+say+set).State==Phase.Ready&&read(ask+Gm(t,"gemini","\"Let me look.\"",",\"toolCalls\":[{\"id\":\"1\"}]")).State==Phase.Busy&&
                read(ask+Gm(t,"info","\"Request cancelled.\"")).State==Phase.Paused&&read(ask+Gm(t,"error","\"No quota\"")).State==Phase.Failed&&read(head).State==Phase.Idle&&
                read(head+Gm(t,"user","[{\"text\":\"<session_context>\\nToday\\n</session_context>\"}]")+set).State==Phase.Idle;});
        // ---- which process ----
        Case("D14","NEW","With two tools open and no proof, Relay does not guess the process","",()=>{
            var a=Self(2);var b=new Proc{Pid=a.Pid+1,Born=a.Born};Func<Session> s=()=>new Session{Id=Id(),Host="Codex CLI",Changed=t,Since=t};
            var two=Agents.Attach(new List<Session>{s(),s()},new List<Proc>{a,b},f=>new int[0],true);var one=Agents.Attach(new List<Session>{s()},new List<Proc>{a},f=>new int[0],true);
            return two.Count==2&&two.All(x=>x.Pid==0)&&one[0].Pid==a.Pid;});
        // ---- work that must not repeat ----
        Case("C01","FIXED","A Codex log of today is listed once","FIXED: two forms of one path listed it twice, and Relay read it again every 25 seconds.",()=>{
            var r=Fresh();string id=Id();File.WriteAllText(LogFile(id,DateTime.Today),Head(id)+"\n"+Ev(t,"task_started"));
            return r.Scan().Count==1&&r.Known==1&&r.Scan().Count==1&&r.Known==1;});
        Case("C02","FIXED","A session without a log does not start a search at each look","FIXED: one old session made Relay search all folders about nine times a minute.",()=>{
            var r=Fresh();var recall=new Recall(r);var x=new Session{Id=Id(),Host="Claude Code"};for(int i=0;i<5;i++)recall.Live(new[]{x});return recall.Misses==1;});
        // ---- the real calls, on this PC ----
        Case("D15","NEW","Windows tells which process holds a file, and lists processes with their command lines","",()=>{
            string f=Path.Combine(box,"held.txt");Directory.CreateDirectory(box);int me;using(var p=Process.GetCurrentProcess())me=p.Id;
            using(new FileStream(f,FileMode.Create,FileAccess.Write,FileShare.ReadWrite))if(!Apps.Holders(f).Contains(me))throw new Exception("no holder");
            var all=Apps.Processes();return all.ContainsKey(me)&&all.Values.Any(p=>p.Name=="claude"&&p.Line.Contains("Lab quiet")&&p.Path!=""&&p.Parent==me);});
        Case("D16","NEW","The Antigravity list of conversations gives titles and hides helpers, and no file is left next to it","",()=>{
            string f=Path.Combine(box,"my list","conversation_summaries.db");Directory.CreateDirectory(Path.GetDirectoryName(f));
            TestList.Make(f,"CREATE TABLE conversation_summaries(conversation_id TEXT,title TEXT,workspace_uris TEXT,nesting_depth INT,last_modified_time TEXT);INSERT INTO conversation_summaries VALUES('a','Größe','[\"file:///c%3A/shop\"]',0,'2'),('b','Helper','',1,'1');");
            var s=Summary.Read(f,DateTime.UtcNow);return s.Count==2&&s["a"].Title=="Größe"&&s["a"].Folder=="C:\\shop"&&!s["a"].Child&&s["b"].Child&&Directory.GetFiles(Path.GetDirectoryName(f)).Length==1;});
    }
}
internal static class TestList {
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.StdCall)]static extern int sqlite3_open16([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]string f,out IntPtr db);
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.StdCall)]static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr a,IntPtr b,IntPtr c);
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.StdCall)]static extern int sqlite3_close(IntPtr db);
    internal static void Make(string file,string sql){
        IntPtr db;if(sqlite3_open16(file,out db)!=0)throw new Exception("no database");
        try{if(sqlite3_exec(db,System.Text.Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)!=0)throw new Exception("no table");}finally{sqlite3_close(db);}
    }
}
}
#endif
