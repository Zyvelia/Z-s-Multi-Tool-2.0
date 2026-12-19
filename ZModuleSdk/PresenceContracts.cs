namespace ZModuleSdk;

// Optional host 6.0.25 capability; cast IModuleSessionContext to this interface.
// No free-form strings are accepted in the original v1 interface. Host owns opt-in and labels.
public interface IModulePresenceContext
{
    IModulePresenceHost Presence { get; }
}
public interface IModulePresenceHost
{
    // Thread-safe. Report true when a real activity starts, false when it ends.
    // Host revokes this handle on session disposal. Never report private content.
    void SetActive(bool active);
}

// Optional host 6.0.27 capability. Report display titles only, never a ROM/executable path.
public enum GamePresencePlatform { GameBoy, GameBoyColor, GameBoyAdvance, Nes, Snes, Genesis, PcProcess, PcManual }
public interface IModuleGamePresenceHost
{
    // Repeated reports for the same game retain its start time. Null clears the session.
    void SetGame(string? title, GamePresencePlatform platform, bool paused=false);
}

// Optional host 6.0.28 capability; local display metadata only, no paths or URLs.
public interface IModuleMediaPresenceHost
{
    void SetMedia(string? title, string? artist, string? album, bool video, bool paused, double position, double duration);
}

// Optional host 6.0.29 capability. Only typed metrics and source display titles.
// Idle revokes the report. Never pass a URL, file name/path, credentials or watcher name.
public enum DownloadPresenceStage { Idle, Resolving, Downloading, Processing, Converting, EmbeddingArtwork, RetryWaiting, CheckingWatcher }
public interface IModuleDownloadPresenceHost
{
    void SetDownload(DownloadPresenceStage stage, string? title, int active, int queued, double? percent, double? bytesPerSecond, bool automatic);
}

// Optional host 6.0.30 capability. No strings, filenames, telemetry or other metadata.
public enum UtilityPresenceStage { Idle, Monitoring, ProcessingImages, ConvertingMedia }
public interface IModuleUtilityPresenceHost
{
    void SetUtility(UtilityPresenceStage stage);
}
