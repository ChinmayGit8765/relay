using System;
using System.Linq;
using System.Collections.Generic;

namespace Relay {
// What the list shows and in which order. Pure functions: no clock, no window, no files.
internal static class Order {
    internal static int Rank(Session x){
        if(x.Gone)return 9;
        switch(x.State){
            case Phase.Ask:case Phase.Failed:return 0;
            case Phase.Ready:return 1;
            case Phase.Unknown:return 2; // silent work can be a hidden approval prompt
            case Phase.Busy:return 3;
            case Phase.Idle:return 4;
            default:return 5;
        }
    }
    internal static bool Waiting(Session x){return !x.Gone&&Rank(x)<2;}

    internal static List<Session> Visible(IEnumerable<Session> rows,ICollection<string> hidden,ICollection<string> seen,
            IEnumerable<KeyValuePair<string,string>> labels,bool all,DateTime now){
        var next=rows.Where(x=>!hidden.Contains(x.Stamp)).Select(x=>x.Copy())
            .Where(x=>all||x.Claude||Shown(x,now)).ToList();
        var called=labels.ToDictionary(x=>x.Key,x=>x.Value);
        foreach(var x in next){
            if(x.State==Phase.Ready&&seen.Contains(x.Stamp))x.State=Phase.Idle;
            string label;if(called.TryGetValue(x.Key,out label)||called.TryGetValue(x.Id,out label))x.Called=label;
        }
        // The longest wait leads. Among replies, the newest leads.
        return next.OrderBy(Rank).ThenBy(x=>x.State==Phase.Ready?-x.Since.Ticks:x.Since.Ticks).ToList();
    }
    internal static bool Shown(Session x,DateTime now){
        if(x.Open||x.Live)return true; // it runs now
        TimeSpan age=now-x.Since;
        switch(x.State){
            case Phase.Busy:case Phase.Ask:return true;
            case Phase.Unknown:return age<TimeSpan.FromMinutes(60);
            default:return age<Reader.Recent;
        }
    }

    // While a person points at the list or uses its keys, no row moves and no row leaves.
    internal static List<Session> Hold(List<Session> shown,List<Session> next){
        var held=new List<Session>();
        foreach(var old in shown){
            var now=next.FirstOrDefault(x=>x.Key==old.Key);
            if(now==null){now=old.Copy();now.Gone=true;}
            held.Add(now);
        }
        held.AddRange(next.Where(x=>!shown.Any(s=>s.Key==x.Key)));
        return held;
    }

    // The next session that waits for a person, after the one visited last.
    internal static Session Next(List<Session> rows,string last){
        var queue=rows.Where(Waiting).OrderBy(Rank).ToList();
        if(queue.Count==0)return null;
        int at=queue.FindIndex(x=>x.Key==last);
        return queue[(at+1)%queue.Count];
    }

    // Labels, oldest first. Keeps the newest 60.
    internal static void Relabel(List<KeyValuePair<string,string>> labels,string key,string text){
        labels.RemoveAll(x=>x.Key==key);
        if(!String.IsNullOrEmpty(text))labels.Add(new KeyValuePair<string,string>(key,text));
        if(labels.Count>60)labels.RemoveRange(0,labels.Count-60);
    }

    // A reply is seen when its tab is in front and the person used the PC after the reply came.
    internal static Session SeenInFront(List<Session> rows,string front,DateTime lastInput){
        string title=Locate.Normalize(front);
        if(title.Length<2)return null;
        var same=rows.Where(x=>x.Claude&&Locate.Normalize(x.Name)==title).ToList();
        if(same.Count!=1||same[0].State!=Phase.Ready)return null;
        return lastInput>=same[0].Since.AddSeconds(-3)?same[0]:null;
    }
}
}
