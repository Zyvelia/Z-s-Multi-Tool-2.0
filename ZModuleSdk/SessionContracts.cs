namespace ZModuleSdk;

// Optional host 5.7.0+ extension. Existing SDK 1 interfaces and assembly identity remain unchanged.
// Trusted in-process code: this is not a security boundary.
public interface IModuleSessionAware { void AttachSession(IModuleSessionContext session); }
public interface IModuleSessionContext
{
    string ModuleId { get; }
    Version HostVersion { get; }
    IModuleActivityHost Activity { get; }
    bool Supports(string capability);
    // Cancelled after close guards accept, before Dispose. Callbacks must be fast and nonblocking.
    CancellationToken Lifetime { get; }
}
