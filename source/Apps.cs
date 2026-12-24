using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Relay {
internal sealed class Proc {
    public int Pid,Parent;
    public long Born;
    public string Name="",Path="",Line="";
    public DateTime Started{get{return Born>0?DateTime.FromFileTimeUtc(Born):DateTime.UtcNow;}}
}
// What runs on this PC now: the AI command-line tools, and the AI apps that have a window.
internal sealed class World {
    public readonly Dictionary<string,List<Proc>> Tools=new Dictionary<string,List<Proc>>(); // host -> processes
    public readonly Dictionary<string,DateTime> Open=new Dictionary<string,DateTime>();      // host -> start of the app
    public Func<string,int[]> Holders=f=>new int[0];                                         // file -> processes that hold it open
    public List<Proc> Of(string host){List<Proc> l;return Tools.TryGetValue(host,out l)?l:new List<Proc>();}
}
// Tells the apps, the command-line tools and their helpers apart. One name, such as claude.exe, can be all three.
internal static class Apps {
    internal const string ClaudeApp="Claude app",ChatGpt="ChatGPT",Antigravity="Antigravity",Gemini="Gemini app",Grok="Grok app";
    internal const string ClaudeCli="Claude Code",CodexCli="Codex CLI",AntigravityCli="Antigravity CLI",GeminiCli="Gemini CLI",GrokCli="Grok CLI";
    internal static readonly string[] Windowed={ClaudeApp,ChatGpt,Antigravity,Gemini,Grok};

    // ---- rules, no Windows calls ----
    static readonly Regex webApp=new Regex(@"^(Claude|ChatGPT|Grok|(?:Google )?Gemini)(?: [-–|] .*)?$",RegexOptions.IgnoreCase);
    static readonly string[] browsers={"chrome","msedge","brave","vivaldi"};
    // The app that owns a window, or null. A console window belongs to a tool, not to an app.
    internal static string App(string process,string cls,string title){
        if(title==""||cls=="ConsoleWindowClass"||cls=="PseudoConsoleWindow")return null;
        string p=process.ToLowerInvariant();
        if(browsers.Contains(p)){ // an installed web app has no " - Google Chrome" at the end of its title
            var m=webApp.Match(title);
            if(!m.Success||Regex.IsMatch(title,@"(Google Chrome|Microsoft\W*Edge|Brave|Vivaldi)$"))return null;
            p=m.Groups[1].Value.ToLowerInvariant().Replace("google ","");
        }
        if(p=="claude")return ClaudeApp;
        if(p=="chatgpt"||p=="codex")return ChatGpt;
        if(p.StartsWith("antigravity"))return Antigravity;
        if(p=="gemini")return Gemini;
        return p.StartsWith("grok")?Grok:null;
    }
    static readonly Regex token=new Regex("(?:[^\\s\"]|\"[^\"]*\"?)+",RegexOptions.Compiled);
    static List<string> Words(string line){return token.Matches(line??"").Cast<Match>().Skip(1).Take(6).Select(m=>m.Value.Replace("\"","")).ToList();}
    // Runs that a program started. They have no screen that a person can use.
    static readonly string[] service={"app-server","mcp-server","exec-server","mcp","exec","agent","agent-host-daemon","acp","--type","--ant-search-server","--claude-in-chrome-mcp"};
    // Worth a look at the path and the command line. Checked for each process, so it uses the name only.
    internal static bool Likely(string name){
        string n=name.ToLowerInvariant();
        return n=="claude"||n=="agy"||n=="grok"||n=="codex"||n.StartsWith("codex-x86_64")||n.StartsWith("codex-aarch64")||n=="gemini"||n=="node"||n=="bun";
    }
    // The command-line tool that a process is, or null.
    internal static string Tool(Proc p,Func<int,Proc> get){
        string n=p.Name.ToLowerInvariant(),path=p.Path.ToLowerInvariant();
        if(path.Contains("\\windowsapps\\"))return null; // parts of the Claude app and of the ChatGPT app
        var words=Words(p.Line);
        string host=null;
        if(n=="node"||n=="bun"){
            // Only the script itself counts. Other programs can have these names in their arguments.
            string script=(words.FirstOrDefault(w=>!w.StartsWith("-")&&w!="run")??"").Replace('/','\\').ToLowerInvariant();
            if(script.Contains("\\@google\\gemini-cli\\"))host=GeminiCli;
            else if(script.Contains("\\@anthropic-ai\\claude-code\\"))host=ClaudeCli;
            else if(script.Contains("\\grok-cli\\"))host=GrokCli;
        }
        else if(n=="claude")host=path.Contains("\\anthropicclaude\\")||path.Contains("\\claude\\claude-code")?null:ClaudeCli;
        else if(n=="agy")host=AntigravityCli;
        else if(n=="grok")host=GrokCli;
        else if(n=="gemini")host=path.Contains("\\google\\gemini\\")?null:GeminiCli;
        else if(n.StartsWith("codex"))host=CodexCli;
        // An update can outlive the tool that started it.
        if(host==null||(words.Count>0&&(words[0]=="update"||words[0]=="upgrade"))||words.Any(w=>service.Contains(w.Split('=')[0].ToLowerInvariant())))return null;
        // A tool that starts itself again is one session. The parent stays.
        var up=get(p.Parent);
        for(int i=0;i<8&&up!=null&&up.Born<=p.Born;i++){
            if(up.Name.Equals("chatgpt",StringComparison.OrdinalIgnoreCase))return null;
            if(i==0&&Likely(up.Name)&&Tool(up,x=>null)==host)return null;
            up=get(up.Parent);
        }
        return host;
    }

    // ---- Windows calls ----
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Entry{
        public uint Size,Usage,Pid;public IntPtr Heap;public uint Module,Threads,Parent;public int Priority;public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string File;
    }
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="Process32FirstW")]static extern bool Process32First(IntPtr h,ref Entry e);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="Process32NextW")]static extern bool Process32Next(IntPtr h,ref Entry e);
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder s,ref int size);
    [DllImport("ntdll.dll")]static extern int NtQueryInformationProcess(IntPtr h,int kind,IntPtr data,int size,out int need);

    static Dictionary<int,Proc> known=new Dictionary<int,Proc>();
    // All processes by name. Path, start and command line are read once, and only where the name can be a tool.
    internal static Dictionary<int,Proc> Processes(){
        var all=new Dictionary<int,Proc>();
        IntPtr h=CreateToolhelp32Snapshot(2,0);
        if(h==new IntPtr(-1))return all;
        try{
            var e=new Entry{Size=(uint)Marshal.SizeOf(typeof(Entry))};
            for(bool more=Process32First(h,ref e);more;more=Process32Next(h,ref e)){
                string name=e.File.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?e.File.Substring(0,e.File.Length-4):e.File;
                all[(int)e.Pid]=new Proc{Pid=(int)e.Pid,Parent=(int)e.Parent,Name=name};
            }
        }finally{CloseHandle(h);}
        foreach(var p in all.Values.Where(p=>Likely(p.Name))){
            p.Born=Reader.Started(p.Pid);
            Proc old;
            if(known.TryGetValue(p.Pid,out old)&&old.Born==p.Born&&old.Born!=0&&old.Name==p.Name){p.Path=old.Path;p.Line=old.Line;}
            else Describe(p);
        }
        known=all;return all;
    }
    static void Describe(Proc p){
        IntPtr h=OpenProcess(0x1000,false,p.Pid);
        if(h==IntPtr.Zero)return;
        IntPtr data=IntPtr.Zero;
        try{
            var b=new StringBuilder(2048);int n=b.Capacity,need;
            if(QueryFullProcessImageName(h,0,b,ref n))p.Path=b.ToString();
            NtQueryInformationProcess(h,60,IntPtr.Zero,0,out need); // the command line, a UNICODE_STRING
            if(need<=0||need>1<<20)return;
            data=Marshal.AllocHGlobal(need);
            if(NtQueryInformationProcess(h,60,data,need,out need)!=0)return;
            int bytes=(ushort)Marshal.ReadInt16(data);IntPtr text=Marshal.ReadIntPtr(data,IntPtr.Size);
            if(bytes>0&&text!=IntPtr.Zero)p.Line=Marshal.PtrToStringUni(text,Math.Min(bytes/2,1024));
        }finally{if(data!=IntPtr.Zero)Marshal.FreeHGlobal(data);CloseHandle(h);}
    }

    static World last;static DateTime looked;
    // Called from the scan worker only. A look costs a few milliseconds, so it is used for eight seconds.
    internal static World Look(){
        if(last!=null&&DateTime.UtcNow-looked<TimeSpan.FromSeconds(8)&&DateTime.UtcNow>=looked)return last;
        var world=new World{Holders=Holders};var all=Processes();
        Func<int,Proc> get=id=>{Proc p;return all.TryGetValue(id,out p)?p:null;};
        foreach(var p in all.Values.Where(p=>Likely(p.Name)&&p.Born!=0)){
            string host=Tool(p,get);if(host==null)continue;
            List<Proc> list;if(!world.Tools.TryGetValue(host,out list))world.Tools[host]=list=new List<Proc>();
            list.Add(p);
        }
        Switch.EachWindow((pid,cls,title)=>{
            var p=get(pid);string host=p==null?null:App(p.Name,cls,title);
            if(host==null||world.Open.ContainsKey(host))return;
            long born=Reader.Started(pid);world.Open[host]=born>0?DateTime.FromFileTimeUtc(born):DateTime.UtcNow;
        });
        looked=DateTime.UtcNow;return last=world;
    }

    // ---- which process holds a file open (the Windows Restart Manager; it only answers, it restarts nothing) ----
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Holder{
        public int Pid;public uint Low,High;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string App;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string Service;
        public int Kind;public uint Status,Desktop;public int Restartable;
    }
    [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)]static extern int RmStartSession(out uint h,int flags,StringBuilder key);
    [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)]static extern int RmRegisterResources(uint h,uint files,string[] names,uint apps,IntPtr a,uint services,string[] s);
    [DllImport("rstrtmgr.dll")]static extern int RmGetList(uint h,out uint need,ref uint count,[In,Out]Holder[] list,out uint reasons);
    [DllImport("rstrtmgr.dll")]static extern int RmEndSession(uint h);
    static readonly Dictionary<string,KeyValuePair<DateTime,int[]>> held=new Dictionary<string,KeyValuePair<DateTime,int[]>>();
    internal static int[] Holders(string file){
        KeyValuePair<DateTime,int[]> old;var now=DateTime.UtcNow;
        if(held.TryGetValue(file,out old)&&now-old.Key<TimeSpan.FromSeconds(old.Value.Length>0?30:10))return old.Value;
        var ids=new int[0];uint h;
        if(RmStartSession(out h,0,new StringBuilder(33))==0)try{
            if(RmRegisterResources(h,1,new[]{file},0,IntPtr.Zero,0,null)==0){
                var list=new Holder[16];uint need,count=16,why;
                if(RmGetList(h,out need,ref count,list,out why)==0)ids=list.Take((int)count).Select(x=>x.Pid).ToArray();
            }
        }finally{RmEndSession(h);}
        if(held.Count>200)held.Clear();
        held[file]=new KeyValuePair<DateTime,int[]>(now,ids);return ids;
    }
}
}
