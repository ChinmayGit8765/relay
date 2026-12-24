using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Relay {
// Antigravity, Gemini CLI and Grok CLI records -> Session rows. Also one row for each open app or tool that has no session to show.
internal sealed class Agents {
    internal string GeminiHome=Reader.Home("RELAY_GEMINI_HOME",".gemini"),GrokHome=Reader.Home("GROK_HOME",".grok");
    static readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=8<<20,RecursionLimit=64};
    static readonly TimeSpan prompt=TimeSpan.FromSeconds(2); // tools that need no answer resolve their permission sooner than this

    // ---- small readers ----
    static Dictionary<string,object> Row(string line){try{return line.Length<3?null:js.Deserialize<Dictionary<string,object>>(line);}catch{return null;}}
    static string Get(IDictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as string??"":"";}
    static IDictionary<string,object> Sub(IDictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as IDictionary<string,object>:null;}
    static int Count(IDictionary<string,object> d,string k){object v;var l=d!=null&&d.TryGetValue(k,out v)?v as ICollection:null;return l==null?0:l.Count;}
    static DateTime Time(string t){DateTime at;return DateTime.TryParse(t,null,System.Globalization.DateTimeStyles.RoundtripKind,out at)?at.ToUniversalTime():DateTime.MinValue;}
    static string Words(IDictionary<string,object> d,string k){
        object v;if(d==null||!d.TryGetValue(k,out v))return "";
        var parts=v as IList;return parts==null?v as string??"":String.Join(" ",parts.OfType<IDictionary<string,object>>().Select(p=>Get(p,"text")));
    }
    static void Turn(Session x,Phase to,DateTime at){if(x.State==to&&to==Phase.Busy)return;x.State=to;x.Since=at;x.AskAt=DateTime.MinValue;if(to!=Phase.Busy)x.OpenTools=0;}
    static void Begin(Session x,DateTime at){x.State=Phase.Busy;x.Since=at;x.OpenTools=0;x.AskAt=DateTime.MinValue;}
    static Session New(string id,string host,DateTime changed){return new Session{Id=id,Host=host,Name="",Folder="",State=Phase.Idle,Since=changed,Changed=changed,Told=new Story{Id=id}};}
    static void Say(Session x,string text,DateTime at){if(text.Trim()=="")return;x.Told.Reply=text.Length>6000?text.Substring(0,6000):text;x.Told.ReplyAt=at;}
    static void Ask(Session x,string text){string t=Talk.Plain(text);if(t!=""&&!t.StartsWith("/"))x.Told.Asked=Talk.Cut(t,200);}

    // ---- one log each, pure text rules ----
    static readonly Regex request=new Regex(@"<USER_REQUEST>(.*?)(</USER_REQUEST>|$)",RegexOptions.Singleline|RegexOptions.Compiled);
    // An answer without a tool call ends the turn. A failed tool step does not: the agent reads the error and goes on.
    internal static Session Antigravity(string id,string host,string text,DateTime changed){
        var x=New(id,host,changed);DateTime last=DateTime.MinValue;
        foreach(var line in text.Split('\n')){
            var d=Row(line);if(d==null)continue;
            string type=Get(d,"type"),status=Get(d,"status");DateTime at=Time(Get(d,"created_at"));
            if(at==DateTime.MinValue)at=last==DateTime.MinValue?changed:last;
            last=at;
            switch(type){
                case "USER_INPUT":Begin(x,at);var m=request.Match(Get(d,"content"));Ask(x,m.Success?m.Groups[1].Value:Get(d,"content"));break;
                case "PLANNER_RESPONSE":
                    Say(x,Get(d,"content"),at);int calls=Count(d,"tool_calls");
                    if(status=="ERROR")Turn(x,Phase.Failed,at);
                    else if(calls>0||status=="RUNNING"){Turn(x,Phase.Busy,at);x.OpenTools=calls;}
                    else Turn(x,Phase.Ready,at);
                    break;
                case "ERROR_MESSAGE":Turn(x,Phase.Failed,at);break;
                case "":case "CHECKPOINT":case "SYSTEM_MESSAGE":case "EPHEMERAL_MESSAGE":case "CONVERSATION_HISTORY":break;
                default:if(x.State!=Phase.Ready)Turn(x,Phase.Busy,at);if(status!="RUNNING")x.OpenTools=Math.Max(0,x.OpenTools-1);break;
            }
        }
        if(last!=DateTime.MinValue)x.Changed=last;
        return x;
    }
    internal static Session Gemini(string id,string text,DateTime changed){
        var x=New(id,Apps.GeminiCli,changed);DateTime last=DateTime.MinValue;
        foreach(var line in text.Split('\n')){
            var d=Row(line);string type=Get(d,"type");if(type=="")continue;
            DateTime at=Time(Get(d,"timestamp"));if(at==DateTime.MinValue)continue;
            last=at;string said=Words(d,"content");
            switch(type){
                case "user":if(said.TrimStart().StartsWith("<session_context>"))break; // Gemini writes this at its start, not the person
                    Begin(x,at);Ask(x,said);break;
                case "gemini":Say(x,said,at);int calls=Count(d,"toolCalls");Turn(x,calls>0||said.Trim()==""?Phase.Busy:Phase.Ready,at);break;
                case "error":Turn(x,Phase.Failed,at);break;
                case "info":if(x.State==Phase.Busy&&said.IndexOf("cancel",StringComparison.OrdinalIgnoreCase)>=0)Turn(x,Phase.Paused,at);break;
            }
        }
        if(last!=DateTime.MinValue)x.Changed=last;
        return x;
    }
    static readonly Regex mark=new Regex("^\\{\"ts\":\"([^\"]+)\",\"type\":\"([a-z_]+)\"",RegexOptions.Compiled);
    internal static Session Grok(string id,string text,DateTime changed){
        var x=New(id,Apps.GrokCli,changed);DateTime last=DateTime.MinValue;int asks=0;
        foreach(var line in text.Split('\n')){
            string type,when;Dictionary<string,object> d=null;var m=mark.Match(line);
            if(m.Success){when=m.Groups[1].Value;type=m.Groups[2].Value;}else{d=Row(line);when=Get(d,"ts");type=Get(d,"type");}
            DateTime at=Time(when);if(at==DateTime.MinValue||type=="")continue;
            last=at;
            switch(type){
                case "turn_started":Begin(x,at);asks=0;break;
                case "turn_ended":string how=Get(d??Row(line),"outcome");asks=0;
                    Turn(x,how=="completed"?Phase.Ready:how=="cancelled"?Phase.Paused:Phase.Failed,at);break;
                case "permission_requested":asks++;x.AskAt=at;break;
                case "permission_resolved":asks=Math.Max(0,asks-1);if(asks==0)x.AskAt=DateTime.MinValue;break;
                case "tool_started":x.OpenTools++;break;
                case "tool_completed":x.OpenTools=Math.Max(0,x.OpenTools-1);break;
            }
            // Work with no turn start in view.
            if(x.State==Phase.Idle&&type!="turn_ended"&&(type.StartsWith("tool_")||type=="phase_changed"||type=="loop_started")){x.State=Phase.Busy;x.Since=at;}
        }
        if(last!=DateTime.MinValue)x.Changed=last;
        return x;
    }
    // Rules that need the clock: a prompt that nobody answered, then silence.
    internal static Session Now(Session raw,DateTime now){
        if(raw==null)return null;
        var x=raw.Copy();
        if(x.State==Phase.Busy&&x.AskAt!=DateTime.MinValue){
            if(now-x.AskAt>prompt){x.State=Phase.Ask;x.Detail="Needs permission";x.Since=x.AskAt;}
            return x;
        }
        return Reader.Age(x,now);
    }

    // ---- files ----
    sealed class Log{public long Length=-1;public Session Raw;}
    readonly Dictionary<string,Log> logs=new Dictionary<string,Log>();
    readonly Dictionary<string,KeyValuePair<DateTime,List<string>>> lists=new Dictionary<string,KeyValuePair<DateTime,List<string>>>();
    // The file list is made again every 15 seconds, and only while the app or the tool runs.
    List<string> Files(string root,DateTime now,Func<IEnumerable<string>> find){
        KeyValuePair<DateTime,List<string>> l;
        if(!lists.TryGetValue(root,out l)||now>=l.Key||l.Key-now>TimeSpan.FromMinutes(1)){
            var found=!Directory.Exists(root)?new List<string>():find().Where(f=>File.Exists(f)&&now-File.GetLastWriteTimeUtc(f)<Reader.Window)
                .OrderByDescending(File.GetLastWriteTimeUtc).Take(40).ToList();
            lists[root]=l=new KeyValuePair<DateTime,List<string>>(now.AddSeconds(15),found);
        }
        return l.Value;
    }
    // start: text of a record that begins a turn. The read goes further back until one is in view.
    Session Read(string file,string start,Func<string,DateTime,Session> parse){
        Log log;if(!logs.TryGetValue(file,out log)){if(logs.Count>300)logs.Clear();logs[file]=log=new Log();}
        try{
            long length=new FileInfo(file).Length;
            if(length==log.Length)return log.Raw;
            string text="";
            for(int size=256<<10;;size*=4){
                text=Reader.Chunk(file,size,true);
                if(size>=length||size>=4<<20||text.Contains(start))break;
            }
            int end=text.LastIndexOf('\n');
            log.Raw=parse(end<0?"":text.Substring(0,end),File.GetLastWriteTimeUtc(file));log.Length=length;
        }catch(IOException){}catch(UnauthorizedAccessException){} // the last good row stays
        return log.Raw;
    }

    List<Session> AntigravityRows(string folder,string host,DateTime now){
        string root=Path.Combine(GeminiHome,folder),brain=Path.Combine(root,"brain");var rows=new List<Session>();
        var files=Files(brain,now,()=>Directory.GetDirectories(brain).Select(d=>Path.Combine(d,".system_generated","logs","transcript.jsonl")));
        if(files.Count==0)return rows;
        var about=Summary.Read(Path.Combine(root,"conversation_summaries.db"),now);
        foreach(string file in files){
            string id=Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(file))));Guid ok;
            Summary s;about.TryGetValue(id,out s);
            if(!Guid.TryParseExact(id,"D",out ok)||(s!=null&&s.Child))continue; // a helper of another conversation
            var x=Now(Read(file,"\"USER_INPUT\"",(t,at)=>Antigravity(id,host,t,at)),now);
            if(x==null)continue;
            if(s!=null){x.Name=s.Title;x.Folder=s.Folder;}
            x.File=Path.Combine(root,"presence",id+".lock"); // the CLI holds it open while the conversation is open
            rows.Add(x);
        }
        return rows;
    }
    List<Session> GeminiRows(DateTime now){
        string root=Path.Combine(GeminiHome,"tmp");var rows=new List<Session>();
        foreach(string file in Files(root,now,()=>Directory.GetDirectories(root).Select(d=>Path.Combine(d,"chats")).Where(Directory.Exists).SelectMany(d=>Directory.GetFiles(d,"session-*.jsonl")))){
            var x=Now(Read(file,"\"type\":\"user\"",(t,at)=>Gemini(Path.GetFileNameWithoutExtension(file),t,at)),now);
            if(x==null)continue;
            // The answer is written before its tool calls are, so an answer is not the end until it is quiet.
            if(x.State==Phase.Ready&&now-x.Changed<TimeSpan.FromSeconds(3))x.State=Phase.Busy;
            string home=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(file)),".project_root");
            try{if(File.Exists(home))x.Folder=Reader.Chunk(home,1024,false).Trim();}catch(IOException){}
            x.File=file;rows.Add(x);
        }
        return rows;
    }
    // Grok lists its open sessions with their process. A crash leaves old lines, so the process must still be a Grok.
    List<Session> GrokRows(List<Proc> tools,DateTime now){
        var rows=new List<Session>();string root=Path.Combine(GrokHome,"sessions"),list=Path.Combine(GrokHome,"active_sessions.json");
        if(!File.Exists(list)||!Directory.Exists(root))return rows;
        object[] open;try{open=js.Deserialize<object[]>(Reader.Chunk(list,1<<20,false));}catch{return rows;}
        foreach(var d in (open??new object[0]).OfType<IDictionary<string,object>>()){
            string id=Get(d,"session_id");object pid;Guid ok;
            if(!Guid.TryParseExact(id,"D",out ok)||!d.TryGetValue("pid",out pid))continue;
            var p=tools.FirstOrDefault(t=>t.Pid.ToString()==Convert.ToString(pid));DateTime opened=Time(Get(d,"opened_at"));
            if(p==null||(opened!=DateTime.MinValue&&p.Started>opened.AddMinutes(1)))continue;
            string folder;
            if(!homes.TryGetValue(id,out folder)){folder=Directory.GetDirectories(root).Select(f=>Path.Combine(f,id)).FirstOrDefault(Directory.Exists);if(folder!=null)homes[id]=folder;}
            string file=folder==null?null:Path.Combine(folder,"events.jsonl");
            var x=file==null||!File.Exists(file)?null:Now(Read(file,"\"turn_started\"",(t,at)=>Grok(id,t,at)),now);
            if(x==null){x=New(id,Apps.GrokCli,opened==DateTime.MinValue?p.Started:opened);}
            x.Folder=Get(d,"cwd");Hold(x,p);
            try{
                string info=folder==null?null:Path.Combine(folder,"summary.json");
                if(info!=null&&File.Exists(info)){var s=js.Deserialize<Dictionary<string,object>>(Reader.Chunk(info,1<<20,false));x.Name=Reader.Clean(Get(s,"generated_title"));if(x.Name=="")x.Name=Reader.Clean(Get(s,"session_summary"));}
            }catch{}
            rows.Add(x);
        }
        return rows;
    }
    readonly Dictionary<string,string> homes=new Dictionary<string,string>();

    // ---- which process has which session ----
    static void Hold(Session x,Proc p){x.Pid=p.Pid;x.Start=p.Born.ToString();x.Live=true;}
    // The process that holds the file is proof. With one process left, the newest session since its start is the one.
    internal static List<Session> Attach(List<Session> rows,List<Proc> tools,Func<string,int[]> holders,bool drop){
        var free=tools.ToList();
        foreach(var x in rows.Where(x=>!String.IsNullOrEmpty(x.File)).OrderByDescending(x=>x.Changed)){
            if(free.Count==0)break;
            var ids=File.Exists(x.File)?holders(x.File):new int[0];
            var p=free.FirstOrDefault(t=>ids.Contains(t.Pid));
            if(p!=null){Hold(x,p);free.Remove(p);}
        }
        if(free.Count==1){
            var x=rows.Where(r=>!r.Live&&r.Changed>=free[0].Started).OrderByDescending(r=>r.Changed).FirstOrDefault();
            if(x!=null){Hold(x,free[0]);free.Clear();}
        }
        // A session is closed when no process is left that can have it.
        return !drop?rows:rows.Where(x=>x.Live||free.Any(p=>x.Changed>=p.Started)).ToList();
    }

    internal static Session Opened(string host,DateTime since,Proc p){
        string name=host==Apps.ClaudeApp?"Claude":host==Apps.Gemini?"Gemini":host==Apps.Grok?"Grok":host;
        var x=new Session{Id="open:"+host+(p==null?"":":"+p.Pid),Name=name,Host=host,Folder="",State=Phase.Idle,Since=since,Changed=since,Open=true};
        if(p!=null)Hold(x,p);
        return x;
    }
    internal void Add(List<Session> all,World w,DateTime now){
        var more=new List<Session>();
        if(w.Open.ContainsKey(Apps.Antigravity))foreach(string f in new[]{"antigravity","antigravity-ide"})more.AddRange(AntigravityRows(f,Apps.Antigravity,now));
        var agy=w.Of(Apps.AntigravityCli);if(agy.Count>0)more.AddRange(Attach(AntigravityRows("antigravity-cli",Apps.AntigravityCli,now),agy,w.Holders,true));
        var gem=w.Of(Apps.GeminiCli);if(gem.Count>0)more.AddRange(Attach(GeminiRows(now),gem,w.Holders,true));
        var grok=w.Of(Apps.GrokCli);if(grok.Count>0)more.AddRange(GrokRows(grok,now));
        foreach(var x in more){
            if(x.Name=="")x.Name=x.Told.Asked!=""?Talk.First(x.Told.Asked):Reader.Leaf(x.Folder);
            if(x.Name=="")x.Name=x.Host;
            x.Told.Title=x.Name;x.Told.Folder=x.Folder;x.Told.Last=x.Changed;
        }
        all.AddRange(more);
        Attach(all.Where(x=>x.Host==Apps.CodexCli).ToList(),w.Of(Apps.CodexCli),w.Holders,false);
        // An answer from long ago is old news, also when its terminal is still open.
        foreach(var x in all)if(x.Live&&x.State==Phase.Ready&&now-x.Since>Reader.Recent)x.State=Phase.Idle;
        // What is open always has a row, also before its first message.
        foreach(var app in w.Open)if(!all.Any(x=>x.Host==app.Key&&(x.Claude||Order.Shown(x,now))))all.Add(Opened(app.Key,app.Value,null));
        foreach(var tool in w.Tools){
            if(all.Any(x=>x.Host==tool.Key&&(x.Claude||(!x.Live&&Order.Shown(x,now)))))continue;
            foreach(var p in tool.Value.Where(p=>!all.Any(x=>x.Pid==p.Pid)))all.Add(Opened(tool.Key,p.Started,p));
        }
    }
}
// Titles from the Antigravity list of conversations. Windows has its own SQLite, so Relay needs no extra file.
internal sealed class Summary {
    public string Title="",Folder="";
    public bool Child;
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int n,out IntPtr query,IntPtr tail);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_step(IntPtr query);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern IntPtr sqlite3_column_text16(IntPtr query,int col);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_column_int(IntPtr query,int col);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_finalize(IntPtr query);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.StdCall)]static extern int sqlite3_close(IntPtr db);
    sealed class Kept{public string Stamp;public DateTime Next;public Dictionary<string,Summary> Rows=new Dictionary<string,Summary>();}
    static readonly Dictionary<string,Kept> kept=new Dictionary<string,Kept>();
    // ["file:///c%3A/shop"] or ["file:///C:/shop"] -> C:\shop
    internal static string Place(string uris){
        var m=Regex.Match(uris??"","\"file:///([^\"]+)\"");if(!m.Success)return "";
        string p=Uri.UnescapeDataString(m.Groups[1].Value).Replace('/','\\');
        return p.Length>1&&p[1]==':'?Char.ToUpperInvariant(p[0])+p.Substring(1):p;
    }
    static byte[] Utf8(string s){return Encoding.UTF8.GetBytes(s+"\0");}
    internal static Dictionary<string,Summary> Read(string file,DateTime now){
        Kept k;if(!kept.TryGetValue(file,out k))kept[file]=k=new Kept();
        if(now<k.Next||!File.Exists(file))return k.Rows;
        k.Next=now.AddSeconds(8);
        try{
            var wal=new FileInfo(file+"-wal");bool waiting=wal.Exists&&wal.Length>0;
            string stamp=File.GetLastWriteTimeUtc(file).Ticks+"/"+(waiting?wal.Length+"/"+wal.LastWriteTimeUtc.Ticks:"");
            if(stamp==k.Stamp)return k.Rows;
            // With nothing in the side file, "immutable" reads the list and leaves no file next to it.
            string uri="file:///"+Uri.EscapeDataString(file.Replace('\\','/')).Replace("%2F","/")+(waiting?"":"?immutable=1");
            IntPtr db=IntPtr.Zero,q=IntPtr.Zero;
            try{
                if(sqlite3_open_v2(Utf8(uri),out db,0x41,IntPtr.Zero)!=0)return k.Rows; // read only, name is a URI
                sqlite3_busy_timeout(db,60);
                if(sqlite3_prepare_v2(db,Utf8("SELECT conversation_id,title,workspace_uris,nesting_depth FROM conversation_summaries ORDER BY last_modified_time DESC LIMIT 300"),-1,out q,IntPtr.Zero)!=0)return k.Rows;
                var rows=new Dictionary<string,Summary>();int code;
                while((code=sqlite3_step(q))==100)
                    rows[Marshal.PtrToStringUni(sqlite3_column_text16(q,0))??""]=new Summary{Title=Reader.Clean(Marshal.PtrToStringUni(sqlite3_column_text16(q,1))),
                        Folder=Place(Marshal.PtrToStringUni(sqlite3_column_text16(q,2))),Child=sqlite3_column_int(q,3)>0};
                if(code==101){k.Rows=rows;k.Stamp=stamp;}
            }finally{if(q!=IntPtr.Zero)sqlite3_finalize(q);if(db!=IntPtr.Zero)sqlite3_close(db);}
        }catch(Exception e){if(e is DllNotFoundException||e is EntryPointNotFoundException)k.Next=DateTime.MaxValue;} // titles then come from the first request
        return k.Rows;
    }
}
}
