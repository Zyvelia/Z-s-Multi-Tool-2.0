using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ZMultiTool;
public partial class App : Application
{
    internal static string ClientVersion=>typeof(App).Assembly.GetName().Version?.ToString(3)??"unknown";
    public static bool SafeMode { get; private set; }
    public static string LogPath => Path.Combine(AppDataMigration.Root, "logs", "crash.log");
    private StartupRunMarker? runMarker;
    private static string CrashMarker=>Path.Combine(Path.GetDirectoryName(LogPath)!,"recovery.pending");
    private static void MarkCrash(){try{Directory.CreateDirectory(Path.GetDirectoryName(CrashMarker)!);File.WriteAllText(CrashMarker,"Previous unhandled exception.");}catch{}}
    private static (string Id,string Operation)? managementRequest,restartRequest;
    private static bool recoveryRestart;
    internal static void RequestRecoveryRestart()=>recoveryRestart=true;
    internal static void CancelRecoveryRestart()=>recoveryRestart=false;
    internal static (string Id,string Operation)? TakeManagementRequest(){var value=managementRequest;managementRequest=null;return value;}
    internal static bool CanRestartClient()=>Environment.ProcessPath is string path&&(string.Equals(Path.GetFileName(path),"ZMultiTool.exe",StringComparison.OrdinalIgnoreCase)||string.Equals(Path.GetFileName(path),"dotnet.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(typeof(App).Assembly.Location));
    internal static void ScheduleManagementRestart(string id,string operation){ModulePackages.RequireId(id);if(operation is not ("uninstall" or "rollback" or "update" or "online"))throw new InvalidOperationException("Unknown module action.");restartRequest=(id,operation);}
    internal static void CancelManagementRestart()=>restartRequest=null;
    private System.Threading.Mutex? instanceMutex;
    private bool ownsMutex, dataReady;
    private static bool loggingReady;
    private static readonly object LogGate = new();
    public static void WriteDiagnostic(string context, Exception? error = null)
    {
        if(!loggingReady)return;
        try { lock(LogGate) {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            if(File.Exists(LogPath) && new FileInfo(LogPath).Length > 2*1024*1024) File.Move(LogPath, LogPath+".previous",true);
            File.AppendAllText(LogPath, $"[{DateTimeOffset.Now:O}] v{ClientVersion} {context}\n{error}\n");
        }} catch { /* Logging must not cause a second crash. */ }
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        NativeWindowTheme.Register();
        // The replacement process must wait for the previous process to release loaded DLL handles.
        if(e.Args.Length==5&&e.Args[0]=="--resume-module"&&ModulePackages.ValidId(e.Args[1])&&e.Args[2] is ("uninstall" or "rollback" or "update" or "online")&&e.Args[3]=="--wait-for-pid"&&int.TryParse(e.Args[4],out int pid)&&pid>0&&pid!=Environment.ProcessId){
            try{using var previous=System.Diagnostics.Process.GetProcessById(pid);if(!previous.WaitForExit(20000)){MessageBox.Show("Previous ZMT process is still running. Close it and reopen ZMT.");Shutdown(1);return;}}catch(ArgumentException){}catch(Exception ex){WriteDiagnostic("Restart wait",ex);Shutdown(1);return;}
            managementRequest=(e.Args[1],e.Args[2]);
        }
        bool offline=e.Args.Contains("--data-recovery",StringComparer.OrdinalIgnoreCase);
        if(offline&&e.Args.Length==3&&e.Args[1]=="--wait-for-pid"&&int.TryParse(e.Args[2],out int recoveryPid)&&recoveryPid>0&&recoveryPid!=Environment.ProcessId){
            try{using var previous=System.Diagnostics.Process.GetProcessById(recoveryPid);if(!previous.WaitForExit(20000)){MessageBox.Show("Previous ZMT process is still running. Close it first.");Shutdown(1);return;}}catch(ArgumentException){}catch(Exception ex){WriteDiagnostic("Recovery restart wait",ex);Shutdown(1);return;}
        }
        instanceMutex=new System.Threading.Mutex(false,@"Local\ZsMultiTool.CSharp.Preview");
        try{ownsMutex=instanceMutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){ownsMutex=true;}
        if(!ownsMutex){MessageBox.Show("Z Multi Tool is already running. Close it before opening another instance.");Shutdown(0);return;}
        try{AppDataMigration.Initialize();AppDataLayout.Initialize(AppDataMigration.Root);dataReady=true;loggingReady=true;}
        catch(Exception ex){MessageBox.Show("Z Multi Tool could not safely migrate its application data. No existing data will be overwritten.\n\n"+ex.Message+"\n\nClose ZMT and review the folders in %LOCALAPPDATA%. See APPDATA_MIGRATION.md in the source package.","Z Multi Tool — data migration",MessageBoxButton.OK,MessageBoxImage.Error);Shutdown(1);return;}
        var recovery=new DataRecovery(AppDataMigration.Root);
        if(offline||recovery.Pending){StartupUri=new Uri("DataRecoveryWindow.xaml",UriKind.Relative);SafeMode=true;}
        else
        SafeMode = Array.Exists(e.Args, a=>string.Equals(a,"--safe-mode",StringComparison.OrdinalIgnoreCase));
        runMarker=new StartupRunMarker(Path.Combine(Path.GetDirectoryName(LogPath)!,"session.pending"));
        if(!SafeMode&&(File.Exists(CrashMarker)||runMarker.Pending)){
            var choice=MessageBox.Show("The previous run did not shut down normally. This can also happen after a forced close or power loss. Start in safe mode? Native modules, artwork and motion will be disabled.","Z Multi Tool — recovery",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.Yes);
            SafeMode=choice==MessageBoxResult.Yes;
        }
        try{runMarker.Begin();}catch(Exception ex){WriteDiagnostic("Session marker unavailable",ex);}
        DispatcherUnhandledException += (_, args) => {
            MarkCrash();WriteDiagnostic("Unhandled UI exception",args.Exception);
            args.Handled=true;
            try { MessageBox.Show("The application encountered an unexpected error and will close.\n\nCrash log: "+LogPath+"\n\n"+args.Exception.Message,"Z Multi Tool — crash report",MessageBoxButton.OK,MessageBoxImage.Error); }
            finally { Shutdown(1); }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => {MarkCrash();WriteDiagnostic("Unhandled process exception",args.ExceptionObject as Exception);};
        if(SafeMode) RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        WriteDiagnostic(SafeMode?"Safe mode startup":"Normal startup");
        if(!SafeMode)try{new SplashScreen("Assets/startup-brand.png").Show(true);}catch(Exception ex){WriteDiagnostic("Startup artwork unavailable",ex);}
        base.OnStartup(e);
    }
    protected override void OnExit(ExitEventArgs e)
    {
        WriteDiagnostic($"Application exit: {e.ApplicationExitCode}");
        if(ownsMutex&&dataReady&&runMarker!=null&&e.ApplicationExitCode==0)try{runMarker.Complete();File.Delete(CrashMarker);}catch(Exception ex){WriteDiagnostic("Session marker cleanup",ex);}
        if(ownsMutex)instanceMutex?.ReleaseMutex();instanceMutex?.Dispose();
        if(e.ApplicationExitCode==0&&recoveryRestart&&CanRestartClient())try{
            var path=Environment.ProcessPath!;var launch=new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=false};
            if(string.Equals(Path.GetFileName(path),"dotnet.exe",StringComparison.OrdinalIgnoreCase))launch.ArgumentList.Add(typeof(App).Assembly.Location);
            foreach(var arg in new[]{"--data-recovery","--wait-for-pid",Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)})launch.ArgumentList.Add(arg);
            using var child=System.Diagnostics.Process.Start(launch);
        }catch(Exception ex){WriteDiagnostic("Recovery restart",ex);MessageBox.Show("Could not open offline recovery: "+ex.Message);}
        else if(e.ApplicationExitCode==0&&restartRequest is { } request&&CanRestartClient())try{
            var path=Environment.ProcessPath!;var launch=new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=false};
            if(string.Equals(Path.GetFileName(path),"dotnet.exe",StringComparison.OrdinalIgnoreCase))launch.ArgumentList.Add(typeof(App).Assembly.Location);
            foreach(var arg in new[]{"--resume-module",request.Id,request.Operation,"--wait-for-pid",Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)})launch.ArgumentList.Add(arg);
            using var child=System.Diagnostics.Process.Start(launch);
        }catch(Exception ex){WriteDiagnostic("Management restart",ex);MessageBox.Show("Could not restart ZMT: "+ex.Message+". Open ZMT manually and retry the action.");}
        base.OnExit(e);
    }
}
