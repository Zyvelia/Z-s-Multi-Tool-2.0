using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZWorkspaceSample;
public sealed class SampleModule : IWorkspaceModule, IModuleActivityAware, IModuleSessionAware {
    private IModuleActivityHost? activity;
    private IModuleSessionContext? session;
    public void AttachSession(IModuleSessionContext context)=>session=context;
    public void AttachActivity(IModuleActivityHost host)=>activity=host;
    public string Id=>"workspace-sample";
    public FrameworkElement CreateView(Window owner){
        var stack=new StackPanel{Margin=new Thickness(18)};
        stack.Children.Add(ModuleDesign.Heading("Workspace SDK sample"));
        stack.Children.Add(ModuleDesign.Label("Manifest discovery and live shared module controls"));
        stack.Children.Add(ModuleDesign.Label(session==null?"Legacy host":"Session context · Host "+session.HostVersion));
        stack.Children.Add(ModuleDesign.Icon("check",24));
        stack.Children.Add(ModuleDesign.Input("Editable sample"));
        stack.Children.Add(ModuleDesign.Action("Test local action",()=>ModuleDesign.Inform(Window.GetWindow(stack)??owner,"Workspace sample","Shared design controls work."),ModuleDesign.PrimaryStyle));
        stack.Children.Add(ModuleDesign.Progress(value:65));
        stack.Children.Add(ModuleDesign.Action("Send test notification",()=>activity?.Notify("Sample notification","Shared activity service is connected.")));
        stack.Children.Add(ModuleDesign.Action("Run cancellable sample task",async ()=>{
            if(activity==null)return;
            using var task=activity.Begin("SDK sample operation");
            using var linked=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(task.Token,session?.Lifetime??System.Threading.CancellationToken.None);
            try{for(int i=0;i<=10;i++){linked.Token.ThrowIfCancellationRequested();task.Report(i*10,"Sample progress");await System.Threading.Tasks.Task.Delay(300,linked.Token);}task.Complete("Sample finished.");}
            catch(System.OperationCanceledException){task.Cancelled("Sample cancelled.");}
            catch(System.Exception){task.Fail("Sample failed.");}
        }));
        return ModuleDesign.Card(stack);
    }
    public bool TryCloseView(Window owner)=>true;
    public void Open(Window owner){new Window{Owner=owner,Title="Workspace SDK sample",Width=520,Height=300,Content=CreateView(owner)}.ShowDialog();}
    public void Dispose(){}
}
