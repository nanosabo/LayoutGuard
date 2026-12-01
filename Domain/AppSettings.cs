namespace LayoutGuard;

internal sealed class AppSettings
{
    public bool Enabled { get; set; } = true;
    public bool AutoDetectFullscreen { get; set; } = true;
    public bool UseAltShiftFallback { get; set; } = true;
    public bool SetEnglishAsDefaultOnStart { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool OpenWindowOnStart { get; set; } = true;

    public bool ShowOnAllMonitors { get; set; } = true;

    public string Language { get; set; } = "";

    public int PollIntervalMs { get; set; } = 150;
    public int[] ForceDelayMs { get; set; } = [80, 250, 600];
    public List<GameRule> Games { get; set; } = [];

    public List<string> IgnoredGames { get; set; } = [];

    public List<string> ExcludedProcesses { get; set; } =
    [
        "explorer", "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "yandex",
        "steam", "steamwebhelper", "epicgameslauncher", "goggalaxy", "battle.net",
        "riotclient", "riotclientservices", "discord", "obs", "obs64",
        "xboxgamebar", "gamebar", "dwm", "searchhost", "applicationframehost",
        "shellexperiencehost", "startmenuexperiencehost", "vlc", "mpc-hc64", "mpc-hc",
        "zoom", "teams", "slack", "telegram", "code", "devenv"
    ];

    public bool OwnsProcess(string? process)
        => Games.Any(game => game.SameProcess(process));
}
