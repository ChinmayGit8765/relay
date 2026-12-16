using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace Relay {
internal sealed class Steps {
    public readonly int Done, Total;
    public readonly string Source;
    public DateTime At; // newest change of the list
    public Steps(int done,int total,string source){
        if(total<1||total>9999||done<0||done>total)throw new ArgumentException("Invalid step count");
        Done=done;Total=total;Source=source;
    }
    public string Count{get{return Done+" / "+Total;}}
    public string Spoken{get{return Done+" of "+Total+" steps, "+Source;}}
}

internal sealed class Plans {
    readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=131072,RecursionLimit=24};
    static string Text(Dictionary<string,object> item,string key){
        object value; return item!=null&&item.TryGetValue(key,out value)?value as string:null;
    }
    // Count explicitly reported steps only. Read the named tool, never search message text for a percentage.
    internal Steps Codex(string line,Steps fallback){
        if(line.Length>131072||line.IndexOf("\"update_plan\"",StringComparison.Ordinal)<0)return fallback;
        try{
            var record=js.Deserialize<Dictionary<string,object>>(line);
            var payload=record["payload"] as Dictionary<string,object>;
            if(Text(record,"type")!="response_item"||Text(payload,"type")!="function_call"||Text(payload,"name")!="update_plan")return fallback;
            var args=js.Deserialize<Dictionary<string,object>>(Text(payload,"arguments"));
            var entries=args["plan"] as IList;
            if(entries==null||entries.Count>9999)return null;
            int done=0;
            foreach(var step in entries){
                var status=Text(step as Dictionary<string,object>,"status");
                if(status=="completed")done++;
                else if(status!="in_progress"&&status!="pending")return null;
            }
            return entries.Count==0?null:new Steps(done,entries.Count,"Codex plan");
        }catch{return fallback;}
    }
    internal Steps Claude(string config,string id){
        Guid valid;
        if(!Guid.TryParseExact(id,"D",out valid))return null;
        string dir=Path.Combine(config,"tasks",valid.ToString());
        if(!Directory.Exists(dir))return null;
        try{
            int done=0,total=0;long stamp=0;DateTime at=DateTime.MinValue;
            var list=new DirectoryInfo(dir).GetFiles("*.json");
            foreach(var f in list){stamp=unchecked(stamp*31+f.LastWriteTimeUtc.Ticks+f.Length+f.Name.GetHashCode());if(f.LastWriteTimeUtc>at)at=f.LastWriteTimeUtc;}
            KeyValuePair<long,Steps> known;if(read.TryGetValue(dir,out known)&&known.Key==stamp)return known.Value;
            foreach(var file in list){
                int n;
                if(!int.TryParse(Path.GetFileNameWithoutExtension(file.Name),out n))continue;
                // Refuse oversized task lists rather than retaining a partial count.
                if(total>=250||file.Length>131072)return null;
                var task=js.Deserialize<Dictionary<string,object>>(Reader.Chunk(file.FullName,131072,false));
                var status=Text(task,"status");
                if(status=="deleted")continue;
                if(status=="completed")done++;
                else if(status!="in_progress"&&status!="pending")return null;
                total++;
            }
            var result=total==0?null:new Steps(done,total,"Claude task list"){At=at};
            read[dir]=new KeyValuePair<long,Steps>(stamp,result);return result;
        }catch{return null;}
    }
    readonly Dictionary<string,KeyValuePair<long,Steps>> read=new Dictionary<string,KeyValuePair<long,Steps>>(); // read again only after a change
}
internal partial class Dock {
    readonly string stepFile=Path.Combine(folder,"checklists.txt");
    readonly Dictionary<string,Steps> manual=new Dictionary<string,Steps>();
    static string StepKey(Session x){return (x.Claude?"c":"o")+x.Id;}
    void LoadSteps(){
        try{foreach(string line in File.ReadAllLines(stepFile)){
            string[] z=line.Split('|');Guid id;int n,m;
            if(z.Length==3&&z[0].Length==37&&Guid.TryParseExact(z[0].Substring(1),"D",out id)&&
               int.TryParse(z[1],out n)&&int.TryParse(z[2],out m)&&n>=0&&n<=m&&m<=9999&&m>0)
                manual[z[0]]=new Steps(n,m,"Manual");
        }}catch{}
    }
    void SaveSteps(){
        if(preview)return;
        try{Directory.CreateDirectory(folder);
            Store(stepFile,manual.Select(t=>t.Key+"|"+t.Value.Done+"|"+t.Value.Total));}
        catch{warning="Could not save step counts";}
    }
    Steps ProgressFor(Session x){
        Steps value;return manual.TryGetValue(StepKey(x),out value)?value:x.Plan;
    }
    void EditSteps(Session item){
        var original=ProgressFor(item);
        Page("Track steps",item.Title+"  ·  "+(original==null?"No plan reported":original.Spoken));
        parent=()=>RowMenu(item);
        var edit=G(-1,32,-1);edit.Margin=new Thickness(10,0,10,10);
        var fields=new List<TextBox>();
        foreach(string title in new[]{"Completed","Total"}){
            var col=new StackPanel();
            col.Children.Add(T(title,13,muted));
            var text=new TextBox{FontSize=17,MaxLength=4,Padding=new Thickness(7),Margin=new Thickness(0,4,0,0),
                Foreground=B(white),Background=B(ink),BorderBrush=B(skin.Border),CaretBrush=B(gold)};
            text.Text=fields.Count==0?(original==null?0:original.Done).ToString():original==null?"":original.Total.ToString();
            AutomationProperties.SetName(text,title);col.Children.Add(text);Put(edit,col,fields.Count*2);fields.Add(text);
        }
        options.Children.Add(edit);
        var note=T("Manual counts stay with this conversation.",12,muted);note.Margin=new Thickness(10,0,6,6);
        options.Children.Add(note);
        Action submit=()=>{
            int n,m;
            if(!Int32.TryParse(fields[0].Text,out n)||!Int32.TryParse(fields[1].Text,out m)||m<1||m>9999||n<0||n>m){
                note.Text="Use 0 to total completed, and a total of 1 to 9999.";note.Foreground=B(red);return;
            }
            manual[StepKey(item)]=new Steps(n,m,"Manual");SaveSteps();Back();
        };
        Choice("Save progress",submit,test);
        if(manual.ContainsKey(StepKey(item)))Choice("Return to automatic steps",()=>{manual.Remove(StepKey(item));SaveSteps();Back();},close);
        foreach(var field in fields)field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;submit();}};
        var focus=fields[original==null?1:0];focus.Loaded+=(s,e)=>{focus.Focus();focus.SelectAll();};
    }
    void StepChoices(Session item){
        var plan=ProgressFor(item);
        if(plan!=null&&plan.Source=="Manual"&&plan.Done<plan.Total)
            Choice("Complete next step  ·  "+(plan.Done+1)+" / "+plan.Total,()=>{
                manual[StepKey(item)]=new Steps(plan.Done+1,plan.Total,"Manual");SaveSteps();Back();},test);
        Choice(plan==null?"Track steps":"Track steps  ·  "+plan.Count,()=>EditSteps(item),stepsIcon);
    }
}
}
