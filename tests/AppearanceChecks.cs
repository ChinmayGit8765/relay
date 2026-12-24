#if !BASELINE
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Relay {
internal partial class Dock {
    internal void LoadTestStyles(){if(!ReadStyles(true)||styleError!="")throw new Exception("Copy themes.json beside the test executable.");}
    internal void ChooseStyle(string label){
        var b=options.Children.OfType<Button>().First(o=>AutomationProperties.GetName(o).StartsWith(label));
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    internal void Pick(string theme){Appearance();ChooseStyle(theme);Back();}
    internal void Options(){MenuPage();}
    internal double WideAt(int step){Resize(step);var w=((FrameworkElement)Content).Width;return Math.Round(w);}
    internal void Inspect(string root){
        Appearance();Snapshot(Path.Combine(root,"appearance.png"));
        ChooseStyle("Frost");Back();Snapshot(Path.Combine(root,"frost.png"));
        Appearance();ChooseStyle("Dusk");Back();Snapshot(Path.Combine(root,"dusk.png"));
        Appearance();ChooseStyle("Graphite");Back();Snapshot(Path.Combine(root,"graphite.png"));
        Appearance();ChooseStyle("Ember");ChooseStyle("Larger text, off");ChooseStyle("Smaller rows, off");ChooseStyle("Thicker progress bars, off");
        Back();Snapshot(Path.Combine(root,"dense.png"));
        if(!largerText||!smallRows||!largeBars||skin.Name!="Ember")throw new Exception("Options did not change");
        smallRows=largeBars=largerText=false;
        var item=visible.First();
        EditSteps(item);
        var boxes=options.Children.OfType<Grid>().First().Children.OfType<StackPanel>().SelectMany(s=>s.Children.OfType<TextBox>()).ToList();
        boxes[0].Text="7";boxes[1].Text="4";ChooseStyle("Save progress");if(!page)throw new Exception("Invalid manual count accepted");
        boxes[0].Text="2";ChooseStyle("Save progress");
        if(page||ProgressFor(item).Count!="2 / 4")throw new Exception("Manual count was not applied");
        RowMenu(item);ChooseStyle("Complete next step");
        if(ProgressFor(item).Done!=3)throw new Exception("Increment did not work");
        EditSteps(item);ChooseStyle("Return to automatic");
        if(ProgressFor(item)!=item.Plan)throw new Exception("Automatic count was not restored");
    }
}
}
#endif
