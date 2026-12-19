using System.Windows;
using ZModuleSdk;
namespace ZNotes;
public sealed class NotesModule : IWorkspaceModule, IModuleCloseGuard, IRemoteNotesModule, IWorkspaceToolModule {
 public string Id=>"notes"; NotesWindow? view; Window? window;
 public FrameworkElement CreateView(Window owner)=>view??=new NotesWindow(owner);
 public bool TryCloseView(Window owner){if(view!=null&&!view.TrySave())return false;view=null;return true;}
 public bool CanClose(Window owner)=>view?.TrySave()??true;
 public void Open(Window owner){if(window!=null){window.Activate();return;}var w=new Window{Title="Z / Notes",Width=1220,Height=780,MinWidth=850,MinHeight=550,Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=CreateView(owner)};window=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
 public bool TryRunWorkspaceTool(string toolId)=>view?.TryRunWorkspaceTool(toolId)??false;
 public bool RemoteNotesReady=>view!=null;
 public RemoteNote[] RemoteNotes()=>view?.RemoteNotes()??Array.Empty<RemoteNote>();
 public RemoteNote? SaveRemoteNote(string? id,string title,string body,string? revision)=>view?.SaveRemoteNote(id,title,body,revision);
 public void Dispose(){window?.Close();view=null;}
}
