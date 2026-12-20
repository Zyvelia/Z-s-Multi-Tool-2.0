using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using ZModuleSdk;
namespace ZSecureVault;
internal sealed partial class VaultWindow : UserControl
{
    private static readonly Brush BackgroundBrush=Brush("#09070C"),Surface=Brush("#1D131D"),InputBrush=Brush("#281925"),Ink=Brush("#FFF6FB"),Muted=Brush("#D2BCCD"),Accent=Brush("#FF75B8"),Line=Brush("#4E2B41");
    private VaultStore store; private readonly string vaultPath; private readonly FileStream lease; private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Grid shell=new(){ClipToBounds=true};
    private VaultAuthentication? authentication;
    private Task<string?>? authenticationWorker;
    private bool AuthenticationBusy=>authentication!=null;
    private Button? recoveryAction, lockSettingsAction;
    private Guid? sealEntry;
    private VaultDoorArt? unlockDoor; private Button? unlockAction;
    private uint? clipboardSequence; private readonly System.Diagnostics.Stopwatch clipboardAge=new(), revealAge=new();
    private TextBlock? revealedPassword, libraryCount; private Button? revealButton; private ComboBox? categories; private bool refreshing; private readonly System.Collections.Generic.List<Button> libraryActions=new();
    private ListBox? list; private TextBox? search; private CheckBox? favorites; private StackPanel? detail; private TextBlock? code, status; private VaultEntry? selected; private PasswordBox? master,confirm;
    private bool closing, privacyHidden, auditView;
    private readonly DispatcherTimer countdownTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
    private TotpCountdownRing? countdownRing;
    private TextBlock? countdownSeconds;
    private Grid? countdownPanel;
    private long? displayedTotpPeriod;
    private Guid? displayedTotpEntry;
    private bool displayedTotpValid;
    private const string PrivacyMask="••••••••••••";
    private Button? privacyButton;
    private TextBlock? editorMessage;
    private readonly System.Collections.Generic.List<(Control Field, Border Mask)> privateFields=new();
    private readonly System.Collections.Generic.List<Control> privateActions=new();
    private StackPanel? editorToolbar;
    private ScrollViewer? detailScroll;
    private Grid? libraryArea; private FrameworkElement? libraryStats; private Border? libraryPanel; private GridSplitter? librarySplitter; private GridLength libraryWidth=new(280);
    private TextBlock? emptyLibrary, totalStat, favoriteStat, categoryStat, auditStat;
    private System.Collections.Generic.IReadOnlyList<VaultEntry>? countedEntries;
    private readonly Window hostOwner;
    private Window? attachedWindow;
    private readonly System.Collections.Generic.List<PasswordBox> editorSecrets=new();
    private readonly System.Collections.Generic.List<TextBox> editorFields=new();
    private Window OwnerWindow=>Window.GetWindow(this)??hostOwner;
    private bool editing;
    private readonly System.Diagnostics.Stopwatch idle=System.Diagnostics.Stopwatch.StartNew();
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    private static Brush Brush(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
    public VaultWindow(Window owner){
        hostOwner=owner;
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","secure-vault");Directory.CreateDirectory(dir);
        // A separate exclusive file prevents simultaneous writes from two client processes.
        lease=new FileStream(Path.Combine(dir,"vault.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);vaultPath=Path.Combine(dir,"vault.zvault");store=new VaultStore(vaultPath);preferences=VaultPreferences.Load(PreferencesPath);
        try{Background=BackgroundBrush;Foreground=Ink;FontFamily=new FontFamily("Segoe UI");FontSize=14;Content=shell;shell.Background=VaultDoorArt.Chamber();
            SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);
            PreviewMouseDown+=(_,_)=>Touch();PreviewKeyDown+=(_,_)=>Touch();PreviewMouseWheel+=(_,_)=>Touch();
            Loaded+=(_,_)=>{AttachWindow();Touch();UpdateCode();};
            Unloaded+=(_,_)=>{WorkspaceHidden();DetachWindow();};
            IsVisibleChanged+=(_,_)=>{if(!IsVisible)WorkspaceHidden();else UpdateCode();};
            countdownTimer.Tick+=(_,_)=>UpdateCode();timer.Tick+=(_,_)=>Tick();timer.Start();ShowLock();
        }catch{countdownTimer.Stop();timer.Stop();store.Dispose();lease.Dispose();throw;}
    }
    private void Touch(){idle.Restart();}
    private void AttachWindow(){DetachWindow();attachedWindow=Window.GetWindow(this);if(attachedWindow!=null){attachedWindow.StateChanged+=WindowStateChanged;attachedWindow.Deactivated+=WindowDeactivated;}}
    private void DetachWindow(){if(attachedWindow!=null){attachedWindow.StateChanged-=WindowStateChanged;attachedWindow.Deactivated-=WindowDeactivated;}attachedWindow=null;}
    private void WindowDeactivated(object? sender,EventArgs e){HidePassword();if(AuthenticationBusy){CancelAuthentication();master?.Clear();confirm?.Clear();}}
    private void WindowStateChanged(object? sender,EventArgs e){if(attachedWindow?.WindowState==WindowState.Minimized){SuspendCountdown();if(preferences.LockOnMinimize)Lock();else{CancelAuthentication();HidePassword();ClearClipboard();master?.Clear();confirm?.Clear();}}else UpdateCode();}
    private void ClearEditor(){foreach(var x in editorSecrets)x.Clear();foreach(var x in editorFields)x.Clear();editorSecrets.Clear();editorFields.Clear();privateFields.Clear();privateActions.Clear();editorMessage=null;SetEditing(false);}
    private void SetEditing(bool value){if(editing!=value)SetEditorLayout(value);editing=value;if(list!=null)list.IsEnabled=!value;if(search!=null)search.IsEnabled=!value&&!privacyHidden;if(favorites!=null)favorites.IsEnabled=!value;if(categories!=null)categories.IsEnabled=!value&&!privacyHidden;SetOrganizationEnabled(!value&&!privacyHidden);foreach(var b in libraryActions)b.IsEnabled=!value;}
    private void SetEditorLayout(bool expanded){
        if(libraryArea==null||libraryPanel==null||librarySplitter==null)return;
        if(libraryStats!=null)libraryStats.Visibility=expanded?Visibility.Collapsed:Visibility.Visible;
        var column=libraryArea.ColumnDefinitions[0];
        if(expanded){if(column.Width.Value>0)libraryWidth=column.Width;column.MinWidth=0;column.Width=new GridLength(0);libraryArea.ColumnDefinitions[1].Width=new GridLength(0);libraryPanel.Visibility=Visibility.Collapsed;librarySplitter.Visibility=Visibility.Collapsed;}
        else{column.MinWidth=200;column.Width=libraryWidth;libraryArea.ColumnDefinitions[1].Width=new GridLength(6);libraryPanel.Visibility=Visibility.Visible;librarySplitter.Visibility=Visibility.Visible;}
    }
    private void HidePassword(){if(revealedPassword!=null)revealedPassword.Text="••••••••••••";if(revealButton!=null)revealButton.Content="Reveal (10s)";revealAge.Reset();}
    private void TogglePassword(){if(privacyHidden||!store.Unlocked||selected==null||revealedPassword==null||revealButton==null)return;if(revealAge.IsRunning){HidePassword();return;}revealedPassword.Text=selected.Password;revealButton.Content="Hide";revealAge.Restart();}
    private void ClearDetail(){ClearCountdown();auditView=false;HidePassword();revealedPassword=null;revealButton=null;ClearEditor();detail?.Children.Clear();editorToolbar?.Children.Clear();if(editorToolbar!=null)editorToolbar.Visibility=Visibility.Collapsed;detailScroll?.ScrollToTop();code=null;}
    private static void Theme(FrameworkElement element,DependencyProperty property,string key)=>element.SetResourceReference(property,key);
    private static TextBlock Text(string value,double size=14,Brush? color=null,bool strong=false){var t=new TextBlock{Text=value,FontSize=size,Foreground=color??Ink,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};if(color==null||color==Ink)Theme(t,TextBlock.ForegroundProperty,ModuleTheme.Text);else if(color==Muted)Theme(t,TextBlock.ForegroundProperty,ModuleTheme.Muted);return t;}
    private static Button Action(string label,Action click){var b=new Button{Content=label,Foreground=Ink,Background=InputBrush,BorderBrush=Line,BorderThickness=new Thickness(1),Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,8,8),Cursor=Cursors.Hand};Theme(b,Control.ForegroundProperty,ModuleTheme.Text);Theme(b,Control.BackgroundProperty,ModuleTheme.Panel);Theme(b,Control.BorderBrushProperty,ModuleTheme.Border);ModuleDesign.Use(b,ModuleDesign.ButtonStyle);b.Click+=(_,_)=>click();return b;}
    private static TextBox Field(string value="",bool multiline=false){
        var field=ModuleDesign.Use(new TextBox{Text=value,Padding=new Thickness(9,5,9,5),Margin=new Thickness(0,0,0,6),AcceptsReturn=multiline,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,MinHeight=multiline?64:32,MaxLength=multiline?16000:2048},ModuleDesign.InputStyle);
        if(multiline){field.Height=76;field.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;field.VerticalContentAlignment=VerticalAlignment.Top;}
        return field;
    }
    private static PasswordBox Secret(string value=""){
        var field=new PasswordBox{Password=value,Padding=new Thickness(9,5,9,5),Margin=new Thickness(0,0,0,6),MinHeight=32,MaxLength=2048,BorderThickness=new Thickness(1)};
        Theme(field,Control.BackgroundProperty,ModuleTheme.Background);Theme(field,Control.ForegroundProperty,ModuleTheme.Text);Theme(field,Control.BorderBrushProperty,ModuleTheme.Border);Theme(field,PasswordBox.CaretBrushProperty,ModuleTheme.Text);
        var template=new ControlTemplate(typeof(PasswordBox));var surface=new FrameworkElementFactory(typeof(Border));surface.Name="SecretSurface";surface.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));BindTemplate(surface,Border.BackgroundProperty,"Background");BindTemplate(surface,Border.BorderBrushProperty,"BorderBrush");BindTemplate(surface,Border.BorderThicknessProperty,"BorderThickness");BindTemplate(surface,Border.PaddingProperty,"Padding");
        var content=new FrameworkElementFactory(typeof(ScrollViewer));content.Name="PART_ContentHost";content.SetValue(UIElement.FocusableProperty,false);surface.AppendChild(content);template.VisualTree=surface;
        var focus=new Trigger{Property=UIElement.IsKeyboardFocusWithinProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,Accent,"SecretSurface"));template.Triggers.Add(focus);field.Template=template;return field;
    }
    private static void BindTemplate(FrameworkElementFactory target,DependencyProperty property,string path)=>target.SetBinding(property,new System.Windows.Data.Binding(path){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
    private static ListBox EntryList(){
        var list=new ListBox{Background=BackgroundBrush,Foreground=Ink,BorderBrush=Line,BorderThickness=new Thickness(0),DisplayMemberPath="Label",Padding=new Thickness(3),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        // Set the entire ListBox template, not only its item containers. Native disabled themes can paint white.
        var listTemplate=new ControlTemplate(typeof(ListBox));var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));frame.SetValue(Border.BackgroundProperty,BackgroundBrush);BindTemplate(frame,Border.PaddingProperty,"Padding");
        var scroll=new FrameworkElementFactory(typeof(ScrollViewer));scroll.SetValue(ScrollViewer.CanContentScrollProperty,true);scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);scroll.SetValue(Control.BackgroundProperty,Brushes.Transparent);scroll.SetValue(Control.BorderThicknessProperty,new Thickness(0));scroll.SetValue(UIElement.FocusableProperty,false);scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));frame.AppendChild(scroll);listTemplate.VisualTree=frame;list.Template=listTemplate;
        var itemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));list.ItemsPanel=itemsPanel;VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        var itemStyle=new Style(typeof(ListBoxItem));itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,6,9,6)));itemStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,0,4)));itemStyle.Setters.Add(new Setter(Control.BackgroundProperty,InputBrush));itemStyle.Setters.Add(new Setter(Control.ForegroundProperty,Ink));itemStyle.Setters.Add(new Setter(Control.BorderBrushProperty,Line));itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(1)));itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        var template=new ControlTemplate(typeof(ListBoxItem));var border=new FrameworkElementFactory(typeof(Border));border.Name="ItemSurface";border.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));BindTemplate(border,Border.BackgroundProperty,"Background");BindTemplate(border,Border.BorderBrushProperty,"BorderBrush");BindTemplate(border,Border.BorderThicknessProperty,"BorderThickness");BindTemplate(border,Border.PaddingProperty,"Padding");
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));BindTemplate(presenter,ContentPresenter.ContentProperty,"Content");BindTemplate(presenter,ContentPresenter.ContentTemplateProperty,"ContentTemplate");BindTemplate(presenter,ContentPresenter.ContentTemplateSelectorProperty,"ContentTemplateSelector");presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Border.BorderBrushProperty,Accent,"ItemSurface"));hover.Setters.Add(new Setter(Border.BackgroundProperty,Brush("#2B2134"),"ItemSurface"));template.Triggers.Add(hover);
        var selected=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Border.BorderBrushProperty,Accent,"ItemSurface"));selected.Setters.Add(new Setter(Border.BackgroundProperty,Brush("#493053"),"ItemSurface"));template.Triggers.Add(selected);
        var focus=new Trigger{Property=UIElement.IsKeyboardFocusWithinProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,Accent,"ItemSurface"));template.Triggers.Add(focus);
        itemStyle.Setters.Add(new Setter(Control.TemplateProperty,template));list.ItemContainerStyle=itemStyle;return list;
    }
    private static Border Panel(UIElement child){var b=new Border{Child=child,Background=Surface,CornerRadius=new CornerRadius(16),BorderBrush=Line,BorderThickness=new Thickness(1),Padding=new Thickness(10),Margin=new Thickness(4)};Theme(b,Border.BackgroundProperty,ModuleTheme.Panel);Theme(b,Border.BorderBrushProperty,ModuleTheme.Border);return b;}
    private static StackPanel Stack()=>new(){Orientation=Orientation.Vertical};
    private static WrapPanel Row()=>new(){Orientation=Orientation.Horizontal};
    private static void Add(Panel p,params UIElement[] elements){foreach(var element in elements)p.Children.Add(element);}
    private void Reset(){ClearCountdown();CancelAuthentication();unlockDoor=null;unlockAction=null;recoveryAction=null;lockSettingsAction=null;sealEntry=null;privacyButton=null;HidePassword();revealedPassword=null;revealButton=null;ClearEditor();refreshing=true;if(list!=null){list.ItemsSource=null;}shell.Children.Clear();shell.RowDefinitions.Clear();shell.ColumnDefinitions.Clear();list=null;search=null;favorites=null;detail=null;code=null;status=null;selected=null;master?.Clear();confirm?.Clear();master=null;confirm=null;categories=null;ResetOrganization();libraryCount=null;libraryActions.Clear();editorToolbar=null;detailScroll=null;emptyLibrary=totalStat=favoriteStat=categoryStat=auditStat=null;countedEntries=null;libraryArea=null;libraryStats=null;libraryPanel=null;librarySplitter=null;refreshing=false;}
    private Border TierCard(int tier,string heading,string caption,double size=176,bool seal=false){
        var art=new VaultDoorArt{Quality=preferences.Quality,Tier=tier,AnimateSelection=!seal,Width=size,Height=size,Margin=new Thickness(0,0,18,0)};
        if(seal)art.PlayEvent(VaultDoorEvent.Sealing);
        var row=new DockPanel{HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=660};DockPanel.SetDock(art,Dock.Left);row.Children.Add(art);var col=Stack();col.VerticalAlignment=VerticalAlignment.Center;var phase=Text(art.MotionCaption,11,Muted);art.MotionChanged+=(_,_)=>phase.Text=art.MotionCaption;
        Add(col,Text(heading,20,VaultDoorArt.TierBrush(tier),true),Text(caption,12,Muted),phase);
        if(tier>0&&preferences.Quality!=VaultAnimationQuality.Off){var replay=Action("Replay assembly",art.Replay);replay.HorizontalAlignment=HorizontalAlignment.Left;col.Children.Add(replay);}row.Children.Add(col);var card=Panel(row);card.Background=VaultDoorArt.PanelGlow();return card;
    }
    private void StrengthHint(PasswordBox field,StackPanel panel,bool masterPassword=false){
        var hint=Text("",11,Muted);hint.Margin=new Thickness(0,2,0,5);
        var tier=Text("",16,Accent,true);var art=new VaultDoorArt{Quality=preferences.Quality,Height=220,MaxWidth=300,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,0,0,4)};
        var row=Stack();row.Children.Add(art);var labels=Stack();labels.VerticalAlignment=VerticalAlignment.Center;var assembly=Text("",12,Accent);art.MotionChanged+=(_,_)=>assembly.Text=art.MotionCaption;
        var meter=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Height=5,Margin=new Thickness(0,1,0,2)};
        var segments=Enumerable.Range(0,4).Select(_=>new Border{Background=Line,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,3,0)}).ToArray();foreach(var segment in segments)meter.Children.Add(segment);
        void Update(){var rating=VaultTools.AssessPassword(field.Password);art.Tier=rating.Score;tier.Text=VaultDoorArt.TierName(rating.Score)+" vault";tier.Foreground=VaultDoorArt.TierBrush(rating.Score);for(int i=0;i<segments.Length;i++)segments[i].Background=i<rating.Score?VaultDoorArt.TierBrush(rating.Score):Line;hint.Text=rating.Label+(masterPassword?" · minimum 12 characters":"")+" · visual tier only";}
        field.PasswordChanged+=(_,_)=>Update();Add(labels,tier,meter,assembly,hint,Text("Use long, unique passwords. Tier is a local estimate, not a security guarantee.",10,Muted));row.Children.Add(labels);var strengthPanel=Panel(row);strengthPanel.Background=VaultDoorArt.PanelGlow();panel.Children.Add(strengthPanel);Update();assembly.Text=art.MotionCaption;
    }
    private Border Stat(string label,string glyph,out TextBlock value){var row=new DockPanel();var icon=Text(glyph,20,Accent,true);icon.Margin=new Thickness(0,0,12,0);icon.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);var col=Stack();value=Text("—",16,Ink,true);value.Margin=new Thickness(0);var caption=Text(label,11,Muted);caption.Margin=new Thickness(0);Add(col,value,caption);row.Children.Add(col);return Panel(row);}
    private void RefreshStats(){if(ReferenceEquals(countedEntries,store.Entries))return;countedEntries=store.Entries;var entries=store.Entries;if(totalStat!=null)totalStat.Text=entries.Count.ToString();if(favoriteStat!=null)favoriteStat.Text=entries.Count(e=>e.Favorite).ToString();if(categoryStat!=null)categoryStat.Text=entries.Select(e=>e.Category.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString();if(auditStat!=null){auditStat.Text=entries.Count==0?"Empty":"Not reviewed";}}
    private void ShowLock(){
        Reset();shell.Background=VaultDoorArt.Chamber();
        var visual=Stack();visual.MaxWidth=420;visual.HorizontalAlignment=HorizontalAlignment.Center;visual.VerticalAlignment=VerticalAlignment.Center;
        var door=new VaultDoorArt{Quality=preferences.Quality,Tier=0,UnlockScene=true,Width=340,Height=340,HorizontalAlignment=HorizontalAlignment.Center};unlockDoor=door;
        var title=Text("ZMT  /  SECURE VAULT",23,Accent,true);title.TextAlignment=TextAlignment.Center;
        var subtitle=Text("Encrypted credentials · Local storage",13,Muted);subtitle.TextAlignment=TextAlignment.Center;
        Add(visual,door,title,subtitle);
        var p=Stack();p.MaxWidth=460;p.MinWidth=0;p.VerticalAlignment=VerticalAlignment.Center;
        Add(p,Text("ZMT  /  SECURITY · 2.1.3",12,Accent,true),Text(store.Exists?"Unlock Secure Vault":"Create Secure Vault",30,Ink,true),Text(store.Exists?"Enter your master password to decrypt your local vault.":"Choose a long, unique master password. There is no password recovery.",14,Muted));
        master=Secret();master.MinHeight=44;System.Windows.Automation.AutomationProperties.SetName(master,"Master password");Add(p,Text("Master password",13,Muted),master);
        // Do not display a strength tier for an existing vault's master password at unlock.
        if(!store.Exists){StrengthHint(master,p,true);confirm=Secret();Add(p,Text("Confirm master password",13,Muted),confirm);}
        var b=Action(store.Exists?"Unlock vault":"Create encrypted vault",Authenticate);ModuleDesign.Use(b,ModuleDesign.PrimaryStyle);b.IsDefault=true;b.ClearValue(Control.BackgroundProperty);b.ClearValue(Control.BorderBrushProperty);b.ClearValue(Control.ForegroundProperty);b.MinHeight=44;b.Margin=new Thickness(0,4,0,10);unlockAction=b;status=Text("AES-256-GCM · Local storage only",12,Accent);
        Add(p,b,status,Text("Locks on "+LockSummary+". Keep an encrypted backup and your master password.",12,Muted));
        recoveryAction=Action("Restore encrypted backup…",ShowRecovery);lockSettingsAction=Action("Vault settings",ShowSettings);Add(p,recoveryAction,lockSettingsAction);SetAuthenticationControls(!AuthenticationBusy);
        var login=Panel(p);login.Padding=new Thickness(22);login.VerticalAlignment=VerticalAlignment.Center;login.MaxWidth=480;login.HorizontalAlignment=HorizontalAlignment.Stretch;login.Background=VaultDoorArt.PanelGlow();login.BorderBrush=Brush("#84559A");login.Margin=new Thickness(12,8,12,8);
        var columns=ResponsiveColumns(visual,login,700);columns.HorizontalAlignment=HorizontalAlignment.Center;columns.VerticalAlignment=VerticalAlignment.Center;
        var scroller=new ScrollViewer{Content=columns,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        void FitUnlock(){double width=scroller.ViewportWidth;if(!double.IsFinite(width)||width<=0)width=scroller.ActualWidth;if(width<=0)return;columns.Width=Math.Max(1,Math.Min(1000,width-24));double side=Math.Clamp(columns.Width*(columns.Width>=700?.40:.65),150,340);door.Width=door.Height=side;}
        scroller.SizeChanged+=(_,_)=>FitUnlock();scroller.ScrollChanged+=(_,e)=>{if(e.ViewportWidthChange!=0)FitUnlock();};shell.Children.Add(scroller);if(IsVisible)master.Focus();
    }
    // Display-only privacy: no changes to the encrypted store or authentication state.
    private string PrivateValue(string value)=>privacyHidden?PrivacyMask:value;
    private void UpdatePrivacyButton(){
        if(privacyButton!=null){privacyButton.Content=privacyHidden?"Show private info":"Hide private info";System.Windows.Automation.AutomationProperties.SetName(privacyButton,privacyHidden?"Show private info":"Hide private info");}
    }
    private void ApplyEditorPrivacy(){
        foreach(var pair in privateFields){if(pair.Field is ComboBox combo)combo.IsDropDownOpen=false;pair.Field.Visibility=privacyHidden?Visibility.Hidden:Visibility.Visible;pair.Field.IsEnabled=!privacyHidden;pair.Mask.Visibility=privacyHidden?Visibility.Visible:Visibility.Collapsed;}
        foreach(var action in privateActions)action.IsEnabled=!privacyHidden;
    }
    private void TogglePrivacy(){
        if(!store.Unlocked||closing)return;
        bool wasAudit=auditView;privacyHidden=!privacyHidden;HidePassword();if(privacyHidden)ClearClipboard();
        // Search and category filters can contain sensitive text. Clear them without firing a refresh mid-toggle.
        refreshing=true;try{if(search!=null){search.Clear();search.IsEnabled=!editing&&!privacyHidden;}if(categories!=null){categories.IsDropDownOpen=false;categories.SelectedIndex=0;categories.IsEnabled=!editing&&!privacyHidden;}ClearOrganizationFilters();}finally{refreshing=false;}
        UpdatePrivacyButton();ApplyEditorPrivacy();if(editorMessage!=null)editorMessage.Text="";
        Refresh(selected?.Id,editing);if(wasAudit&&!editing)ShowAudit();
        if(status!=null)status.Text=privacyHidden?"Private information hidden · vault remains unlocked":"Private information visible · vault remains unlocked";
    }
    private Button SensitiveAction(string label,Action action){var button=Action(label,action);button.IsEnabled=!privacyHidden;return button;}
    private void SetAuthenticationControls(bool enabled){if(unlockAction!=null)unlockAction.IsEnabled=enabled;if(master!=null)master.IsEnabled=enabled;if(confirm!=null)confirm.IsEnabled=enabled;if(recoveryAction!=null)recoveryAction.IsEnabled=enabled;if(lockSettingsAction!=null)lockSettingsAction.IsEnabled=enabled;}
    private void CancelAuthentication(){
        if(authentication==null)return;
        authentication.Dispose();unlockDoor?.PlayEvent(VaultDoorEvent.Idle);
        if(status!=null)status.Text="Verification cancelled · waiting for worker to finish.";
    }
    private bool AuthenticationVisible=>!closing&&IsVisible&&attachedWindow?.WindowState!=WindowState.Minimized;
    private async void Authenticate(){
        if(master==null||!AuthenticationVisible||AuthenticationBusy||store.Unlocked)return;
        bool create=!store.Exists;string password=master.Password;
        if(password.Length==0){if(status!=null)status.Text="Enter your master password.";return;}
        if(create&&(password.Length<12||confirm?.Password!=password)){if(status!=null)status.Text=password.Length<12?"Use at least 12 characters for your master password.":"Passwords do not match.";return;}
        var attempt=new VaultAuthentication();authentication=attempt;
        master.Clear();confirm?.Clear();SetAuthenticationControls(false);
        unlockDoor?.PlayEvent(VaultDoorEvent.Verifying);
        if(status!=null)status.Text=create?"Creating encrypted vault…":"Verifying master password…";
        // The worker never accesses WPF controls or the live UI store.
        var worker=Task.Run(()=>attempt.Run(vaultPath,password,create));authenticationWorker=worker;
        try{
            string? error=await worker;password=string.Empty;
            if(attempt.Cancelled||!AuthenticationVisible||!ReferenceEquals(authentication,attempt))return;
            if(error!=null){unlockDoor?.PlayEvent(VaultDoorEvent.Rejected);if(status!=null)status.Text=error;return;}
            unlockDoor?.PlayEvent(VaultDoorEvent.Opening);if(status!=null)status.Text="Verified · retracting locking bolts…";
            if(SystemParameters.ClientAreaAnimation&&preferences.Quality!=VaultAnimationQuality.Off)await Task.Delay(preferences.Quality==VaultAnimationQuality.Low?400:750);
            if(attempt.Cancelled||!AuthenticationVisible||!ReferenceEquals(authentication,attempt))return;
            var verified=attempt.Take();if(verified==null)return;
            store.Dispose();store=verified;authentication=null;authenticationWorker=null;Touch();ShowLibrary();
        }catch(Exception){
            if(!closing){if(store.Unlocked){store.Lock();ShowLock();}if(status!=null)status.Text="Unable to open vault. Check file access and available storage.";}
        }finally{
            attempt.Dispose();
            if(ReferenceEquals(authentication,attempt)){
                authentication=null;authenticationWorker=null;
                if(!closing){if(create&&store.Exists){ShowLock();if(status!=null)status.Text="Encrypted vault created. Enter its master password to unlock.";}else{SetAuthenticationControls(true);if(attempt.Cancelled&&status?.Text.StartsWith("Verification cancelled",StringComparison.Ordinal)==true)status.Text="Verification cancelled. Enter your password to retry.";if(AuthenticationVisible)master?.Focus();}}
            }
        }
    }
    private void ShowLibrary(){
        Reset();privacyHidden=preferences.PrivacyByDefault;shell.Background=VaultDoorArt.Backdrop();shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var top=Stack();var hero=new DockPanel{LastChildFill=true};var actions=Row();actions.HorizontalAlignment=HorizontalAlignment.Left;actions.VerticalAlignment=VerticalAlignment.Center;
        var add=Action("+ New entry",()=>Edit(null));ModuleDesign.Use(add,ModuleDesign.PrimaryStyle);var audit=Action("Security audit",ShowAudit);var more=Action("Vault actions ▾",()=>{});var menu=new ContextMenu();menu.SetResourceReference(StyleProperty,"Z.ModuleActions.Menu");
        void Menu(string label,Action action){var item=new MenuItem{Header=label};item.SetResourceReference(StyleProperty,"Z.ModuleActions.Item");item.Click+=(_,_)=>{if(store.Unlocked&&!editing)action();};menu.Items.Add(item);}
        Menu("Change master password",ChangeMaster);Menu("Export encrypted backup",Export);Menu("Restore encrypted backup…",ShowRecovery);more.ContextMenu=menu;more.Click+=(_,_)=>{menu.PlacementTarget=more;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;};
        var lockNow=Action("Lock now",()=>{Lock();unlockDoor?.PlayEvent(VaultDoorEvent.Closing);});ModuleDesign.Use(lockNow,ModuleDesign.PrimaryStyle);var settingsButton=Action("Settings",ShowSettings);libraryActions.AddRange(new[]{add,audit,more,settingsButton});privacyButton=Action("Hide private info",TogglePrivacy);UpdatePrivacyButton();Add(actions,privacyButton,audit,more,settingsButton,lockNow);
        var brand=new DockPanel();var header=Stack();var title=ZyStyle.Title(Text("Secure Vault",23,Ink,true),ZyStyle.Vault);title.Margin=new Thickness(0,0,0,2);var sub=Text("Local encrypted credentials and authenticator codes",11,Muted);sub.Margin=new Thickness(0);Add(header,Text("ZMT  /  SECURITY · 2.1.3",11,Accent,true),title,sub);brand.Children.Add(header);DockPanel.SetDock(brand,Dock.Top);hero.Children.Add(brand);hero.Children.Add(actions);hero.SizeChanged+=(_,e)=>{bool wide=e.NewSize.Width>=920;DockPanel.SetDock(brand,wide?Dock.Left:Dock.Top);actions.HorizontalAlignment=wide?HorizontalAlignment.Right:HorizontalAlignment.Left;};var heroCard=Panel(hero);heroCard.Background=VaultDoorArt.PanelGlow();top.Children.Add(heroCard);
        var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};libraryStats=stats;stats.Children.Add(Stat("Total entries","◇",out var total));totalStat=total;stats.Children.Add(Stat("Favorites","★",out var fav));favoriteStat=fav;stats.Children.Add(Stat("Categories","▤",out var cat));categoryStat=cat;stats.Children.Add(Stat("Local security audit","✓",out var check));auditStat=check;top.Children.Add(stats);shell.Children.Add(top);
        var area=new Grid();libraryArea=area;area.ColumnDefinitions.Add(new ColumnDefinition{Width=libraryWidth,MinWidth=200,MaxWidth=430});area.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});area.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=0});Grid.SetRow(area,1);shell.Children.Add(area);
        var left=new DockPanel();var filters=Stack();var libraryHeader=new DockPanel();DockPanel.SetDock(add,Dock.Right);libraryHeader.Children.Add(add);libraryHeader.Children.Add(Text("Library",18,Ink,true));search=Field();search.IsEnabled=!privacyHidden;search.ToolTip="Search title, username, website, category, folder or tags";System.Windows.Automation.AutomationProperties.SetName(search,"Search vault entries");favorites=new CheckBox{Content="Favorites only",Margin=new Thickness(0,3,0,5)};categories=new ComboBox{DisplayMemberPath="Label",Margin=new Thickness(0,0,0,5),MinHeight=32,IsEnabled=!privacyHidden};libraryCount=Text("",11,Muted);libraryCount.Margin=new Thickness(0,2,0,5);Add(filters,libraryHeader,Text("Search entries",11,Muted),search,categories,BuildOrganizationFilters(),favorites,libraryCount);DockPanel.SetDock(filters,Dock.Top);left.Children.Add(filters);
        var listArea=new Grid{Background=BackgroundBrush};list=EntryList();VirtualizingStackPanel.SetIsVirtualizing(list,true);listArea.Children.Add(list);emptyLibrary=Text("Your vault is empty",13,Muted);emptyLibrary.HorizontalAlignment=HorizontalAlignment.Center;emptyLibrary.VerticalAlignment=VerticalAlignment.Center;emptyLibrary.TextAlignment=TextAlignment.Center;emptyLibrary.Margin=new Thickness(10);emptyLibrary.IsHitTestVisible=false;listArea.Children.Add(emptyLibrary);left.Children.Add(listArea);libraryPanel=Panel(left);area.Children.Add(libraryPanel);
        var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Line,ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext};Grid.SetColumn(splitter,1);area.Children.Add(splitter);librarySplitter=splitter;
        var detailHost=new DockPanel();editorToolbar=Stack();editorToolbar.Visibility=Visibility.Collapsed;DockPanel.SetDock(editorToolbar,Dock.Top);detailHost.Children.Add(editorToolbar);detail=Stack();detailScroll=new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};detailHost.Children.Add(detailScroll);var d=Panel(detailHost);Grid.SetColumn(d,2);area.Children.Add(d);
        status=Text("Unlocked · locks on "+LockSummary,11,Muted);status.Margin=new Thickness(10,2,10,4);Grid.SetRow(status,2);shell.Children.Add(status);
        search.TextChanged+=(_,_)=>Refresh();favorites.Checked+=(_,_)=>Refresh();favorites.Unchecked+=(_,_)=>Refresh();categories.SelectionChanged+=(_,_)=>Refresh();list.SelectionChanged+=(_,_)=>{if(refreshing||editing)return;selected=(list.SelectedItem as Item)?.Entry;ShowDetail();};Refresh();
    }
    private sealed record CategoryChoice(string? Value,string Label);
    private sealed record Item(VaultEntry Entry,string Label){public override string ToString()=>Label;}
    private void Refresh(Guid? id=null,bool keepEditor=false){if(!store.Unlocked||list==null||refreshing||(editing&&!keepEditor))return;refreshing=true;try{
        var target=id??selected?.Id;string term=privacyHidden?"":search?.Text.Trim()??"";var filter=privacyHidden?null:(categories?.SelectedItem as CategoryChoice)?.Value;
        var choices=new System.Collections.Generic.List<CategoryChoice>{new(null,"All categories"),new("","Uncategorized")};if(!privacyHidden)choices.AddRange(store.Entries.Select(e=>e.Category.Trim()).Where(c=>c.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c=>c,StringComparer.OrdinalIgnoreCase).Select(c=>new CategoryChoice(c,c)));
        if(categories!=null){categories.ItemsSource=choices;categories.SelectedItem=choices.FirstOrDefault(c=>string.Equals(c.Value,filter,StringComparison.OrdinalIgnoreCase))??choices[0];filter=(categories.SelectedItem as CategoryChoice)?.Value;}
        RefreshOrganization();
        var items=store.Entries.Where(e=>(favorites?.IsChecked!=true||e.Favorite)&&(filter==null||string.Equals(e.Category.Trim(),filter,StringComparison.OrdinalIgnoreCase))&&(privacyHidden||VaultOrganization.Matches(e,folderFilter,tagFilter))&&$"{e.Title} {e.User} {e.Category} {e.Url} {e.FolderPath} {e.Tags}".Contains(term,StringComparison.OrdinalIgnoreCase)).OrderBy(e=>e.Title,StringComparer.OrdinalIgnoreCase).Select((e,i)=>new Item(e,privacyHidden?$"Entry {i+1:00}\n{PrivacyMask}":($"{(e.Favorite?"★  ":"")}{e.Title}\n{e.User}").TrimEnd())).ToList();list.ItemsSource=items;list.SelectedItem=items.FirstOrDefault(i=>i.Entry.Id==target)??items.FirstOrDefault();selected=(list.SelectedItem as Item)?.Entry;if(libraryCount!=null)libraryCount.Text=$"{items.Count} of {store.Entries.Count} entries";if(emptyLibrary!=null){emptyLibrary.Text=store.Entries.Count==0?"Your vault is empty":"No matching entries";emptyLibrary.Visibility=items.Count==0?Visibility.Visible:Visibility.Collapsed;}RefreshStats();
        }finally{refreshing=false;}if(!keepEditor)ShowDetail();
    }
    private void ShowDetail(){
        if(detail==null||!store.Unlocked)return;ClearDetail();var e=selected;
        if(e==null){var empty=Stack();empty.Margin=new Thickness(12);var icon=ModuleDesign.Icon("lock",36);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new Thickness(0,0,0,12);Add(empty,icon,Text(store.Entries.Count==0?"Your vault is empty":"No matching entries",22,Ink,true),Text(store.Entries.Count==0?"Create your first entry to store credentials, notes and optional 2FA secrets.":"Try a different search term or clear your filters.",14,Muted));var create=Action("+ New entry",()=>Edit(null));ModuleDesign.Use(create,ModuleDesign.PrimaryStyle);create.HorizontalAlignment=HorizontalAlignment.Left;empty.Children.Add(create);detail.Children.Add(empty);return;}
        var heading=new DockPanel();var actions=Row();DockPanel.SetDock(actions,Dock.Right);var edit=Action("Edit entry",()=>Edit(e));ModuleDesign.Use(edit,ModuleDesign.PrimaryStyle);Add(actions,edit,SensitiveAction(e.Favorite?"Remove favorite":"Add favorite",()=>Persist(store.Entries.Select(x=>x.Id==e.Id?x with{Favorite=!x.Favorite}:x),e.Id)),SensitiveAction("Delete…",()=>{if(ModuleDesign.Confirm(OwnerWindow,"Confirm deletion","Delete this entry from the vault?")&&store.Unlocked)Persist(store.Entries.Where(x=>x.Id!=e.Id));}));heading.Children.Add(actions);var info=Stack();Add(info,Text(privacyHidden?"Hidden entry":e.Title,20,Ink,true),Text(PrivateValue(string.IsNullOrWhiteSpace(e.Category)?"Uncategorized":e.Category),12,Accent),Text("Folder: "+PrivateValue(e.FolderPath.Length==0?"Unfiled":e.FolderPath),11,Muted),Text("Tags: "+PrivateValue(e.Tags.Length==0?"None":e.Tags),11,Muted));heading.Children.Add(info);detail.Children.Add(heading);
        var credentials=Stack();Add(credentials,Text("Credentials",15,Ink,true),Text("Username",11,Muted),Text(PrivateValue(e.User)),SensitiveAction("Copy username",()=>Copy(e.User)),Text("Password",11,Muted));revealedPassword=Text("••••••••••••",18,Ink);revealButton=SensitiveAction("Reveal (10s)",TogglePassword);var passwordActions=Row();Add(passwordActions,SensitiveAction("Copy password",()=>Copy(e.Password)),revealButton);Add(credentials,revealedPassword,passwordActions);
        var rating=VaultTools.AssessPassword(e.Password);bool seal=sealEntry==e.Id;sealEntry=null;detail.Children.Add(TierCard(rating.Score,VaultDoorArt.TierName(rating.Score)+" vault",rating.Label+" · visual tier only",seal:seal));
        var details=Stack();Add(details,Text("Details",15,Ink,true),Text("Website",11,Muted),Text(PrivateValue(e.Url)),Text("Notes",11,Muted),Text(PrivateValue(e.Notes)));detail.Children.Add(ResponsiveColumns(Panel(credentials),Panel(details)));
        var auth=Stack();Add(auth,Text("Two-factor authentication (2FA)",15,Ink,true));
        if(!string.IsNullOrWhiteSpace(e.Totp)){
            code=Text("",24,Accent,true);code.FontFamily=new FontFamily("Consolas");
            var row=new DockPanel{LastChildFill=true};
            countdownPanel=new Grid{Width=76,Height=76,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            countdownRing=new TotpCountdownRing();
            countdownSeconds=Text("",20,Ink,true);countdownSeconds.Margin=new Thickness(0);countdownSeconds.HorizontalAlignment=HorizontalAlignment.Center;countdownSeconds.VerticalAlignment=VerticalAlignment.Center;
            countdownPanel.Children.Add(countdownRing);countdownPanel.Children.Add(countdownSeconds);
            System.Windows.Automation.AutomationProperties.SetName(countdownPanel,"Seconds until next authenticator code");
            DockPanel.SetDock(countdownPanel,Dock.Right);row.Children.Add(countdownPanel);
            var authInfo=Stack();Add(authInfo,Text("Authenticator · 30-second SHA-1",12,Muted),code,SensitiveAction("Copy current code",()=>CopyCode(e)));row.Children.Add(authInfo);auth.Children.Add(row);
        }else Add(auth,Text("No authenticator secret stored",12,Muted));
        detail.Children.Add(Panel(auth));UpdateCode();
    }
    // Two columns on wide workspaces, stacked on narrow ones. Save/Cancel stay outside the scroll viewer.
    private static Grid ResponsiveColumns(UIElement first,UIElement second,double threshold=540){var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.Children.Add(first);grid.Children.Add(second);void Layout(double width){bool wide=width>=threshold;grid.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);Grid.SetColumn(second,wide?1:0);Grid.SetRow(second,wide?0:1);}Layout(0);grid.SizeChanged+=(_,e)=>Layout(e.NewSize.Width);return grid;}
    private static void LabelField(StackPanel column,string label,Control field){var t=Text(label,12,Muted,true);t.Margin=new Thickness(0,0,0,4);System.Windows.Automation.AutomationProperties.SetName(field,label);Add(column,t,field);}
    private Grid PrivateControl(Control field){
        var grid=new Grid();grid.Children.Add(field);
        var label=Text(PrivacyMask,14,Muted);label.Margin=new Thickness(0);label.VerticalAlignment=VerticalAlignment.Center;
        var mask=new Border{Child=label,CornerRadius=new CornerRadius(7),BorderThickness=new Thickness(1),Padding=new Thickness(10,5,10,5),Margin=field.Margin,MinHeight=field.MinHeight,IsHitTestVisible=false};Theme(mask,Border.BackgroundProperty,ModuleTheme.Background);Theme(mask,Border.BorderBrushProperty,ModuleTheme.Border);grid.Children.Add(mask);privateFields.Add((field,mask));
        field.Visibility=privacyHidden?Visibility.Hidden:Visibility.Visible;field.IsEnabled=!privacyHidden;mask.Visibility=privacyHidden?Visibility.Visible:Visibility.Collapsed;return grid;
    }
    private void EntryField(StackPanel column,string label,string hint,Control field){field.MinHeight=Math.Max(field.MinHeight,38);field.Margin=new Thickness(0,0,0,3);var caption=Text(label,12,Muted,true);caption.Margin=new Thickness(0,0,0,4);System.Windows.Automation.AutomationProperties.SetName(field,label);Add(column,caption,PrivateControl(field));if(hint.Length>0){var help=Text(hint,11,Muted);help.Margin=new Thickness(0,0,0,12);column.Children.Add(help);}}
    private static StackPanel EntrySection(string number,string heading,string description){var panel=Stack();panel.Margin=new Thickness(6);var title=Text(number+"  /  "+heading,17,Accent,true);Add(panel,title,Text(description,12,Muted));return panel;}
    private Border BuildPasswordStudio(PasswordBox target){
        var root=Stack();var options=Stack();options.Visibility=Visibility.Collapsed;
        var top=Row();var message=Text("",11,Muted);var summary=Text("24 characters · local random generation",12,Muted);
        var mode=new ComboBox{ItemsSource=new[]{"Random password","Random passphrase"},SelectedIndex=preferences.GeneratorMode,MinHeight=32,Margin=new Thickness(0,0,0,8)};
        var length=Field(preferences.GeneratorLength.ToString());length.MaxLength=3;var words=new ComboBox{ItemsSource=Enumerable.Range(6,7).ToArray(),SelectedItem=preferences.Words,MinHeight=32,Margin=new Thickness(0,0,0,6)};
        var separator=new ComboBox{ItemsSource=new[]{"Hyphen (-)","Space","Period (.)","Underscore (_)"},SelectedIndex=preferences.Separator,MinHeight=32,Margin=new Thickness(0,0,0,6)};
        CheckBox Choice(string label,bool selected)=>new(){Content=label,IsChecked=selected,Margin=new Thickness(0,3,12,3)};
        var upper=Choice("Uppercase",preferences.Upper);var lower=Choice("Lowercase",preferences.Lower);var digits=Choice("Numbers",preferences.Digits);var symbols=Choice("Symbols",preferences.Symbols);var ambiguous=Choice("Exclude ambiguous characters",preferences.AvoidAmbiguous);var capitalize=Choice("Capitalize words",preferences.Capitalize);
        var extra=Field();extra.MaxLength=128;var exclude=Field();exclude.MaxLength=128;
        editorFields.AddRange(new[]{extra,exclude});
        var passwordOptions=Stack();var phraseOptions=Stack();var flags=Row();Add(flags,upper,lower,digits,symbols);
        Add(passwordOptions,Text("Length (8–128)",12,Muted,true),length,flags,ambiguous,Text("Additional allowed characters (optional)",12,Muted,true),PrivateControl(extra),Text("Excluded characters (optional)",12,Muted,true),PrivateControl(exclude),Text("Printable ASCII only. Exclusions take priority. Turn off all groups for a custom-only alphabet.",11,Muted));
        Add(phraseOptions,Text("Random words",12,Muted,true),words,Text("Separator",12,Muted,true),separator,capitalize,Text("Each word is independently selected from 8,192 bundled words. No network requests.",11,Muted));
        void Update(){bool phrase=mode.SelectedIndex==1;passwordOptions.Visibility=phrase?Visibility.Collapsed:Visibility.Visible;phraseOptions.Visibility=phrase?Visibility.Visible:Visibility.Collapsed;summary.Text=phrase?$"{words.SelectedItem??6} random words · offline dictionary":$"{(int.TryParse(length.Text,out int n)&&n>=8&&n<=128?n.ToString():"Invalid length")} characters · local random generation";message.Text="";}
        mode.SelectionChanged+=(_,_)=>Update();words.SelectionChanged+=(_,_)=>Update();length.TextChanged+=(_,_)=>Update();
        bool Available()=>store.Unlocked&&editing&&!privacyHidden&&!closing;
        void Generate(){
            if(!Available()){message.Text="Generator unavailable. Unlock the vault and open an entry before generating a password.";return;}
            try{
                string generated;
                if(mode.SelectedIndex==1){
                    string[] separators={"-"," ",".","_"};
                    int count=(int)(words.SelectedItem??6);
                    string selectedSeparator=separators[Math.Clamp(separator.SelectedIndex,0,separators.Length-1)];
                    generated=PasswordStudio.Passphrase(count,selectedSeparator,capitalize.IsChecked==true);
                    // Passphrases must be exactly the requested number of dictionary-style words.
                    var parts=generated.Split(selectedSeparator,StringSplitOptions.None);
                    if(generated.Length>128||parts.Length!=count||parts.Any(word=>word.Length<4||word.Length>8||word.Any(c=>!char.IsAsciiLetter(c))))
                        throw new InvalidOperationException("Unexpected generator output was blocked. No password was changed.");
                }else{
                    if(!int.TryParse(length.Text,out int count))throw new ArgumentException("Enter a valid password length.");
                    generated=PasswordStudio.Generate(new PasswordOptions(count,upper.IsChecked==true,lower.IsChecked==true,digits.IsChecked==true,symbols.IsChecked==true,ambiguous.IsChecked==true,extra.Text,exclude.Text));
                    // A random password is bounded to the requested length and printable non-space ASCII.
                    if(generated.Length!=count||generated.Length>128||generated.Any(c=>c<33||c>126))
                        throw new InvalidOperationException("Unexpected generator output was blocked. No password was changed.");
                }
                target.Password=generated;
                message.Text=$"Generated locally ({generated.Length} characters). Save entry to keep this password.";
            }catch(ArgumentException ex){message.Text=ex.Message;}
            catch(InvalidOperationException ex){message.Text=ex.Message;}
            catch{message.Text="Unable to generate password. Your current password was not changed.";}
        }
        var generate=Action("Generate password",Generate);ModuleDesign.Use(generate,ModuleDesign.PrimaryStyle);var configure=Action("Generator options",()=>{if(Available())options.Visibility=options.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;});Add(top,generate,configure);
        var presets=Row();foreach(int size in new[]{16,24,32,64}){int preset=size;var button=Action(size.ToString(),()=>{if(!Available())return;mode.SelectedIndex=0;length.Text=preset.ToString();upper.IsChecked=lower.IsChecked=digits.IsChecked=symbols.IsChecked=ambiguous.IsChecked=true;extra.Clear();exclude.Clear();Update();});privateActions.Add(button);presets.Children.Add(button);}
        privateActions.AddRange(new Control[]{mode,length,words,separator,upper,lower,digits,symbols,ambiguous,capitalize,generate,configure});
        System.Windows.Automation.AutomationProperties.SetName(mode,"Generation type");System.Windows.Automation.AutomationProperties.SetName(length,"Password length");System.Windows.Automation.AutomationProperties.SetName(words,"Passphrase word count");System.Windows.Automation.AutomationProperties.SetName(separator,"Passphrase separator");System.Windows.Automation.AutomationProperties.SetName(extra,"Additional allowed characters");System.Windows.Automation.AutomationProperties.SetName(exclude,"Excluded characters");
        Add(options,Text("Generation type",12,Muted,true),mode,Text("Random password presets",12,Muted,true),presets,passwordOptions,phraseOptions);Add(root,Text("Password Studio",15,Ink,true),summary,top,options,message);Update();return Panel(root);
    }
    private void Edit(VaultEntry? existing){
        if(!store.Unlocked||detail==null||editorToolbar==null||editing)return;ClearDetail();var title=Field(existing?.Title??"");var user=Field(existing?.User??"");var pass=Secret(existing?.Password??"");var url=Field(existing?.Url??"");var category=Field(existing?.Category??"");var notes=Field(existing?.Notes??"",true);var totp=Secret(existing?.Totp??"");var favorite=new CheckBox{Content="Favorite entry",IsChecked=existing?.Favorite??false,Margin=new Thickness(0,3,0,3)};
        var folder=Field(existing?.FolderPath??folderFilter??"");var tags=Field(existing?.Tags??"");
        editorSecrets.AddRange(new[]{pass,totp});editorFields.AddRange(new[]{title,user,url,category,notes,folder,tags});SetEditing(true);
        privateActions.Add(favorite);
        var identity=EntrySection("01","Account identity","Choose how this entry appears in your library.");
        EntryField(identity,"Title (required)","A recognizable account or service name.",title);
        EntryField(identity,"Username / email","Optional sign-in identifier.",user);
        EntryField(identity,"Website","Optional website or sign-in address.",url);
        EntryField(identity,"Category","Type your own category or select an existing one.",category);
        var knownCategories=store.Entries.Select(e=>e.Category.Trim()).Where(c=>c.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c=>c,StringComparer.OrdinalIgnoreCase).ToArray();
        if(knownCategories.Length>0){var picker=new ComboBox{ItemsSource=knownCategories,MinHeight=32,Margin=new Thickness(0,0,0,8)};System.Windows.Automation.AutomationProperties.SetName(picker,"Existing categories");picker.SelectionChanged+=(_,_)=>{if(picker.SelectedItem is string value)category.Text=value;};identity.Children.Add(PrivateControl(picker));}
        AddOrganizationEditor(identity,folder,tags);identity.Children.Add(favorite);
        var credentials=EntrySection("02","Password & vault design","Enter a password or generate a new one locally.");
        EntryField(credentials,"Password","Masked while editing. The design tier is only a local heuristic.",pass);
        credentials.Children.Add(BuildPasswordStudio(pass));StrengthHint(pass,credentials);
        var details=EntrySection("03","Additional information","Optional recovery notes or other private details.");
        EntryField(details,"Secure notes","Encrypted with the rest of the entry.",notes);
        var twoFactor=EntrySection("04","Authenticator (2FA)","Optional Base32 secret for local 30-second TOTP codes.");
        EntryField(twoFactor,"Authenticator secret (Base32)","Leave blank if you do not want to store a secret.",totp);
        Add(detail,Text("Credential workspace · only Save entry writes encrypted data",12,Muted),ResponsiveColumns(Panel(identity),Panel(credentials)),ResponsiveColumns(Panel(details),Panel(twoFactor)));
        var msg=Text("",12,Accent);editorMessage=msg;msg.Margin=new Thickness(4,0,4,4);
        var save=Action("Save entry",()=>{try{if(privacyHidden||!store.Unlocked||!editing)return;if(title.Text.Trim().Length==0)throw new ArgumentException("Title is required.");if(totp.Password.Length>0){var bytes=VaultTools.DecodeBase32(totp.Password);CryptographicOperations.ZeroMemory(bytes);}var e=new VaultEntry(existing?.Id??Guid.NewGuid(),title.Text.Trim(),user.Text,pass.Password,url.Text,category.Text,notes.Text,totp.Password,favorite.IsChecked==true){FolderPath=VaultOrganization.Folder(folder.Text),Tags=VaultOrganization.Tags(tags.Text)};var items=store.Entries.Where(x=>x.Id!=e.Id).Append(e);store.Save(items);sealEntry=e.Id;ClearEditor();refreshing=true;try{if(search!=null)search.Clear();if(favorites!=null)favorites.IsChecked=false;if(categories!=null)categories.SelectedIndex=0;ClearOrganizationFilters();}finally{refreshing=false;}Refresh(e.Id);}catch(ArgumentException ex){msg.Text=ex.Message;}catch(FormatException ex){msg.Text=ex.Message;}catch{msg.Text="Save failed. Existing encrypted data was not replaced.";}});ModuleDesign.Use(save,ModuleDesign.PrimaryStyle);privateActions.Add(save);ApplyEditorPrivacy();
        var bar=new DockPanel();var buttons=Row();DockPanel.SetDock(buttons,Dock.Right);Add(buttons,save,Action("Cancel",()=>{pass.Clear();totp.Clear();ShowDetail();}));bar.Children.Add(buttons);bar.Children.Add(Text(existing==null?"New entry":"Edit entry",20,Ink,true));Add(editorToolbar,bar,msg);editorToolbar.Visibility=Visibility.Visible;if(!privacyHidden)title.Focus();
    }
    private void ShowAudit(){if(!store.Unlocked||detail==null||editing)return;ClearDetail();auditView=true;var results=VaultTools.Audit(store.Entries);if(auditStat!=null)auditStat.Text=store.Entries.Count==0?"Empty":results.Count==0?"No flags":$"{results.Count} flagged";Add(detail,Text("Security audit",26,Ink,true),Text("Offline checks · no passwords leave this device",13,Muted),Text($"{store.Entries.Count} entries · {results.Count} flagged",20,Accent,true),Text("Flags are local heuristics, not a breach check or proof of password strength. No stored authenticator does not mean the account lacks 2FA.",13,Muted));foreach(var item in results){var card=Stack();Add(card,Text(privacyHidden?"Hidden entry":item.Title,15,Ink,true),Text(string.Join(" · ",item.Flags),13,Accent),Action("Inspect entry",()=>{if(!store.Unlocked)return;refreshing=true;try{search?.Clear();if(favorites!=null)favorites.IsChecked=false;if(categories!=null)categories.SelectedIndex=0;ClearOrganizationFilters();}finally{refreshing=false;}Refresh(item.Id);}));detail.Children.Add(Panel(card));}if(results.Count==0)Add(detail,Text("No issues found by these checks.",14,Muted));Add(detail,Action("Back to entry",ShowDetail));}
    private void ChangeMaster(){if(!store.Unlocked||detail==null||editing)return;ClearDetail();var old=Secret();var next=Secret();var again=Secret();editorSecrets.AddRange(new[]{old,next,again});SetEditing(true);var msg=Text("",12,Accent);editorMessage=msg;Add(detail,Text("Change master password",25,Ink,true),Text("Your vault will be re-encrypted using a fresh salt. Existing exported backups still require their original password.",14,Muted),Text("Current master password",12,Muted),PrivateControl(old),Text("New master password (12+ characters)",12,Muted),PrivateControl(next));StrengthHint(next,detail,true);var change=Action("Change and lock",()=>{if(privacyHidden||!store.Unlocked||!editing)return;try{if(next.Password!=again.Password)throw new ArgumentException("New passwords do not match.");store.ChangePassword(old.Password,next.Password);Lock();if(status!=null)status.Text="Master password changed. Unlock with your new password.";}catch(CryptographicException){old.Clear();msg.Text="Current password is incorrect.";}catch(ArgumentException ex){msg.Text=ex.Message;}catch{msg.Text="Password change failed. Check file access and storage.";}});privateActions.Add(change);Add(detail,Text("Confirm new password",12,Muted),PrivateControl(again),msg,change,Action("Cancel",ShowDetail));ApplyEditorPrivacy();}
    private void Persist(System.Collections.Generic.IEnumerable<VaultEntry> entries,Guid? id=null){try{store.Save(entries);Refresh(id);}catch{if(status!=null)status.Text="Save failed. Existing encrypted data retained.";}}
    private void ShowRecovery(){
        if(closing||editing||!IsVisible||AuthenticationBusy)return;
        // Never retain a live decryption key or editable credential during restoration.
        if(store.Unlocked)Lock();
        Reset();shell.Background=VaultDoorArt.Backdrop();
        var form=Stack();form.MaxWidth=620;form.Margin=new Thickness(16);
        Add(form,Text("ZMT  /  SECURITY · RECOVERY",12,Accent,true),Text("Restore encrypted backup",26,Ink,true),
            Text("Choose an existing .zvault file. Its original master password is required. This replaces the whole vault; entries are not merged.",14,Muted),
            Text("If a current vault exists, an encrypted recovery copy will be saved before replacement, even if the current file is damaged.",13,Muted));
        string? source=null;
        var info=Text("No backup selected",13,Muted);
        var password=Secret();password.MinHeight=42;master=password;System.Windows.Automation.AutomationProperties.SetName(password,"Backup master password");
        var message=Text("No changes have been made.",12,Accent);status=message;
        var restore=Action("Verify & restore backup",()=>{});ModuleDesign.Use(restore,ModuleDesign.PrimaryStyle);restore.IsEnabled=false;
        var browse=Action("Choose .zvault file…",()=>{
            if(closing||!IsVisible||!ReferenceEquals(master,password))return;
            var dialog=new OpenFileDialog{Filter="Encrypted Z Vault (*.zvault)|*.zvault",CheckFileExists=true,Multiselect=false};
            var recoveryDir=Path.Combine(Path.GetDirectoryName(vaultPath)!,"recovery");if(Directory.Exists(recoveryDir))dialog.InitialDirectory=recoveryDir;
            if(dialog.ShowDialog(OwnerWindow)!=true||closing||!IsVisible||!ReferenceEquals(master,password))return;
            source=null;password.Clear();restore.IsEnabled=false;
            try{
                var file=new FileInfo(dialog.FileName);
                if(string.Equals(file.FullName,Path.GetFullPath(vaultPath),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose a backup rather than the active vault.");
                if(file.Length<52||file.Length>VaultStore.MaxBytes)throw new InvalidDataException("Backup size is outside the supported vault limits.");
                source=file.FullName;info.Text=$"{file.Name}\n{file.Length:N0} bytes · Modified {file.LastWriteTime:g}\nNot verified yet";
                restore.IsEnabled=true;message.Text="Enter the master password used when this backup was created.";password.Focus();
            }catch(ArgumentException ex){info.Text="No usable backup selected";message.Text=ex.Message;}
            catch(InvalidDataException ex){info.Text="No usable backup selected";message.Text=ex.Message;}
            catch{info.Text="No usable backup selected";message.Text="Unable to read backup file information.";}
        });
        restore.Click+=(_,_)=>{
            if(source==null||closing||store.Unlocked||!IsVisible||!ReferenceEquals(master,password))return;
            if(password.Password.Length==0){message.Text="Enter the backup's master password.";return;}
            if(!ModuleDesign.Confirm(OwnerWindow,"Replace vault?","Restore this encrypted backup? This replaces the current vault, not merges it. A recovery copy of the current file will be kept if it exists. You will need the backup's master password to unlock afterward."))return;
            if(closing||store.Unlocked||!IsVisible||!ReferenceEquals(master,password)||password.Password.Length==0||OwnerWindow.WindowState==WindowState.Minimized)return;
            restore.IsEnabled=false;browse.IsEnabled=false;
            bool committed=false;string? recovery=null;
            try{
                recovery=VaultRecovery.Restore(vaultPath,source,password.Password);committed=true;
            }catch(CryptographicException){message.Text="Incorrect backup password or damaged encrypted backup. Current vault was not replaced.";}
            catch(InvalidDataException){message.Text="Backup format or contents are invalid. Current vault was not replaced.";}
            catch(System.Text.Json.JsonException){message.Text="Backup entries are invalid. Current vault was not replaced.";}
            catch(ArgumentException ex){message.Text=ex.Message;}
            catch{message.Text="Restore failed. Check file access and storage. Any completed recovery copy is retained in the vault recovery folder.";}
            finally{password.Clear();restore.IsEnabled=source!=null;browse.IsEnabled=true;}
            if(committed){ShowLock();if(status!=null)status.Text=recovery==null?"Backup restored. Unlock with the backup's master password.":"Backup restored. Previous file saved in recovery/ under the vault folder. Unlock with the backup's master password.";}
        };
        Add(form,browse,Panel(info),Text("Backup master password",13,Muted),password,message,restore,
            Action("Back to unlock",ShowLock),Text("Recovery copies: %LOCALAPPDATA%\\ZMultiTool\\module-data\\secure-vault\\recovery · Keep the original master password for each copy.",11,Muted));
        var card=Panel(form);card.MaxWidth=680;card.HorizontalAlignment=HorizontalAlignment.Center;card.VerticalAlignment=VerticalAlignment.Center;
        shell.Children.Add(new ScrollViewer{Content=card,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
    }
    private void Export(){if(!store.Unlocked||editing)return;try{var dialog=new SaveFileDialog{Filter="Encrypted Z Vault (*.zvault)|*.zvault",FileName=$"vault-backup-{DateTime.Now:yyyyMMdd-HHmmss}.zvault",OverwritePrompt=true};if(dialog.ShowDialog(OwnerWindow)==true&&store.Unlocked){store.Export(dialog.FileName);if(status!=null)status.Text="Encrypted backup saved. Keep your master password.";}}catch{if(status!=null)status.Text="Backup failed. Choose a new file name and check permissions.";}}
    private void CopyCode(VaultEntry entry){if(privacyHidden||!store.Unlocked)return;try{Copy(VaultTools.Totp(entry.Totp,DateTimeOffset.UtcNow.ToUnixTimeSeconds()));}catch(FormatException){if(status!=null)status.Text="Invalid authenticator secret.";}}
    private void Copy(string value){if(privacyHidden||!store.Unlocked||string.IsNullOrEmpty(value))return;try{Clipboard.SetText(value);clipboardSequence=GetClipboardSequenceNumber();clipboardAge.Restart();if(status!=null)status.Text="Copied · attempts clipboard clearing after "+preferences.ClipboardSeconds+" seconds if unchanged.";}catch{if(status!=null)status.Text="Clipboard unavailable.";}}
    private void ClearClipboard(){if(clipboardSequence is uint sequence){try{if(GetClipboardSequenceNumber()==sequence)Clipboard.Clear();clipboardSequence=null;clipboardAge.Reset();}catch{/* Clipboard may be busy; timer retries while this module remains alive. */}}}
    private void SuspendCountdown(){
        countdownTimer.Stop();displayedTotpPeriod=null;displayedTotpEntry=null;displayedTotpValid=false;
        if(code!=null)code.Text=PrivacyMask;
        countdownRing?.Update(null);if(countdownSeconds!=null)countdownSeconds.Text="";
        if(countdownPanel!=null)countdownPanel.Visibility=Visibility.Hidden;
    }
    private void ClearCountdown(){SuspendCountdown();countdownRing=null;countdownSeconds=null;countdownPanel=null;}
    private void UpdateCode(){
        if(closing||code==null||selected==null||!store.Unlocked||privacyHidden||!IsLoaded||!IsVisible||attachedWindow?.WindowState==WindowState.Minimized){SuspendCountdown();return;}
        var frame=TotpCountdown.At(DateTimeOffset.UtcNow);
        // HMAC only once per UTC period (or a different entry), not once per animation frame.
        if(displayedTotpPeriod!=frame.Period||displayedTotpEntry!=selected.Id){
            displayedTotpPeriod=frame.Period;displayedTotpEntry=selected.Id;
            try{code.Text=VaultTools.Totp(selected.Totp,frame.UnixSeconds);displayedTotpValid=true;}
            catch{code.Text="Invalid authenticator secret";displayedTotpValid=false;}
        }
        if(!displayedTotpValid){countdownTimer.Stop();countdownRing?.Update(null);if(countdownSeconds!=null)countdownSeconds.Text="";if(countdownPanel!=null)countdownPanel.Visibility=Visibility.Hidden;return;}
        if(countdownPanel!=null)countdownPanel.Visibility=Visibility.Visible;
        if(countdownSeconds!=null){string label=frame.Seconds+"s";if(countdownSeconds.Text!=label)countdownSeconds.Text=label;}
        bool animate=preferences.Quality!=VaultAnimationQuality.Off&&SystemParameters.ClientAreaAnimation;
        // Reduced motion uses the existing one-second security timer, without a frame timer.
        countdownRing?.Update(animate?frame:frame with {Remaining=frame.Seconds});
        if(animate){var interval=TimeSpan.FromMilliseconds(preferences.Quality switch{VaultAnimationQuality.Low=>100,VaultAnimationQuality.High=>33,_=>50});if(countdownTimer.Interval!=interval)countdownTimer.Interval=interval;if(!countdownTimer.IsEnabled)countdownTimer.Start();}else countdownTimer.Stop();
    }
    private void Tick(){if(closing)return;if(clipboardSequence!=null&&clipboardAge.Elapsed>=TimeSpan.FromSeconds(preferences.ClipboardSeconds))ClearClipboard();if(revealAge.IsRunning&&revealAge.Elapsed>=TimeSpan.FromSeconds(10))HidePassword();if(store.Unlocked&&preferences.ShouldLock(!IsVisible,attachedWindow?.WindowState==WindowState.Minimized,idle.Elapsed)){Lock();return;}UpdateCode();}
    internal void Lock(){if(closing)return;CancelAuthentication();ClearClipboard();HidePassword();ClearEditor();if(store.Unlocked){store.Lock();ShowLock();}else{master?.Clear();confirm?.Clear();}}
    internal void Cleanup(){if(closing)return;closing=true;countdownTimer.Stop();timer.Stop();DetachWindow();ClearClipboard();store.Dispose();Reset();var pending=authenticationWorker;if(pending!=null&&!pending.IsCompleted){_ = pending.ContinueWith(_=>lease.Dispose(),TaskScheduler.Default);}else lease.Dispose();}
}
