using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Relay {
internal sealed class Output {
    public string Kind,Label,Where;
    public bool Web{get{return Where.StartsWith("http",StringComparison.OrdinalIgnoreCase);}}
}
// What one session did, in the words of its own agent. Kept in memory. No AI is called.
internal sealed class Story {
    public string Id="",Title="",Folder="",Entry="",Asked="",Recap="",Reply="",Need="",Project="",Ticket="";
    public bool Claude;
    public DateTime Last,RecapAt,ReplyAt;
    public long Offset=-1;
    public List<Output> Links=new List<Output>();
    public List<string> Files=new List<string>(),Touched=new List<string>(); // Touched: paths in tool calls, used only to find the project
    public List<Output> Made=new List<Output>(); // filled on the worker, because a slow drive must not stop the window
    // Claude writes a short recap when you are away. Use it while no newer reply exists.
    public string Happened{get{return Recap!=""&&RecapAt>=ReplyAt?Recap:Reply;}}
    public string Line{get{return Talk.First(Happened);}}
    public Story Copy(){var s=(Story)MemberwiseClone();s.Links=Links.ToList();s.Files=Files.ToList();s.Touched=null;s.Made=Outputs();return s;}
    public string Name{get{return Talk.Name(Title,this);}}
    List<Output> Outputs(){
        var all=Links.AsEnumerable().Reverse().Take(4).ToList();
        foreach(var f in Files.AsEnumerable().Reverse()){
            if(all.Count>=6)break;
            if(File.Exists(f))all.Add(new Output{Kind="File",Label=Path.GetFileName(f),Where=f});
        }
        return all;
    }
}
// Pure text rules: names, first sentences, links, tickets.
internal static class Talk {
    internal static string Plain(string s){
        s=Regex.Replace(s??"",@"```.*?(```|$)"," ",RegexOptions.Singleline);
        s=Regex.Replace(s,@"\[([^\]\n]+)\]\([^)\n]+\)","$1");
        s=Regex.Replace(s,@"(?m)^\s*\|.*$"," ");                    // tables do not read well in two lines
        s=Regex.Replace(s,@"(?m)^\s*(#{1,6}|>|[-*+]|\d+\.)\s+","");
        s=Regex.Replace(s,@"\*\*|__|`","");
        return Regex.Replace(s,@"[\p{Cc}\p{Cf}\s]+"," ").Trim();
    }
    internal static string Cut(string s,int max){
        if(s.Length<=max)return s;
        int at=s.LastIndexOf(' ',max-1);return s.Substring(0,at>max/2?at:max-1).TrimEnd(',',';',':',' ')+"…";
    }
    internal static string First(string s){
        s=Plain(s);var m=Regex.Match(s,@"^.{12,}?[.!?](?=\s|$)");return Cut(m.Success?m.Value:s,140);
    }
    static bool Vague(string t){
        return t.Length<3||Regex.IsMatch(t,@"^(new (session|chat)|untitled( tab)?|local chat.*|.* · \d+|[\w.]+(-[\w.]+)*-[0-9a-f]{2,8}|continue.{0,30}|fix (the|this) (issue|bug|problem).{0,30}|claude( code)?|codex)$",RegexOptions.IgnoreCase);
    }
    // Project · Objective. A person's own label always wins and never comes here.
    internal static string Name(string title,Story s){
        string t=Reader.Clean(title);
        if(s==null)return t;
        if(Vague(t)&&!Vague(s.Title))t=s.Title;
        if(Vague(t)&&s.Asked!="")t=Cut(First(s.Asked).TrimEnd('.','?','!'),44);
        if(t=="")return s.Project==""?"Untitled":s.Project;
        t=Char.ToUpper(t[0])+t.Substring(1);
        return s.Project==""||t.IndexOf(s.Project,StringComparison.OrdinalIgnoreCase)>=0?t:s.Project+" · "+t;
    }
    internal static string Project(string folder,IEnumerable<string> files,string home){
        string own=Root(folder+"\\x",home);if(own!="")return own;
        var best=files.Select(f=>Root(f,home)).Where(r=>r!="").GroupBy(r=>r).OrderByDescending(g=>g.Count()).FirstOrDefault();
        return best==null?"":best.Key;
    }
    static string Root(string path,string home){
        string at=null;
        if(path.StartsWith(home+"\\",StringComparison.OrdinalIgnoreCase)){
            var p=path.Substring(home.Length+1).Split('\\');
            string top=p[0].ToLowerInvariant();
            if(new[]{"documents","desktop","source","src","repos","projects","dev","code"}.Contains(top)){if(p.Length>2&&!p[1].Equals("codex",StringComparison.OrdinalIgnoreCase))at=p[1];}
            else if(p.Length>1&&!top.StartsWith(".")&&!top.StartsWith("onedrive")&&!new[]{"appdata","downloads","pictures","videos","music"}.Contains(top))at=p[0];
        }else{
            var p=path.Split('\\');
            if(p.Length>2&&Regex.IsMatch(p[0],"^[A-Za-z]:$")&&!new[]{"users","windows","program files","program files (x86)","programdata","temp"}.Contains(p[1].ToLowerInvariant()))at=p[1];
        }
        if(String.IsNullOrWhiteSpace(at))return "";
        at=Regex.Replace(at,@"[-_]+"," ").Trim();
        return at==""?"":Cut(Char.ToUpper(at[0])+at.Substring(1),24);
    }
    static readonly Regex url=new Regex(@"https?://[^\s<>""'`\])}|]+",RegexOptions.IgnoreCase|RegexOptions.Compiled);
    internal static List<Output> Links(string text){
        var list=new List<Output>();
        foreach(Match m in url.Matches(text??"")){
            Uri u;string s=m.Value.TrimEnd('.',',',';',':','!','?','*','_');
            if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.UserInfo!=""||u.Host=="")continue;
            string path=u.AbsolutePath.TrimEnd('/'),where=Cut(u.Authority+path,52),kind="Link";
            var pr=Regex.Match(path,@"/(?:pull|pull-requests|merge_requests|pullrequest)/(\d+)");
            if(pr.Success){kind="Pull request";where="#"+pr.Groups[1].Value+"  "+Cut(u.Host,40);}
            else if(u.IsLoopback)kind="Demo";
            else if(u.Host.EndsWith("claude.ai")&&path.Contains("artifact")){kind="Page";where=u.Host;}
            else if(Regex.IsMatch(u.Host,@"\.(vercel\.app|netlify\.app|pages\.dev|github\.io|azurestaticapps\.net|ngrok(-free)?\.app)$"))kind="Demo";
            list.RemoveAll(o=>o.Where==s);list.Add(new Output{Kind=kind,Label=where,Where=s});
        }
        return list;
    }
    static readonly Regex ticketLink=new Regex(@"https?://[^\s<>""'`\])}|]+?/(?:browse/[A-Z][A-Z0-9]+-\d+|issue/[A-Z][A-Z0-9]*-\d+|issues/\d+|_workitems/edit/\d+)",RegexOptions.Compiled);
    static readonly Regex ticketKey=new Regex(@"(?<![\w/-])(?!(?:UTF|SHA|ISO|AES|RFC|CVE|GPT|STE|ASD|MD|ES|HTTP|IEC|EN|AS|NZS|TLS|RSA|USB|COVID|WCAG|PS|W|SS|AW)-)[A-Z][A-Z0-9]{1,9}-\d{1,6}(?![\w-])",RegexOptions.Compiled);
    // A link to a tracker is proof. A bare key counts only where the person typed it.
    internal static string Ticket(string text,bool typed){
        var m=ticketLink.Matches(text??"");if(m.Count>0)return m[m.Count-1].Value;
        if(!typed)return "";
        m=ticketKey.Matches(text??"");return m.Count>0?m[m.Count-1].Value:"";
    }
    internal static List<string> Paths(string text){
        return Regex.Matches(text??"",@"`([A-Za-z]:\\[^`\r\n<>|*?""]+)`|(?<![\w`])([A-Za-z]:\\[^\s`<>|*?""',;()]+)").Cast<Match>()
            .Select(m=>(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value).TrimEnd('.',':')).Where(p=>Regex.IsMatch(p,@"\.\w{1,5}$")).ToList();
    }
}
// Reads the end of each conversation log and keeps up with it. Called from the scan worker only.
internal sealed class Recall {
    readonly Reader reader;readonly string home;
    readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=4<<20,RecursionLimit=64};
    readonly Dictionary<string,Story> cache=new Dictionary<string,Story>();
    readonly Dictionary<string,string> projects=new Dictionary<string,string>();
    Dictionary<string,FileInfo> files=new Dictionary<string,FileInfo>();
    DateTime listed;
    internal Recall(Reader r){reader=r;home=Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);}

    internal Dictionary<string,Story> Live(IEnumerable<Session> rows){
        var found=new Dictionary<string,Story>();
        foreach(var x in rows){var s=x.Told!=null?Tell(x.Told):x.Claude||x.Codex?Get(x.Id,x.Claude):null;if(s!=null)found[x.Id]=s;}
        return found;
    }
    Story Tell(Story s){s.Project=Talk.Project(s.Folder,new string[0],home);return s.Copy();}
    internal List<Story> Past(ICollection<string> live,DateTime since,int max){
        List(false);
        var list=new List<Story>();
        foreach(var f in files.Where(p=>!live.Contains(p.Key)&&p.Value.LastWriteTimeUtc>=since).OrderByDescending(p=>p.Value.LastWriteTimeUtc).ToList()){
            if(list.Count>=max)break;
            var s=Get(f.Key,!f.Value.Name.StartsWith("rollout-"));
            // Runs that a program started are not your conversations.
            if(s==null||s.Entry.StartsWith("sdk")||s.Happened==""||s.Last<since||InTemp(s.Folder))continue;
            if(list.Any(o=>o.Title==s.Title&&o.Asked==s.Asked&&o.Happened==s.Happened))continue; // a copy of the same talk
            list.Add(s);
        }
        return list.OrderByDescending(s=>s.Last).ToList();
    }
    static bool InTemp(string f){
        return f.IndexOf("\\AppData\\Local\\Temp\\",StringComparison.OrdinalIgnoreCase)>=0||f.StartsWith(Path.GetTempPath(),StringComparison.OrdinalIgnoreCase);
    }
    void List(bool force){
        if(DateTime.UtcNow-listed<TimeSpan.FromSeconds(force?6:25))return;
        listed=DateTime.UtcNow;var next=new Dictionary<string,FileInfo>();var old=listed.AddDays(-7);Guid id;
        string projectsDir=Path.Combine(reader.Claude,"projects"),codex=Path.Combine(reader.Codex,"sessions");
        if(Directory.Exists(projectsDir))foreach(var d in new DirectoryInfo(projectsDir).EnumerateDirectories())
            foreach(var f in d.EnumerateFiles("*.jsonl")){
                string name=Path.GetFileNameWithoutExtension(f.Name);FileInfo other;
                if(f.LastWriteTimeUtc>old&&Guid.TryParseExact(name,"D",out id)&&(!next.TryGetValue(name,out other)||other.LastWriteTimeUtc<f.LastWriteTimeUtc))next[name]=f;
            }
        if(Directory.Exists(codex))foreach(var f in new DirectoryInfo(codex).EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories)){
            string name=f.Name.Length<42?"":f.Name.Substring(f.Name.Length-42,36);
            if(f.LastWriteTimeUtc>old&&Guid.TryParseExact(name,"D",out id))next[name]=f;
        }
        foreach(var gone in cache.Keys.Where(k=>!next.ContainsKey(k)).ToList())cache.Remove(gone);
        files=next;
    }
    readonly Dictionary<string,KeyValuePair<DateTime,int>> missing=new Dictionary<string,KeyValuePair<DateTime,int>>(); // id -> next search, seconds waited
    internal int Misses;
    Story Get(string id,bool claude){
        FileInfo f;
        if(!files.TryGetValue(id,out f)){
            // A new session gets its log soon. One that has none for long is looked for less and less.
            KeyValuePair<DateTime,int> miss;missing.TryGetValue(id,out miss);
            if(DateTime.UtcNow<miss.Key)return null;
            List(true);
            if(!files.TryGetValue(id,out f)){
                int wait=Math.Min(120,Math.Max(6,miss.Value*2));if(missing.Count>200)missing.Clear();
                missing[id]=new KeyValuePair<DateTime,int>(DateTime.UtcNow.AddSeconds(wait),wait);Misses++;return null;
            }
            missing.Remove(id);
        }
        try{
            var s=Read(f.FullName,id,claude);if(s==null)return null;
            if(!claude)s.Title=reader.NameOf(id);
            // The project is set once and then stays, so a name does not change in the middle of a task.
            string p;if(!projects.TryGetValue(id,out p)){p=Talk.Project(s.Folder,s.Files.Concat(s.Touched),home);if(p!="")projects[id]=p;}
            s.Project=p;return s.Copy();
        }catch{return null;} // a log that cannot be read costs its recap, never the row
    }
    internal Story Read(string file,string id,bool claude){
        Story s;cache.TryGetValue(id,out s);
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            long length=f.Length;
            if(s!=null&&s.Offset==length)return s;
            if(s!=null&&length>s.Offset&&length-s.Offset<8<<20){
                long at=s.Offset;string text=Reader.Whole(Reader.Bytes(f,at,(int)(length-at)),ref at);Take(s,text);s.Offset=at;return s;
            }
            for(int size=512<<10;;size*=4){
                s=new Story{Id=id,Claude=claude};
                if(!claude){
                    string head=Reader.Chunk(file,4096,false).Split('\n')[0];var own=reader.FromCodex(id,head,"",DateTime.UtcNow,null);
                    if(own==null){s.Entry="sdk";s.Offset=length;break;} // a helper thread, not a chat
                    s.Folder=own.Folder;
                }
                long at=Math.Max(0,length-size);
                var bytes=Reader.Bytes(f,at,(int)(length-at));
                if(at>0){int first=Array.IndexOf(bytes,(byte)10)+1;if(first>0){at+=first;bytes=bytes.Skip(first).ToArray();}}
                Take(s,Reader.Whole(bytes,ref at));s.Offset=at;
                if(length<=size||size>=8<<20||(s.Reply!=""&&(!claude||s.Title!="")))break;
            }
            return cache[id]=s;
        }
    }
    static string Get(IDictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as string??"":"";}
    static IDictionary<string,object> Sub(IDictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as IDictionary<string,object>:null;}
    static IEnumerable<IDictionary<string,object>> Items(IDictionary<string,object> d,string k){
        object v;var list=d!=null&&d.TryGetValue(k,out v)?v as IList:null;return list==null?new IDictionary<string,object>[0]:list.OfType<IDictionary<string,object>>();
    }
    static bool Has(string line,string part){return line.IndexOf(part,StringComparison.Ordinal)>=0;}
    void Take(Story s,string text){
        foreach(var line in text.Split('\n')){
            if(line.Length<20||line.Length>2<<20)continue;
            try{if(s.Claude)FromClaude(s,line);else FromCodex(s,line);}catch{} // one odd record is skipped
        }
    }
    void FromClaude(Story s,string line){
        bool talk=Has(line,"\"type\":\"assistant\""),result=!talk&&Has(line,"\"tool_result\"")&&Has(line,"\"type\":\"user\"");
        if(Has(line,"\"isSidechain\":true"))return;
        if(result){s.Need="";return;}
        if(!talk&&!line.StartsWith("{\"type\":\"ai-title\"")&&!line.StartsWith("{\"type\":\"last-prompt\"")&&!line.StartsWith("{\"type\":\"file-history-delta\"")&&!Has(line,"\"subtype\":\"away_summary\""))return;
        var d=js.Deserialize<Dictionary<string,object>>(line);DateTime at=Time(Get(d,"timestamp"));
        if(at>s.Last)s.Last=at;
        if(Get(d,"entrypoint")!="")s.Entry=Get(d,"entrypoint");if(Get(d,"cwd")!="")s.Folder=Get(d,"cwd");
        switch(Get(d,"type")){
            case "ai-title":s.Title=Reader.Clean(Get(d,"aiTitle"));break;
            case "last-prompt":Ask(s,Get(d,"lastPrompt"));break;
            case "file-history-delta":AddFile(s,Get(d,"trackingPath"));break;
            case "system":s.Recap=Regex.Replace(Get(d,"content"),@"\s*\([^()]*/\w+\)\s*$","");s.RecapAt=at;break;
            case "assistant":
                foreach(var b in Items(Sub(d,"message"),"content")){
                    if(Get(b,"type")=="text"&&Get(b,"text").Trim()!=""){s.Need="";Say(s,Get(b,"text"),at);}
                    if(Get(b,"type")=="tool_use"){
                        foreach(Match m in place.Matches(line))s.Touched.Add(m.Value.Replace("\\\\","\\")+"\\x");
                        if(s.Touched.Count>400)s.Touched.RemoveRange(0,s.Touched.Count-400);
                        if(Get(b,"name")=="Write"||Get(b,"name")=="Edit")AddFile(s,Get(Sub(b,"input"),"file_path"));
                        var q=Items(Sub(b,"input"),"questions").FirstOrDefault();string why=Get(Sub(b,"input"),"description");
                        s.Need=q!=null?Get(q,"question"):"Wants to use "+Regex.Replace(Get(b,"name"),"^mcp__.*__","")+(why==""?"":": "+why);
                    }
                }
                break;
        }
    }
    void FromCodex(Story s,string line){
        bool end=Has(line,"\"type\":\"task_complete\""),user=Has(line,"\"type\":\"UserMessage\""),change=Has(line,"\"type\":\"FileChange\"");
        if(!end&&!user&&!change)return;
        var d=js.Deserialize<Dictionary<string,object>>(line);var p=Sub(d,"payload");var item=Sub(p,"item");
        if(Get(d,"type")!="event_msg")return;
        DateTime at=Time(Get(d,"timestamp"));if(at>s.Last)s.Last=at;
        if(Get(p,"type")=="task_complete"&&Get(p,"last_agent_message")!="")Say(s,Get(p,"last_agent_message"),at);
        else if(Get(item,"type")=="UserMessage")Ask(s,String.Join(" ",Items(item,"content").Select(c=>Get(c,"text"))));
        else if(Get(item,"type")=="FileChange"){var c=Sub(item,"changes");if(c!=null)foreach(var f in c.Keys)AddFile(s,f);}
    }
    static readonly Regex place=new Regex(@"[A-Za-z]:\\\\[^\\""'<>|:*?/\s]+(?:\\\\[^\\""'<>|:*?/\s]+){1,3}",RegexOptions.Compiled);
    static DateTime Time(string t){DateTime at;return DateTime.TryParse(t,null,System.Globalization.DateTimeStyles.RoundtripKind,out at)?at.ToUniversalTime():DateTime.MinValue;}
    static void Ask(Story s,string text){
        text=Regex.Replace(text,@"<(\w[\w-]*)[^>]*>.*?(</\1>|$)"," ",RegexOptions.Singleline); // pasted blocks and system tags
        string plain=Talk.Plain(text);if(plain==""||plain.StartsWith("/"))return;
        s.Asked=Talk.Cut(plain,200);string t=Talk.Ticket(text,true);if(t!="")s.Ticket=t;
    }
    static void Say(Story s,string text,DateTime at){
        s.Reply=text.Length>6000?text.Substring(0,6000):text;s.ReplyAt=at;
        var links=Talk.Links(text);
        s.Links.RemoveAll(o=>o.Kind=="Link"||links.Any(n=>n.Where==o.Where)); // plain links count only in the newest reply
        s.Links.AddRange(links);if(s.Links.Count>20)s.Links.RemoveRange(0,s.Links.Count-20);
        foreach(var f in Talk.Paths(text))AddFile(s,f);
        string t=Talk.Ticket(text,false);if(t!="")s.Ticket=t;
    }
    static void AddFile(Story s,string f){
        try{if(f=="")return;if(!Path.IsPathRooted(f))f=Path.Combine(s.Folder,f);f=Path.GetFullPath(f);}catch{return;}
        if(Regex.IsMatch(f,@"\\(AppData\\Local\\Temp|\.claude\\projects|node_modules|\.git)\\",RegexOptions.IgnoreCase))return;
        s.Files.RemoveAll(o=>o.Equals(f,StringComparison.OrdinalIgnoreCase));s.Files.Add(f);if(s.Files.Count>60)s.Files.RemoveAt(0);
    }
}
}
