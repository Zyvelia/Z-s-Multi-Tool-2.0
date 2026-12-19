namespace ZModuleSdk;
// Optional combined media host contract. Separate child identity preserves download privacy permissions.
public interface IMediaComponentSession
{
    IModuleSessionContext? DownloaderSession { get; }
    void ActivateDownloads();
}
public interface IMediaCenterModule : IWorkspaceToolModule { }
