namespace ZMultiTool;

// Host-owned metadata only. Searching never loads modules or accesses their content.
internal sealed record WorkspaceTool(string ModuleId, string Id, string Title, string Keywords, Version MinimumVersion);
internal static class WorkspaceTools
{
    private static readonly Version NotesVersion = new(2,2,1);
    private static readonly Version SystemVersion = new(2,0,0);
    private static readonly Version GamingVersion = new(2,0,0);
    private static readonly Version MediaVersion = new(3,0,0);
    private static readonly Version MediaToolsVersion = new(3,2,0);
    private static readonly WorkspaceTool[] Routes =
    {
        new("media-player", "library", "Media Center library", "music videos playlists albums", MediaVersion),
        new("media-player", "downloads", "Media Center downloads", "download audio video queue yt-dlp", MediaVersion),
        new("media-player", "imports", "Media Center imports", "automatic downloads playlist inbox recovery", MediaToolsVersion),
        new("media-player", "now-playing", "Media Center now playing", "lyrics artwork playback", MediaToolsVersion),
        new("media-player", "settings", "Media Center settings", "audio downloads imports performance protection privacy preferences", new(3,4,0)),
        new("media-player", "rescan", "Rescan media library", "folders files stale tracks refresh", MediaToolsVersion),
        new("gaming-hub", "library", "Gaming Center library", "pc rom games favorites", GamingVersion),
        new("gaming-hub", "pc", "Manage PC games", "steam epic discovery game saves", GamingVersion),
        new("gaming-hub", "rom", "Manage emulated games", "rom emulator controller save states", GamingVersion),
        new("gaming-hub", "mods", "Mod Manager", "game mods zip install backup restore", new(2,1,0)),
        new("gaming-hub", "servers", "Game server management", "minecraft console backups", GamingVersion),
        new("system-monitor", "overview", "System overview", "cpu ram hardware performance", SystemVersion),
        new("system-monitor", "processes", "Live processes", "running applications cpu memory", SystemVersion),
        new("system-monitor", "profiles", "Manage process priority and affinity", "process profiles rules cpu topology", SystemVersion),
        new("system-monitor", "graphics", "Graphics telemetry", "gpu nvidia temperature vram", SystemVersion),
        new("system-monitor", "storage", "Drive capacity", "disk storage", SystemVersion),
        new("system-monitor", "network", "Network activity", "network throughput receive send", SystemVersion),
        new("notes", "new", "Create note", "write markdown new document", NotesVersion),
        new("notes", "capture", "Quick capture", "idea jot reminder quick note", NotesVersion),
        new("notes", "switch", "Find and open note", "quick switch search notes", NotesVersion),
        new("notes", "kanban", "Open Kanban boards", "tasks projects deadlines board", new(2,3,0)),
        new("notes", "snippets", "Open code snippets", "code source templates snippets", new(2,4,0)),
        new("notes", "graph", "Open knowledge graph", "notes wiki links backlinks", NotesVersion),
        new("notes", "templates", "Open note templates", "daily note roadmap bug report", NotesVersion),
        new("notes", "settings", "Open Notes settings", "editor font autosave preferences", NotesVersion)
    };
    internal static WorkspaceTool[] For(string id, string version) =>
        Version.TryParse(version, out var v) ? Routes.Where(r => r.ModuleId == id && v >= r.MinimumVersion).ToArray() : Array.Empty<WorkspaceTool>();
    internal static bool Allowed(string id, string version, string tool) => For(id,version).Any(r=>r.Id==tool);
    // Aliases find the existing workspace, not a fabricated sub-feature route.
    internal static string Aliases(string id) => id switch
    {
        "system-monitor" => "cpu gpu ram memory hardware performance resource usage process priority affinity profiles",
        "process-commander" => "process priority affinity running apps",
        "media-player" => "music songs video playback playlists downloads media center",
        "media-downloader" => "download media audio video",
        "media-converter-studio" => "convert audio video mp3 mp4 encode transcode image resize crop png jpeg webp gif contact sheet",
        "image-studio" => "resize crop image convert pictures gif",
        "quick-send" => "send files transfer share",
        "remote-hub" => "remote devices pair connect",
        "gaming-hub" => "launch games game library saves rom emulation servers minecraft",
        "emulator" => "rom gba gbc gb controller",
        "game-server-manager" => "game server console backup",
        "application-manager" => "install uninstall software updates winget",
        "secure-vault" => "password credentials authenticator password generator",
        "notes" => "write markdown checklist templates attachments",
        "ai-chat" => "ollama assistant local model conversation",
        _ => ""
    };
}
