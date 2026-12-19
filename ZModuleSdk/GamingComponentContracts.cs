namespace ZModuleSdk;
// Optional combined gaming host extensions. Keep SDK assembly identity unchanged.
// Separate emulator presence lease preserves the existing independent privacy opt-ins.
public interface IGamingComponentSession { IModuleSessionContext? EmulatorSession {get;} }
public interface IRemoteEmulatorComponent
{
    bool RemoteEmulatorReady {get;}
    RemoteGameEntry[] RemoteEmulatorGames();
    bool LaunchRemoteEmulatorGame(string key,Func<bool> permitted);
}
