namespace LayoutGuard;

internal sealed class GameRule
{
    public string Name { get; set; } = "";
    public string ProcessName { get; set; } = "";
    public string WindowTitleContains { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public bool AutoDetected { get; set; }

    public string ProcessPath { get; set; } = "";

    public string Store { get; set; } = "";

    public string StoreId { get; set; } = "";

    public string SteamAppId { get; set; } = "";

    public string PosterPath { get; set; } = "";

    public long LastSeenUtcTicks { get; set; }

    public string ProcessKey => WindowInfo.NormalizeProcessName(
        string.IsNullOrWhiteSpace(ProcessName) ? ProcessPath : ProcessName);

    public bool SameProcess(string? process)
    {
        string other = WindowInfo.NormalizeProcessName(process);
        return ProcessKey.Length > 0 && ProcessKey.Equals(other, StringComparison.OrdinalIgnoreCase);
    }

    public string DisplayName(bool useUntitled = true, int maxLength = 0)
    {
        string name = Name.Trim();
        if (name.Length == 0)
            name = WindowInfo.NormalizeProcessName(ProcessName);
        if (name.Length == 0)
            name = WindowTitleContains.Trim();
        if (name.Length == 0 && useUntitled)
            name = Locale.T("untitled");

        if (maxLength > 0 && name.Length > maxLength)
            name = name[..maxLength] + "…";

        return name;
    }

    public bool HasSteamLibrary =>
        Store.Equals("Steam", StringComparison.OrdinalIgnoreCase) &&
        IsDigits(StoreId) && StoreId != "0";

    public bool HasGogLibrary =>
        Store.Equals("GOG", StringComparison.OrdinalIgnoreCase) && IsDigits(StoreId);

    public bool HasLibraryCover => HasSteamLibrary || HasGogLibrary;

    public string? PosterSteamId
    {
        get
        {
            if (IsDigits(SteamAppId) && SteamAppId != "0")
                return SteamAppId;
            if (Store.Equals("Steam", StringComparison.OrdinalIgnoreCase) && IsDigits(StoreId))
                return StoreId;
            return null;
        }
    }

    public string? LaunchSteamId =>
        HasSteamLibrary ? StoreId :
        IsDigits(SteamAppId) && SteamAppId != "0" ? SteamAppId : null;

    public bool CanLaunch =>
        (!string.IsNullOrWhiteSpace(ProcessPath) && File.Exists(ProcessPath)) ||
        LaunchSteamId is not null;

    public void ClearFailedPosterSearch()
    {
        if (!HasLibraryCover && SteamAppId == "0")
            SteamAppId = "";
    }

    public static bool IsDigits(string? value)
        => !string.IsNullOrEmpty(value) && value.All(char.IsDigit);
}
