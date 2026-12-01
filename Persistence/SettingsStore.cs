using System.Text.Json;

namespace LayoutGuard;

internal static class SettingsStore
{
    private const string FolderName = "LayoutGuard";
    private const string FileName = "settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string SettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            FolderName,
            FileName);

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                var fresh = new AppSettings();
                Normalize(fresh);
                Save(fresh);
                return fresh;
            }

            AppSettings settings = JsonSerializer.Deserialize<AppSettings>(
                File.ReadAllText(SettingsPath), JsonOptions) ?? new AppSettings();

            Normalize(settings);
            return settings;
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "settings load failed");
            var fallback = new AppSettings();
            Normalize(fallback);
            return fallback;
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            string temporary = SettingsPath + ".tmp";
            File.WriteAllText(temporary, json);
            File.Move(temporary, SettingsPath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "settings save failed");
        }
    }

    public static AppSettings Clone(AppSettings source)
    {
        string json = JsonSerializer.Serialize(source, JsonOptions);
        AppSettings clone = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        Normalize(clone);
        return clone;
    }

    public static void Apply(AppSettings target, AppSettings source)
    {
        target.Enabled = source.Enabled;
        target.AutoDetectFullscreen = source.AutoDetectFullscreen;
        target.UseAltShiftFallback = source.UseAltShiftFallback;
        target.SetEnglishAsDefaultOnStart = source.SetEnglishAsDefaultOnStart;
        target.StartWithWindows = source.StartWithWindows;
        target.OpenWindowOnStart = source.OpenWindowOnStart;
        target.ShowOnAllMonitors = source.ShowOnAllMonitors;
        target.Language = source.Language;
        target.PollIntervalMs = source.PollIntervalMs;
        target.ForceDelayMs = source.ForceDelayMs;
        target.Games = source.Games;
        target.IgnoredGames = source.IgnoredGames;
        target.ExcludedProcesses = source.ExcludedProcesses;
    }

    private static void Normalize(AppSettings s)
    {
        s.PollIntervalMs = Math.Clamp(s.PollIntervalMs <= 0 ? 150 : s.PollIntervalMs, 50, 2000);

        if (s.Language is not ("ru" or "en" or "uk"))
        {
            string ui = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            s.Language = ui is "en" or "uk" ? ui : "ru";
        }

        if (s.ForceDelayMs is null || s.ForceDelayMs.Length == 0)
            s.ForceDelayMs = [80, 250, 600];
        else
            s.ForceDelayMs = s.ForceDelayMs.Select(d => Math.Clamp(d, 0, 3000)).ToArray();

        s.Games ??= [];
        s.IgnoredGames ??= [];
        s.ExcludedProcesses ??= [];

        s.IgnoredGames = s.IgnoredGames
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (GameRule game in s.Games)
        {
            game.Name ??= "";
            game.ProcessName ??= "";
            game.WindowTitleContains ??= "";
            game.ProcessPath ??= "";
            game.Store ??= "";
            game.StoreId ??= "";
            game.SteamAppId ??= "";
            game.PosterPath ??= "";
        }
    }
}
