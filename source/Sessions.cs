using System;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace Relay {
// Turns the local Claude and Codex records into Session rows. No UI, no windows.
internal enum Phase { Ask, Ready, Failed, Busy, Idle, Paused, Unknown }

internal class Session {
    public Steps Plan;
    public string Id, Name, Folder, Host, Detail, Start="";
    public string Called; // the label of the person, or Project · Objective. Name stays as the app gave it, for the tab search.
    public string Title {get{return Called??Name;}}
    public int Pid, OpenTools;
    public DateTime ErrorFrom; // start of a turn that reported an error and has not shown work since
    public DateTime Since, Changed;
    public Phase State;
    public bool Gone;
    public bool Open;       // an app or a tool that runs and has no session to show
    public bool Live;       // its own process still runs, so the row stays
    public string File;     // the file that its process holds open
    public DateTime AskAt;  // a permission request without an answer
    public Story Told;      // the words of the session, where its reader found them
    // A row from a Claude Code record, in a terminal or in the Claude app. The process outlives /clear, which changes the session id.
    public bool Claude {get{return !Open&&Host.StartsWith("Claude");}}
    public bool Codex {get{return !Open&&(Host=="Codex"||Host==Apps.CodexCli||Host==Apps.ChatGpt);}}
    public bool Terminal {get{return Host=="Claude background"||Host==Apps.ClaudeCli||Host.EndsWith(" CLI");}}
    public string Key {get{return Claude?"t"+Pid+"/"+Start:Id;}}
    public string Place {get{var leaf=Reader.Leaf(Folder??"");return leaf==""?Host:leaf;}}
    public string Label {
        get {
            if(Gone)return "Ended";
            if(Open)return "Open";
            switch(State) {
                case Phase.Ask: return Detail ?? "Needs you";
                case Phase.Ready: return "Reply ready";
                case Phase.Failed: return "Failed";
                case Phase.Busy: return "Working";
                case Phase.Idle: return "Idle";
                case Phase.Paused: return "Stopped";
                default: return Detail ?? "Quiet, check it";
            }
        }
    }
    public string Stamp {get{return Key+"|"+Id+"|"+State+"|"+Since.Ticks;}}
    public Session Copy(){return (Session)MemberwiseClone();}
}

internal class Reader {
    readonly Plans plans=new Plans();
    internal static readonly TimeSpan Recent=TimeSpan.FromMinutes(25), Silence=TimeSpan.FromMinutes(6), Window=TimeSpan.FromHours(8);
    internal static string Home(string key,string def){
        var path=Environment.GetEnvironmentVariable(key);
        if(String.IsNullOrWhiteSpace(path))path=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),def);
        return path;
    }
    public readonly string Claude,Codex;
    internal Reader():this(Home("CLAUDE_CONFIG_DIR",".claude"),Home("CODEX_HOME",".codex")){}
    internal Reader(string claude,string codex){Claude=claude;Codex=codex;}
    readonly JavaScriptSerializer js=new JavaScriptSerializer();
    internal readonly Agents Others=new Agents();
    internal Func<World> Look; // the window sets it. Without it, only the Claude and Codex records count.

    static string Get(Dictionary<string,object> row,string key){
        object v;return row!=null && row.TryGetValue(key,out v) ? Convert.ToString(v) : "";
    }
    static DateTime Time(string ms,DateTime backup){
        long n;return long.TryParse(ms,out n)&&n>1000000000000&&n<4000000000000 ? new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(n):backup;
    }
    internal static string Clean(string s) {
        s=Regex.Replace(s??"",@"[\p{Cc}\p{Cf}\s]+"," ").Trim();
        return s.Length>160?s.Substring(0,159)+"…":s;
    }
    internal static string Leaf(string path){try{return Clean(Path.GetFileName(path.TrimEnd('\\','/')));}catch{return "";}}
    internal static string Chunk(string file,int n,bool end){
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            long pos=end?Math.Max(0,f.Length-n):0;
            string s=Encoding.UTF8.GetString(Bytes(f,pos,(int)Math.Min((long)n,f.Length-pos)));
            if(pos>0){ int ix=s.IndexOf('\n'); return ix<0?"":s.Substring(ix+1); }
            return s.TrimStart('\uFEFF');
        }
    }
    internal static byte[] Bytes(FileStream f,long pos,int count){
        f.Seek(pos,SeekOrigin.Begin);
        var bytes=new byte[count];int read=0,k;
        while(read<count&&(k=f.Read(bytes,read,count-read))>0)read+=k;
        if(read<count)Array.Resize(ref bytes,read);
        return bytes;
    }

    // Limited query rights also work for an elevated process, where Process.StartTime throws.
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")]static extern bool GetProcessTimes(IntPtr h,out long created,out long exited,out long kernel,out long user);
    internal static long Started(int pid){
        IntPtr h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return 0;
        try{long created,exited,a,b;return GetProcessTimes(h,out created,out exited,out a,out b)&&exited==0?created:0;}
        finally{CloseHandle(h);}
    }
    internal static bool Live(int pid,string start){
        long created=Started(pid),expected;
        if(created==0)return false;
        // The creation time identifies the process. The name is only needed when the record has no time.
        if(long.TryParse(start,out expected))return Math.Abs(created-expected)<10000;
        try{using(var proc=Process.GetProcessById(pid))return proc.ProcessName.Equals("claude",StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }

    // ---- Claude: one small JSON record per live terminal ----
    readonly Dictionary<int,Session> previous=new Dictionary<int,Session>();
    readonly Dictionary<int,int> misses=new Dictionary<int,int>();
    internal Session FromClaude(string json,int pid,DateTime modified,bool check){
        var data=js.Deserialize<Dictionary<string,object>>(json);
        Guid id;
        if(Get(data,"pid")!=pid.ToString()||!Guid.TryParseExact(Get(data,"sessionId"),"D",out id)||
            Get(data,"spare")=="True"|| // the Claude app starts one before you ask for it
            (check&&!Live(pid,Get(data,"procStart"))))return null;
        var row=new Session{Id=id.ToString(),Pid=pid,Start=Get(data,"procStart"),Name=Clean(Get(data,"name")),Folder=Get(data,"cwd"),
            Host=Get(data,"kind")=="background"?"Claude background":Get(data,"entrypoint").StartsWith("claude-desktop")?Apps.ClaudeApp:Apps.ClaudeCli,
            Since=Time(Get(data,"statusUpdatedAt"),modified),Changed=modified};
        if(row.Name=="")row.Name=Leaf(row.Folder)+" · "+pid;
        Session old;previous.TryGetValue(pid,out old);
        if(old!=null&&old.Start!=row.Start)old=null;
        switch(Get(data,"status")){
            case "waiting":case "blocked":row.State=Phase.Ask;
                if(Get(data,"waitingFor").ToLowerInvariant().Contains("permission"))row.Detail="Needs permission";
                break;
            case "busy":case "working":row.State=Phase.Busy;break;
            case "shell": // at its prompt, while a command that it started still runs
            case "idle":row.State=Finished(row,old,Time(Get(data,"startedAt"),row.Since))?Phase.Ready:Phase.Idle;break;
            case "failed":row.State=Phase.Failed;break;
            case "stopped":row.State=Phase.Paused;break;
            default:row.State=Phase.Unknown;break;
        }
        row.Plan=plans.Claude(Claude,row.Id);
        // A list that was complete before this turn says nothing about this turn.
        if(row.Plan!=null&&row.Plan.Done==row.Plan.Total&&row.State==Phase.Busy&&row.Plan.At<row.Since)row.Plan=null;
        previous[pid]=row;misses.Remove(pid);
        return row;
    }
    static bool Finished(Session row,Session old,DateTime started){
        // First sight: an idle time later than the start means that a turn ended before Relay opened.
        if(old==null)return row.Since-started>TimeSpan.FromSeconds(10)&&DateTime.UtcNow-row.Since<Recent;
        if(old.Id!=row.Id)return false; // /clear or /resume, not a reply
        // A newer idle time also proves a turn that started and ended between two polls.
        return row.Since>old.Since||(row.Since==old.Since&&(old.State==Phase.Ready||old.State==Phase.Busy));
    }
    void ClaudeRows(List<Session> result){
        string dir=Path.Combine(Claude,"sessions");
        var found=new HashSet<int>();
        if(Directory.Exists(dir))foreach(string path in Directory.GetFiles(dir,"*.json")){
            int pid;
            if(!int.TryParse(Path.GetFileNameWithoutExtension(path),out pid))continue;
            found.Add(pid);
            try{
                var row=FromClaude(Chunk(path,32768,false),pid,File.GetLastWriteTimeUtc(path),true);
                if(row!=null)result.Add(row);
            }catch{
                // Claude rewrites this file in place, so one bad read is normal. Keep the last good row.
                Session last;previous.TryGetValue(pid,out last);
                if(!Live(pid,last==null?"":last.Start))continue;
                int n;misses.TryGetValue(pid,out n);misses[pid]=++n;
                if(last!=null)result.Add(last);
                if(n>=3)Warning="A Claude session could not be read";
            }
        }
        foreach(int gone in previous.Keys.Where(k=>!found.Contains(k)).ToList()){previous.Remove(gone);misses.Remove(gone);}
    }

    // ---- Codex: one append-only log per chat ----
    string Field(string line,string name){
        var m=Regex.Match(line,"\""+name+"\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")");
        return m.Success? js.Deserialize<string>(m.Groups[1].Value):"";
    }
    // Read record envelopes and optional structured update_plan statuses. No message content is stored.
    static readonly Regex envelope=new Regex("^\\{\"timestamp\":\"([^\"]{10,40})\",(?:\"ordinal\":\\d+,)?\"type\":\"([a-z_]+)\"(?:,\"payload\":\\{\"type\":\"([a-z_]+)\")?",RegexOptions.Compiled);
    static readonly Regex boundary=new Regex("^\\{\"timestamp\":\"[^\"]{10,40}\",(?:\"ordinal\":\\d+,)?\"type\":\"event_msg\",\"payload\":\\{\"type\":\"(?:task_started|task_complete|turn_aborted|turn_failed)\"",RegexOptions.Compiled|RegexOptions.Multiline);
    internal static bool HasBoundary(string text){return boundary.IsMatch(text);}
    internal Session FromCodex(string id,string head,string tail,DateTime changed,Session old){
        string thread=Field(head,"thread_source");
        if(!head.Contains("\"type\":\"session_meta\"")||Field(head,"id")!=id||
           head.Contains("\"source\":{")||(thread!=""&&thread!="user")||
           (Field(head,"session_id")!="" && Field(head,"session_id")!=id))return null;
        string src=Field(head,"source");
        bool cli=src=="cli"||Field(head,"originator")=="codex_cli_rs";
        if(!cli && src!="vscode" && src!="appServer" && Field(head,"originator")!="Codex Desktop")return null;
        var row=new Session{Id=id,Folder=Field(head,"cwd"),Host=cli?Apps.CodexCli:Field(head,"originator")=="Codex Desktop"?Apps.ChatGpt:"Codex",Changed=old==null?changed:old.Changed,
            State=old==null?Phase.Unknown:old.State,Since=old==null?changed:old.Since};
        row.Name=Leaf(row.Folder);
        if(row.Name=="")row.Name="Local chat · "+id.Substring(24,6);
        if(old!=null){row.OpenTools=old.OpenTools;row.ErrorFrom=old.ErrorFrom;row.Plan=old.Plan;}
        DateTime last=DateTime.MinValue,limit=DateTime.UtcNow.AddMinutes(1);
        bool activity=false,start=tail=="";
        foreach(var l in tail.Split('\n')){
            var m=envelope.Match(l);
            if(!m.Success) continue;
            DateTime time;
            if(!DateTime.TryParse(m.Groups[1].Value,null,DateTimeStyles.RoundtripKind,out time))continue;
            last=time.ToUniversalTime();if(m.Groups[2].Value=="session_meta")start=true;
            string kind=m.Groups[3].Value;
            if(m.Groups[2].Value=="response_item"){
                activity=true;
                if(kind=="function_call")row.Plan=plans.Codex(l,row.Plan);
                // Work after an error means that Codex tried again and went on.
                if(row.State==Phase.Failed&&row.ErrorFrom!=DateTime.MinValue){row.State=Phase.Busy;row.Since=row.ErrorFrom;row.ErrorFrom=DateTime.MinValue;}
                if(kind.EndsWith("_call_output"))row.OpenTools=Math.Max(0,row.OpenTools-1);
                else if(kind.EndsWith("_call"))row.OpenTools++;
                continue;
            }
            if(m.Groups[2].Value!="event_msg")continue;
            activity=true;
            bool broke=row.State==Phase.Failed&&row.ErrorFrom!=DateTime.MinValue;
            if(kind.StartsWith("t")&&kind!="token_count"&&kind!="thread_settings_applied")row.ErrorFrom=DateTime.MinValue;
            switch(kind){
                case "task_started":row.State=Phase.Busy;row.Since=last;row.OpenTools=0;row.Plan=null;break;
                case "task_complete":row.State=broke?Phase.Failed:Phase.Ready;row.Since=last;row.OpenTools=0;break;
                case "turn_aborted":row.State=Phase.Paused;row.Since=last;row.OpenTools=0;break;
                case "turn_failed":row.State=Phase.Failed;row.Since=last;row.OpenTools=0;break;
                case "error":if(row.State==Phase.Busy){row.ErrorFrom=row.Since;row.State=Phase.Failed;row.Since=last;}break;
            }
        }
        // A chat without a first message is new, not silent.
        if(!activity&&old==null&&start)row.State=Phase.Idle;
        // Activity with no turn boundary in reach: work is in progress. Never invent a completion.
        if(activity&&row.State==Phase.Unknown){row.State=Phase.Busy;row.Since=last;}
        // The last record is the truth. Windows updates the file time late while Codex holds the file open.
        if(last!=DateTime.MinValue&&last<=limit)row.Changed=last;
        return row;
    }
    class Log { public long Offset=-1,Length=-1; public string Head; public Session Raw; public bool Ignore; }
    readonly Dictionary<string,Log> logs=new Dictionary<string,Log>();
    readonly Dictionary<string,string> names=new Dictionary<string,string>();
    internal string NameOf(string id){string n;return names.TryGetValue(id,out n)?n:"";}
    DateTime indexDate,scanAfter;
    internal int Known{get{return logs.Count;}}
    // Most logs did not change since the last look, so one question to Windows must be enough for each.
    Session ReadLog(FileInfo info,Log log,string id){
        string file=info.FullName;long length=info.Length;DateTime changed=info.LastWriteTimeUtc;
        if(length==log.Length)return log.Raw;
        if(log.Head==null){
            string head=Chunk(file,4096,false);
            if(head.IndexOf('\n')<0&&head.Length<1024&&length<1024)return null; // first record is still being written
            log.Head=head.Split('\n')[0];
        }
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            length=f.Length;
            bool fresh=log.Offset<0||length<log.Offset||length-log.Offset>16<<20;
            string text;long start;
            if(fresh){
                // Look back until a turn boundary is in view. A single real turn has reached 2 MB.
                int size=256<<10;byte[] bytes;
                while(true){
                    start=Math.Max(0,length-size);bytes=Bytes(f,start,(int)(length-start));
                    if(start>0){int first=Array.IndexOf(bytes,(byte)10)+1;start+=first;bytes=first==0?new byte[0]:bytes.Skip(first).ToArray();}
                    text=Encoding.UTF8.GetString(bytes);
                    if(length-size<=0||size>=16<<20||HasBoundary(text))break;
                    size*=4;
                }
                log.Raw=FromCodex(id,log.Head,Whole(bytes,ref start),changed,null);
            }else{
                start=log.Offset;
                log.Raw=FromCodex(id,log.Head,Whole(Bytes(f,start,(int)(length-start)),ref start),changed,log.Raw);
            }
            log.Offset=start;log.Length=length;log.Ignore=log.Raw==null;
        }
        return log.Raw;
    }
    // Complete lines only. The rest is read again when its newline arrives.
    internal static string Whole(byte[] bytes,ref long offset){
        int end=Array.LastIndexOf(bytes,(byte)10)+1;
        offset+=end;return Encoding.UTF8.GetString(bytes,0,end);
    }
    internal static Session Age(Session raw,DateTime now){
        if(raw==null||now-raw.Changed>Window)return null;
        var row=raw.Copy();
        if(row.State==Phase.Busy&&now-row.Changed>Silence){
            row.State=Phase.Unknown;row.Since=row.Changed;
            row.Detail=row.OpenTools>0?"Tool open, check it":"Quiet, check it";
        }
        return row;
    }
    void CodexRows(List<Session> result,DateTime now){
        string root=Path.Combine(Codex,"sessions");
        if(!Directory.Exists(root))return;
        string index=Path.Combine(Codex,"session_index.jsonl");
        if(File.Exists(index)&&File.GetLastWriteTimeUtc(index)!=indexDate){
            var stamp=File.GetLastWriteTimeUtc(index);
            foreach(var line in Chunk(index,262144,true).Split('\n')){
                try{if(line.Length<3||line.Length>4096)continue;
                    var meta=js.Deserialize<Dictionary<string,object>>(line);
                    string title=Clean(Get(meta,"thread_name"));
                    if(title.Length>0)names[Get(meta,"id")]=title;
                }catch{}
            }
            indexDate=stamp;
        }
        if(now>=scanAfter){
            // Three days, not eight hours: the file time of an open log can be hours old.
            var next=new HashSet<string>();
            foreach(var year in Directory.GetDirectories(root,"20??"))
            foreach(var month in Directory.GetDirectories(year,"??"))
            foreach(var day in Directory.GetDirectories(month,"??"))
            foreach(var file in new DirectoryInfo(day).EnumerateFiles("rollout-*.jsonl"))
                if(now-file.LastWriteTimeUtc<TimeSpan.FromDays(3))next.Add(file.FullName);
            foreach(string expired in logs.Keys.Except(next).ToList())logs.Remove(expired);
            foreach(string file in next)if(!logs.ContainsKey(file))logs[file]=new Log();
            scanAfter=now.AddSeconds(25);
        }
        foreach(var day in new[]{DateTime.Today,now.Date}.Distinct()){
            // The same form of path as in the scan above. Another form listed each log of today twice.
            var dir=new DirectoryInfo(Path.Combine(root,day.ToString("yyyy",CultureInfo.InvariantCulture),day.ToString("MM",CultureInfo.InvariantCulture),day.ToString("dd",CultureInfo.InvariantCulture)));
            if(dir.Exists)foreach(var file in dir.EnumerateFiles("rollout-*.jsonl"))if(!logs.ContainsKey(file.FullName))logs[file.FullName]=new Log();
        }
        foreach(string file in logs.Keys.ToArray()){
            Session raw=null;var log=logs[file];
            if(log.Ignore)continue; // a helper thread, not a chat
            try{
                Guid id;
                if(file.Length<42||!Guid.TryParseExact(file.Substring(file.Length-42,36),"D",out id))continue;
                var info=new FileInfo(file);
                if(!info.Exists){logs.Remove(file);continue;}
                raw=ReadLog(info,log,id.ToString());
            }catch(IOException){raw=log.Raw;}catch(UnauthorizedAccessException){raw=log.Raw;}
            catch{raw=log.Raw;Warning="A Codex chat could not be read";} // one bad log must not hide the others
            Session row=Age(raw,now);
            if(row==null)continue;
            string name;if(names.TryGetValue(row.Id,out name))row.Name=name;
            row.File=file;result.Add(row);
        }
    }
    public string Warning="";
    public List<Session> Scan(){
        var result=new List<Session>(); Warning="";
        try{ClaudeRows(result);}catch{Warning="Claude session data unavailable";}
        try{CodexRows(result,DateTime.UtcNow);}catch{Warning="Codex session data unavailable";}
        try{var world=Look==null?null:Look();if(world!=null)Others.Add(result,world,DateTime.UtcNow);}catch(Exception e){Dock.Trace("others "+e.GetType().Name+" "+e.Message);Warning="Antigravity, Gemini and Grok data unavailable";}
        return result.GroupBy(x=>x.Key).Select(g=>g.OrderByDescending(x=>x.Changed).First()).ToList();
    }
}
}
