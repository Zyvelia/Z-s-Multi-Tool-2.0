namespace ZModuleSdk;
// Private key changes with the profile or managed process identity.
public sealed record RemoteServerEntry(string Key,string Name,string Kind,bool Running,bool Busy,double? Uptime,long? Memory,bool CanStart,bool CanStop);
public interface IRemoteServerModule { bool RemoteServerReady {get;} RemoteServerEntry[] RemoteServers(); Task<bool> RemoteServerAction(string key,string action,Func<bool> permitted); }
