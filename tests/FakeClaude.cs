using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Text;

// A stand-in for claude.exe: same process name, same title habits, no AI.
// Args: topic, idle|busy|quiet, stop file, pid file.
static class FakeClaude {
    static int Main(string[] a){
        if(a[0]=="--resume"){ // the UI lab looks at this line to see what Relay started
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(typeof(FakeClaude).Assembly.Location),"resumed.txt"),String.Join(" ",a)+"|"+Environment.CurrentDirectory);return 0;
        }
        string[] glyph={"◐ ","◑ "};int i=0;bool busy=a[1]=="busy";
        File.WriteAllText(a[3],Process.GetCurrentProcess().Id.ToString());
        if(a[1]!="quiet"){
            Console.OutputEncoding=Encoding.UTF8;
            Console.WriteLine("Relay test stand-in. No AI runs here. This window closes by itself.");
            for(int n=0;n<9;n++)Console.WriteLine("  step "+n+" of "+Path.GetFileName(a[3])+" "+Guid.NewGuid().ToString("N"));
            Console.Title=(busy?glyph[0]:"✳ ")+a[0];
        }
        while(!File.Exists(a[2])){if(busy)Console.Title=glyph[i++%2]+a[0];Thread.Sleep(busy?480:150);}
        return 0;
    }
}
