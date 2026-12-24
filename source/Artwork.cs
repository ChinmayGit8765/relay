using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Relay {
// The card, the status badge, the switch and the progress bar. All are drawn here. No bitmaps, external fonts or web views.
internal static class Art {
    static Color C(string x){return (Color)ColorConverter.ConvertFromString(x);}
    static SolidColorBrush Fill(string hex,double alpha=1){
        var c=C(hex);c.A=(byte)(alpha*255);var solid=new SolidColorBrush(c);solid.Freeze();return solid;
    }
    // The shadow is on its own layer behind the text, so the text stays sharp.
    internal static Border Card(Skin s){
        var card=new Border{Background=Fill(s.Background),BorderBrush=Fill(s.Border),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8)};
        if(!SystemParameters.HighContrast){
            var shadow=new DropShadowEffect{BlurRadius=12,ShadowDepth=2,Direction=270,Opacity=.28,Color=Colors.Black};shadow.Freeze();card.Effect=shadow;
        }
        return card;
    }
    internal static Border Badge(string tone){
        return new Border{Width=30,Height=30,CornerRadius=new CornerRadius(15),Background=Fill(tone,.15),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
    internal static Border Switch(Skin s,bool on){
        var knob=new Border{Width=on?12:10,Height=on?12:10,CornerRadius=new CornerRadius(6),Background=Fill(on?s.Background:s.Muted),
            HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3,0,3,0)};
        return new Border{Width=38,Height=20,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=Fill(on?s.Metal:s.Muted),
            Background=on?Fill(s.Metal):Brushes.Transparent,Child=knob,VerticalAlignment=VerticalAlignment.Center};
    }
    internal static FrameworkElement Meter(Skin s,Steps steps,string tone,double height){
        var g=new Grid{Height=height,Margin=new Thickness(0,1,0,1)};var round=new CornerRadius(height/2);
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(steps.Done,GridUnitType.Star)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(steps.Total-steps.Done,GridUnitType.Star)});
        var track=new Border{Background=Fill(s.Border),CornerRadius=round};Grid.SetColumnSpan(track,2);g.Children.Add(track);
        if(steps.Done>0)g.Children.Add(new Border{Background=Fill(tone),CornerRadius=round});
        return g;
    }
}
}
