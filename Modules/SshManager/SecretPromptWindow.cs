using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class SecretPromptWindow : Window
{
    private readonly PasswordBox password = new();
    public string Secret => password.Password;

    public SecretPromptWindow(string prompt, bool allowBlank = false)
    {
        Title = "SSH authentication"; Width=430; Height=205; ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09070C")!);
        Foreground=Brushes.White;
        var panel=new StackPanel{Margin=new Thickness(20)};
        panel.Children.Add(new TextBlock{Text=prompt,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12),FontSize=14});
        password.Height=34;password.Padding=new Thickness(8);password.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#281925")!);password.Foreground=Brushes.White;panel.Children.Add(password);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        var cancel=new Button{Content="Cancel",Width=85,Height=34,Margin=new Thickness(0,0,8,0)};cancel.Click+=(_,_)=>DialogResult=false;
        var ok=new Button{Content="Continue",Width=100,Height=34,IsDefault=true};ok.Click+=(_,_)=>{if(!allowBlank&&string.IsNullOrEmpty(password.Password)){MessageBox.Show(this,"Enter a password.");return;}DialogResult=true;};
        buttons.Children.Add(cancel);buttons.Children.Add(ok);panel.Children.Add(buttons);Content=panel;
    }
    private static SolidColorBrush B(string value)=>new((Color)ColorConverter.ConvertFromString(value)!);
}

internal sealed class TextPromptWindow : Window
{
    private readonly TextBox input = new();
    public string Value => input.Text.Trim();
    public TextPromptWindow(string title, string initial = "")
    {
        Title = title; Width = 390; Height = 170; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09070C")!); Foreground = Brushes.White;
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, Margin = new Thickness(0, 0, 0, 10) });
        input.Text = initial; input.Height = 34; input.Padding = new Thickness(8); input.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#281925")!); input.Foreground = Brushes.White; panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = new Button { Content = "Cancel", Width = 82, Height = 32, Margin = new Thickness(0, 0, 8, 0) }; cancel.Click += (_, _) => DialogResult = false;
        var save = new Button { Content = "Continue", Width = 90, Height = 32, IsDefault = true }; save.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(cancel); buttons.Children.Add(save); panel.Children.Add(buttons); Content = panel; Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
    }
}
