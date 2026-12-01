using System.Text.Json;

namespace LayoutGuard;

internal sealed class UpdateState
{
    public string Version { get; set; } = "";
    public bool ApplyOnNextLaunch { get; set; }
    public bool Installer { get; set; }
    public string FileName { get; set; } = "";
}

internal static class UpdateStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string Folder =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LayoutGuard",
            "updates");

    public static string PackagePath => FilePath(CurrentFileName);

    public static string FilePath(string fileName)
        => Path.Combine(Folder, string.IsNullOrWhiteSpace(fileName) ? "LayoutGuard.exe" : fileName);

    public static string CurrentFileName
    {
        get
        {
            string name = Load().FileName;
            return string.IsNullOrWhiteSpace(name) ? "LayoutGuard.exe" : name;
        }
    }
    public static string StatePath => Path.Combine(Folder, "state.json");
    public static string ResultPath => Path.Combine(Folder, "apply.result");
    public static string ScriptPath => Path.Combine(Folder, "apply.ps1");

    public static UpdateState Load()
    {
        try
        {
            if (!File.Exists(StatePath))
                return new UpdateState();

            return JsonSerializer.Deserialize<UpdateState>(File.ReadAllText(StatePath), Json)
                   ?? new UpdateState();
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "update state load failed");
            return new UpdateState();
        }
    }

    public static void Save(UpdateState state)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string json = JsonSerializer.Serialize(state, Json);
            string temporary = StatePath + ".tmp";
            File.WriteAllText(temporary, json);
            File.Move(temporary, StatePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "update state save failed");
        }
    }

    public static bool IsReady(Version version)
    {
        UpdateState state = Load();
        string path = FilePath(state.FileName);
        return state.Version == AppVersion.Text(version) &&
               File.Exists(path) &&
               LooksLikePackage(path);
    }

    public static bool IsScheduled(Version version)
    {
        UpdateState state = Load();
        return state.ApplyOnNextLaunch && state.Version == AppVersion.Text(version);
    }

    public static void Remember(Version version, bool applyOnNextLaunch, bool installer, string fileName)
    {
        UpdateState state = Load();
        state.Version = AppVersion.Text(version);
        state.ApplyOnNextLaunch = applyOnNextLaunch;
        state.Installer = installer;
        state.FileName = string.IsNullOrWhiteSpace(fileName)
            ? installer ? ReleaseFeed.SetupName : ReleaseFeed.PortableName
            : Path.GetFileName(fileName);
        Save(state);

        foreach (string name in new[] { ReleaseFeed.AssetName, ReleaseFeed.PortableName, ReleaseFeed.SetupName })
        {
            if (name.Equals(state.FileName, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                string other = FilePath(name);
                if (File.Exists(other))
                    File.Delete(other);
            }
            catch
            {
            }
        }
    }

    public static string? InstalledDirectory()
    {
        string? path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        string? directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
            return null;

        return File.Exists(Path.Combine(directory, "unins000.exe")) ? directory : null;
    }

    public static bool LooksLikePackage(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 256 * 1024)
                return false;

            Span<byte> header = stackalloc byte[2];
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return stream.Read(header) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
        }
        catch
        {
            return false;
        }
    }
}
