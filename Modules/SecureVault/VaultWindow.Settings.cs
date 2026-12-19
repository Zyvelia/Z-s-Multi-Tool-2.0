using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZSecureVault;
internal sealed partial class VaultWindow
{
    private VaultPreferences preferences=new();
    private string PreferencesPath=>Path.Combine(Path.GetDirectoryName(vaultPath)!,"preferences.json");
    private string LockSummary=>$"{preferences.IdleMinutes} minutes idle"+(preferences.LockOnNavigation?", navigation":"")+(preferences.LockOnMinimize?", minimize":"");
    internal void WorkspaceHidden(){
        if(closing)return;
        SuspendCountdown();
        if(preferences.LockOnNavigation){Lock();return;}
        CancelAuthentication();HidePassword();ClearClipboard();master?.Clear();confirm?.Clear();
    }
    private static void SettingField(StackPanel panel,string label,Control control){control.Margin=new Thickness(0,0,0,8);System.Windows.Automation.AutomationProperties.SetName(control,label);Add(panel,Text(label,12,Muted,true),control);}
    private void ShowSettings(){
        if(closing||editing||AuthenticationBusy)return;
        bool unlocked=store.Unlocked;
        if(unlocked){if(detail==null)return;ClearDetail();SetEditing(true);}else Reset();
        var root=Stack();root.MaxWidth=700;root.Margin=new Thickness(12);
        Add(root,Text("Secure Vault settings",25,Ink,true),Text(unlocked?"Appearance, performance and local security preferences.":"Unlock the vault to change security and generator defaults.",13,Muted));
        var quality=new ComboBox{ItemsSource=Enum.GetValues<VaultAnimationQuality>(),MinHeight=34,SelectedItem=preferences.Quality};
        var idleChoice=new ComboBox{ItemsSource=VaultPreferences.IdleChoices,SelectedItem=preferences.IdleMinutes,MinHeight=34};
        var clipChoice=new ComboBox{ItemsSource=VaultPreferences.ClipboardChoices,SelectedItem=preferences.ClipboardSeconds,MinHeight=34};
        CheckBox Choice(string label,bool value)=>new(){Content=label,IsChecked=value,Margin=new Thickness(0,5,0,5)};
        var navigation=Choice("Lock when leaving Secure Vault",preferences.LockOnNavigation);
        var minimize=Choice("Lock when minimizing the window",preferences.LockOnMinimize);
        var privacy=Choice("Hide private information on unlock",preferences.PrivacyByDefault);
        var qualityHint=Text("",12,Muted);
        void Hint(){qualityHint.Text=quality.SelectedItem switch{VaultAnimationQuality.Off=>"Static artwork; no animation timer or unlock animation delay.",VaultAnimationQuality.Low=>"Reduced frame rate; no continuous idle unlock motion.",VaultAnimationQuality.High=>"Up to 60 FPS during assembly; 30 FPS idle.",_=>"30 FPS assembly; 20 FPS idle. Recommended."};}
        quality.SelectionChanged+=(_,_)=>Hint();Hint();
        var appearance=Stack();Add(appearance,Text("Appearance & performance",17,Ink,true));SettingField(appearance,"Animation quality",quality);appearance.Children.Add(qualityHint);root.Children.Add(Panel(appearance));
        var security=Stack();Add(security,Text("Security & privacy",17,Ink,true));SettingField(security,"Automatic idle lock (minutes)",idleChoice);SettingField(security,"Clipboard clearing (seconds)",clipChoice);Add(security,navigation,minimize,privacy,Text("Disabling navigation or minimize locking keeps decrypted data in memory until idle lock or manual lock. Hidden windows still clear revealed passwords and attempt clipboard clearing.",12,Muted));if(unlocked)root.Children.Add(Panel(security));
        var generator=Stack();var mode=new ComboBox{ItemsSource=new[]{"Random password","Random passphrase"},SelectedIndex=preferences.GeneratorMode,MinHeight=34};
        var length=new ComboBox{ItemsSource=System.Linq.Enumerable.Range(8,121),SelectedItem=preferences.GeneratorLength,MinHeight=34};
        var upper=Choice("Uppercase",preferences.Upper);var lower=Choice("Lowercase",preferences.Lower);var digits=Choice("Numbers",preferences.Digits);var symbols=Choice("Symbols",preferences.Symbols);var ambiguous=Choice("Exclude ambiguous characters",preferences.AvoidAmbiguous);
        var words=new ComboBox{ItemsSource=System.Linq.Enumerable.Range(6,7),SelectedItem=preferences.Words,MinHeight=34};var separator=new ComboBox{ItemsSource=new[]{"Hyphen (-)","Space","Period (.)","Underscore (_)"},SelectedIndex=preferences.Separator,MinHeight=34};var capitalize=Choice("Capitalize words",preferences.Capitalize);
        Add(generator,Text("Password Studio defaults",17,Ink,true));SettingField(generator,"Generation type",mode);SettingField(generator,"Password length",length);var flags=Row();Add(flags,upper,lower,digits,symbols);Add(generator,flags,ambiguous);SettingField(generator,"Passphrase word count",words);SettingField(generator,"Passphrase separator",separator);Add(generator,capitalize,Text("Custom character strings and generated passwords are never saved to preferences. Use generator options for per-entry overrides.",12,Muted));if(unlocked)root.Children.Add(Panel(generator));
        var message=Text("",12,Accent);
        void Back(){if(closing)return;if(unlocked){if(store.Unlocked)ShowDetail();}else if(!store.Unlocked)ShowLock();}
        var save=Action("Save settings",()=>{
            if(closing||unlocked!=store.Unlocked||(unlocked&&!editing)||!IsVisible)return;
            if(unlocked&&upper.IsChecked!=true&&lower.IsChecked!=true&&digits.IsChecked!=true&&symbols.IsChecked!=true){message.Text="Choose at least one character group for the default generator.";return;}
            var next=new VaultPreferences{Quality=(VaultAnimationQuality)(quality.SelectedItem??VaultAnimationQuality.Balanced),IdleMinutes=(int)(idleChoice.SelectedItem??2),ClipboardSeconds=(int)(clipChoice.SelectedItem??30),LockOnNavigation=navigation.IsChecked==true,LockOnMinimize=minimize.IsChecked==true,PrivacyByDefault=privacy.IsChecked==true,GeneratorMode=mode.SelectedIndex,GeneratorLength=(int)(length.SelectedItem??24),Upper=upper.IsChecked==true,Lower=lower.IsChecked==true,Digits=digits.IsChecked==true,Symbols=symbols.IsChecked==true,AvoidAmbiguous=ambiguous.IsChecked==true,Words=(int)(words.SelectedItem??6),Separator=separator.SelectedIndex,Capitalize=capitalize.IsChecked==true}.Normalize();
            if(!unlocked)next=preferences with{Quality=next.Quality};
            try{next.Save(PreferencesPath);}catch{message.Text="Unable to save preferences. Existing settings remain active.";return;}
            preferences=next;Touch();if(clipboardSequence!=null&&clipboardAge.Elapsed>=TimeSpan.FromSeconds(preferences.ClipboardSeconds))ClearClipboard();Back();if(status!=null)status.Text="Settings saved · locks on "+LockSummary;
        });ModuleDesign.Use(save,ModuleDesign.PrimaryStyle);
        var buttons=Row();Add(buttons,save,Action("Cancel",Back));Add(root,message,buttons);
        if(unlocked)detail!.Children.Add(root);else shell.Children.Add(new ScrollViewer{Content=root,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    }
}
