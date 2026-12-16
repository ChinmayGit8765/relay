using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;

namespace Relay {
// The parts that Windows draws by default, in the colors of the theme: buttons, scroll bar, tooltip.
internal partial class Dock {
    static Skin lookOf;static Style buttonLook,scrollLook,tipLook;
    static Style Xaml(string body){
        return (Style)XamlReader.Parse(body.Replace("<Style ","<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' ")
            .Replace("@panel",skin.Panel).Replace("@border",skin.Border).Replace("@metal",skin.Metal).Replace("@text",skin.Text).Replace("@back",skin.Background).Replace("@round",skin.Ornate?"5":"10"));
    }
    static void Dress(){
        if(lookOf==skin)return;
        lookOf=skin;
        buttonLook=Xaml("<Style TargetType='Button'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='Cursor' Value='Hand'/>"+
            "<Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/>"+
            "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border CornerRadius='@round' BorderThickness='2' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter>"+
            "<Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='@panel'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter Property='Background' Value='@border'/></Trigger></Style.Triggers></Style>");
        // The bar lies over the margin of the list, so rows keep their width when it shows.
        scrollLook=Xaml("<Style TargetType='ScrollViewer'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollViewer'><Grid><ScrollContentPresenter/>"+
            "<ScrollBar x:Name='PART_VerticalScrollBar' HorizontalAlignment='Right' Width='10' MinWidth='10' Margin='0,4,7,4' Maximum='{TemplateBinding ScrollableHeight}' ViewportSize='{TemplateBinding ViewportHeight}' Value='{Binding VerticalOffset,RelativeSource={RelativeSource TemplatedParent},Mode=OneWay}' Visibility='{TemplateBinding ComputedVerticalScrollBarVisibility}'>"+
            "<ScrollBar.Template><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'>"+
            "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>"+
            "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>"+
            "<Track.Thumb><Thumb MinHeight='36'><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Background='Transparent'><Border x:Name='bar' Width='4' CornerRadius='2' Background='@border'/></Grid>"+
            "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Background' Value='@metal'/><Setter TargetName='bar' Property='Width' Value='6'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='bar' Property='Background' Value='@metal'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"+
            "</Track></Grid></ControlTemplate></ScrollBar.Template></ScrollBar></Grid></ControlTemplate></Setter.Value></Setter></Style>");
        tipLook=Xaml("<Style TargetType='ToolTip'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='@back' BorderBrush='@border' BorderThickness='1' CornerRadius='5' Padding='9,6'>"+
            "<TextBlock Text='{TemplateBinding Content}' Foreground='@text' FontFamily='Segoe UI Variable Text, Segoe UI' FontSize='12.5' MaxWidth='320' TextWrapping='Wrap'/></Border></ControlTemplate></Setter.Value></Setter></Style>");
    }
    static Button Click(UIElement node,string name,Action act,string tip=null){
        Dress();
        var btn=new Button{Content=node,Style=buttonLook};
        System.Windows.Automation.AutomationProperties.SetName(btn,name);
        if(tip!=null){btn.ToolTip=new ToolTip{Content=tip,Style=tipLook};ToolTipService.SetInitialShowDelay(btn,600);}
        btn.GotKeyboardFocus+=(s,e)=>{if(!(InputManager.Current.MostRecentInputDevice is MouseDevice))btn.BorderBrush=B(gold);};
        btn.LostKeyboardFocus+=(s,e)=>btn.ClearValue(Control.BorderBrushProperty);
        btn.Click+=(s,e)=>act();
        return btn;
    }
    static ScrollViewer Scroll(UIElement content,double max){
        Dress();
        return new ScrollViewer{Content=content,MaxHeight=max,Style=scrollLook,Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    }
}
}
