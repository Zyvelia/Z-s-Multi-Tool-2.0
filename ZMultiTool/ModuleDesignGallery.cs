using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMultiTool;
internal static class ModuleDesignGallery
{
    internal static FrameworkElement Create(Window owner)
    {
        var stack=new StackPanel{MaxWidth=720,HorizontalAlignment=HorizontalAlignment.Left};
        stack.Children.Add(ModuleDesign.Heading("Module UI kit"));
        stack.Children.Add(ModuleDesign.Label("Buttons / fields / selection / status"));
        var icons=new WrapPanel{Margin=new Thickness(0,0,0,12)};
        foreach(var name in new[]{"search","folder","check","plus","play","lock"})
        { var item=new StackPanel{Margin=new Thickness(8),MinWidth=60};item.Children.Add(ModuleDesign.Icon(name,24));item.Children.Add(ModuleDesign.Label(name));icons.Children.Add(item); }
        stack.Children.Add(icons);
        var buttons=new WrapPanel(); var feedback=ModuleDesign.Label("Ready — demo controls do not modify module data.");
        buttons.Children.Add(ModuleDesign.Action("Primary",()=>feedback.Text="Primary action selected.",ModuleDesign.PrimaryStyle));
        buttons.Children.Add(ModuleDesign.Action("Secondary",()=>feedback.Text="Secondary action selected."));
        buttons.Children.Add(ModuleDesign.Action("Quiet",()=>feedback.Text="Quiet action selected.",ModuleDesign.QuietStyle));
        buttons.Children.Add(ModuleDesign.Action("Confirm…",()=>feedback.Text=ModuleDesign.Confirm(owner,"Design gallery","Run the example action?")?"Confirmed.":"Cancelled.",ModuleDesign.DangerStyle));
        var disabled=ModuleDesign.Action("Disabled",()=>{});disabled.IsEnabled=false;buttons.Children.Add(disabled);stack.Children.Add(buttons);
        stack.Children.Add(ModuleDesign.Label("Text field"));stack.Children.Add(ModuleDesign.Input("Try typing here"));
        var list=ModuleDesign.Use(new ListBox{Height=112},ModuleDesign.ListStyle);list.Items.Add("Library");list.Items.Add("Favorites");list.Items.Add("History");list.SelectedIndex=0;stack.Children.Add(list);
        stack.Children.Add(ModuleDesign.Label("Selection controls"));
        var choices=new ComboBox{ItemsSource=new[]{"Local connection","Tailscale connection"},SelectedIndex=0,Margin=new Thickness(0,0,0,6)};stack.Children.Add(choices);
        var editable=new ComboBox{IsEditable=true,ItemsSource=new[]{"example-model","another-model"},Text="Type a custom model",Margin=new Thickness(0,0,0,6)};stack.Children.Add(editable);
        stack.Children.Add(ModuleDesign.Label("Task progress (example)"));stack.Children.Add(ModuleDesign.Progress(value:65));
        var progress=ModuleDesign.Progress();progress.Visibility=Visibility.Collapsed;var loading=new CheckBox{Content="Show loading indicator",Margin=new Thickness(0,6,0,4)};
        loading.Checked+=(_,_)=>{progress.Visibility=Visibility.Visible;progress.IsIndeterminate=true;};loading.Unchecked+=(_,_)=>{progress.IsIndeterminate=false;progress.Visibility=Visibility.Collapsed;};
        stack.Children.Add(loading);stack.Children.Add(progress);stack.Children.Add(feedback);
        return ModuleDesign.Card(stack);
    }
}
