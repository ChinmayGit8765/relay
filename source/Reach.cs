using System.Linq;
using System.Threading.Tasks;

namespace Relay {
// The trip to an app window. Relay.cs has the trip to a terminal tab.
internal partial class Dock {
    async void Bring(Session x){
        int token=++sequence;
        var list=await Task.Run(()=>Switch.Windows(x.Host));
        if(token!=sequence)return;
        if(list.Count==0){Apps();return;}
        string name=Locate.Normalize(x.Name);
        var t=list.FirstOrDefault(w=>name.Length>2&&w.Title.Contains(name))??list[0];
        t.Chosen=true;Arrive(t,x,false);
    }
    // An open app without a session has nothing to test, draft or count.
    void OpenMenu(Session x){
        Page(x.Title,x.Host+" is open. Its sessions show here when they work.");
        Choice("Go to "+x.Host,()=>Open(x),arrow);
        if(x.Terminal)Choice("Choose its terminal tab",()=>Find(x),terminal);
        Choice("Rename",()=>Rename(x),pencil);
        Choice("Hide until it opens again",()=>{hidden.Add(x.Stamp);Back();},close);
    }
}
}
