using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace ZEmulator;
internal sealed class InputSettingsWindow : Window
{
    private readonly InputProfileStore store;
    private readonly InputProfileData draft;
    private readonly ControllerInput controller=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(75)};
    private readonly ComboBox profiles=new(),backend=new(),slot=new();
    private readonly TextBox newName=new(){MinWidth=150};
    private readonly TextBlock live=new(){TextWrapping=TextWrapping.Wrap},message=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button[] keyButtons=new Button[InputMapping.Names.Length];
    private readonly ComboBox[] pads=new ComboBox[InputMapping.Names.Length];
    private readonly TextBlock[] states=new TextBlock[InputMapping.Names.Length];
    private bool updating;private int capture=-1;
    private sealed record Choice(int Code,string Label);
    public InputProfileData? Result{get;private set;}
    public InputSettingsWindow(Window owner,InputProfileStore store,InputProfileData current){
        this.store=store;draft=current.Copy();Owner=owner;Title="Emulator — Input profiles";Width=760;Height=690;MinWidth=590;MinHeight=480;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=Brush("#100C16");Foreground=Brushes.White;
        var root=new DockPanel{Margin=new Thickness(16)};Content=root;
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(message);var actions=new WrapPanel();footer.Children.Add(actions);actions.Children.Add(Btn("Save profiles",Save));actions.Children.Add(Btn("Cancel",Close));
        var content=new StackPanel();root.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        content.Children.Add(new TextBlock{Text="Keyboard & controller",FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});
        content.Children.Add(new TextBlock{Text="Select a profile, then click a key to capture a replacement. Escape cancels capture; F11 is reserved for fullscreen.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        var row=new WrapPanel();content.Children.Add(row);row.Children.Add(Label("Profile"));StyleControl(profiles);profiles.MinWidth=145;row.Children.Add(profiles);StyleControl(newName);row.Children.Add(newName);row.Children.Add(Btn("Save copy as",AddProfile));row.Children.Add(Btn("Delete profile",DeleteProfile));row.Children.Add(Btn("Reset bindings",ResetProfile));
        var devices=new WrapPanel();content.Children.Add(devices);devices.Children.Add(Label("Controller"));StyleControl(backend);backend.ItemsSource=Enum.GetValues<ControllerBackend>();devices.Children.Add(backend);devices.Children.Add(Label("Device"));StyleControl(slot);slot.DisplayMemberPath="Label";slot.SelectedValuePath="Code";devices.Children.Add(slot);
        content.Children.Add(live);content.Children.Add(new TextBlock{Text="Controls use RetroPad names. On Genesis, RetroPad Y = A, B = B, and A = C (three-button pad). Legacy joystick mode is driver-dependent. Use the live raw-input display and remap buttons as needed.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray,Margin=new Thickness(0,4,0,8)});
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(90)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.4,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(70)});content.Children.Add(grid);
        for(int i=0;i<InputMapping.Names.Length+1;i++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});Place(grid,Label("Control"),0,0);Place(grid,Label("Keyboard"),0,1);Place(grid,Label("Controller input"),0,2);Place(grid,Label("Test"),0,3);
        for(int i=0;i<InputMapping.Names.Length;i++){int index=i;Place(grid,Label(InputMapping.Names[i]),i+1,0);var key=Btn("",()=>{capture=index;RefreshKeys();message.Text="Press a key, or Esc to cancel.";});keyButtons[i]=key;Place(grid,key,i+1,1);var pad=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="Code",MinWidth=155};StyleControl(pad);pads[i]=pad;Place(grid,pad,i+1,2);pad.SelectionChanged+=(_,_)=>{if(updating||pad.SelectedValue is not int code)return;var p=draft.Selected;(p.Backend==ControllerBackend.LegacyJoystick?p.Legacy:p.Xbox)[index]=code;};var state=Label("—");states[i]=state;Place(grid,state,i+1,3);}
        profiles.SelectionChanged+=(_,_)=>{if(updating||profiles.SelectedItem is not string name)return;capture=-1;draft.Active=name;Refresh();};
        backend.SelectionChanged+=(_,_)=>{if(updating||backend.SelectedItem is not ControllerBackend b)return;draft.Selected.Backend=b;draft.Selected.Slot=-1;Refresh();};
        slot.SelectionChanged+=(_,_)=>{if(!updating&&slot.SelectedValue is int n)draft.Selected.Slot=n;};
        PreviewKeyDown+=(_,e)=>{if(capture<0)return;e.Handled=true;var k=e.Key;if(k==Key.Escape){capture=-1;message.Text="Capture canceled.";RefreshKeys();return;}if(k==Key.Back||k==Key.Delete){draft.Selected.Keys[capture]="None";}else{if(!InputMapping.UsableKey(k)){message.Text="Choose another key (F11 is reserved).";return;}if(draft.Selected.Keys.Where((_,i)=>i!=capture).Any(x=>InputMapping.ParseKey(x)==k)){message.Text="This key is already assigned. Clear that binding first.";return;}draft.Selected.Keys[capture]=k.ToString();}capture=-1;message.Text="Binding changed. Save to apply.";RefreshKeys();};
        timer.Tick+=(_,_)=>Test();Loaded+=(_,_)=>timer.Start();Closed+=(_,_)=>timer.Stop();Refresh();if(!store.Writable)message.Text=store.Warning;
    }
    private static SolidColorBrush Brush(string color)=>new((Color)ColorConverter.ConvertFromString(color));
    private static TextBlock Label(string text)=>new(){Text=text,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,5,8,5),Foreground=Brushes.White};
    private static void StyleControl(Control c){c.Margin=new Thickness(2,3,6,3);c.Padding=new Thickness(7,4,7,4);}
    private static Button Btn(string text,Action a){var b=new Button{Content=text,Margin=new Thickness(2,3,6,3),Padding=new Thickness(9,6,9,6)};b.Click+=(_,_)=>a();return b;}
    private static void Place(Grid grid,UIElement item,int r,int c){Grid.SetRow(item,r);Grid.SetColumn(item,c);grid.Children.Add(item);}
    private void RefreshKeys(){for(int i=0;i<InputMapping.Names.Length;i++)keyButtons[i].Content=i==capture?"Press key… (Del clears)":draft.Selected.Keys[i]=="None"?"Unbound":draft.Selected.Keys[i];}
    private void Refresh(){updating=true;try{var p=draft.Selected;profiles.ItemsSource=draft.Profiles.Select(x=>x.Name).ToArray();profiles.SelectedItem=p.Name;backend.SelectedItem=p.Backend;slot.ItemsSource=new[]{new Choice(-1,"Auto detect")}.Concat(Enumerable.Range(0,p.Backend==ControllerBackend.XInput?4:16).Select(i=>new Choice(i,$"Device {i+1}"))).ToArray();slot.SelectedValue=p.Slot;slot.IsEnabled=p.Backend!=ControllerBackend.Disabled;var choices=Choices(p.Backend);for(int i=0;i<InputMapping.Names.Length;i++){pads[i].ItemsSource=choices;pads[i].SelectedValue=(p.Backend==ControllerBackend.LegacyJoystick?p.Legacy:p.Xbox)[i];pads[i].IsEnabled=p.Backend!=ControllerBackend.Disabled;}RefreshKeys();}finally{updating=false;}}
    private static Choice[] Choices(ControllerBackend b){var c=new List<Choice>{new(-1,"Unbound")};if(b==ControllerBackend.LegacyJoystick){for(int i=0;i<32;i++)c.Add(new(i,$"Button {i+1}"));}else{foreach(var x in new (int,string)[]{(0,"D-pad Up"),(1,"D-pad Down"),(2,"D-pad Left"),(3,"D-pad Right"),(4,"Start"),(5,"Back / View"),(6,"Left stick click"),(7,"Right stick click"),(8,"Left bumper"),(9,"Right bumper"),(12,"A"),(13,"B"),(14,"X"),(15,"Y"),(40,"Left trigger"),(41,"Right trigger")})c.Add(new(x.Item1,x.Item2));}for(int i=0;i<4;i++){string d=InputMapping.Names[i];c.Add(new(32+i,"Stick / axis "+d));c.Add(new(36+i,"D-pad / POV "+d));c.Add(new(42+i,"Stick or D-pad "+d));}return c.ToArray();}
    private void Test(){var p=draft.Selected;var reading=controller.Read(p);var mask=ControllerInput.Map(p,reading);var names=Choices(p.Backend).Where(c=>c.Code>=0&&c.Code<42&&(reading.Pressed&(1UL<<c.Code))!=0).Select(c=>c.Label);live.Text=reading.Description+" · Pressed: "+(reading.Pressed==0?"None":string.Join(", ",names));for(int i=0;i<InputMapping.Names.Length;i++){bool on=(mask&(1<<InputMapping.RetroIds[i]))!=0;states[i].Text=on?"Pressed":"—";states[i].Foreground=on?Brushes.LightGreen:Brushes.LightGray;}}
    private void AddProfile(){string name=newName.Text.Trim();if(draft.Profiles.Count>=32||string.IsNullOrWhiteSpace(name)||name.Length>64||name.Any(char.IsControl)||draft.Profiles.Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))){message.Text="Choose a unique name (1–64 characters, up to 32 profiles).";return;}draft.Profiles.Add(draft.Selected.Copy(name));draft.Active=name;newName.Clear();capture=-1;Refresh();}
    private void DeleteProfile(){if(draft.Profiles.Count<=1){message.Text="Keep at least one profile.";return;}if(MessageBox.Show(this,"Delete the selected input profile?","Input profiles",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;draft.Profiles.Remove(draft.Selected);draft.Active=draft.Profiles[0].Name;capture=-1;Refresh();}
    private void ResetProfile(){var p=draft.Selected;p.Keys=InputMapping.DefaultKeys();p.Xbox=InputMapping.DefaultXbox();p.Legacy=InputMapping.DefaultLegacy();capture=-1;Refresh();message.Text="Default bindings restored. Save to apply.";}
    private void Save(){try{capture=-1;store.Save(draft);Result=draft.Copy();DialogResult=true;}catch(Exception ex){message.Text=ex.Message;RefreshKeys();}}
}
