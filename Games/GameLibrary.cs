using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.Win32;

namespace LayoutGuard;

internal sealed class DetectedGame
{
    public string Name { get; set; } = "";
    public string ProcessName { get; set; } = "";
    public string ProcessPath { get; set; } = "";
    public string Store { get; set; } = "";
    public string StoreId { get; set; } = "";
    public string SteamAppId { get; set; } = "";
}

internal static class GameLibrary
{
    private static readonly object MergeLock = new();

    private static readonly Regex PairRegex = new(
        "\"([^\"]+)\"\\s+\"((?:\\\\.|[^\"])*)\"",
        RegexOptions.Compiled);

    private static readonly Regex PathKeyRegex = new(
        "\"path\"\\s+\"((?:\\\\.|[^\"])*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex NumberPathRegex = new(
        "\"(\\d+)\"\\s+\"((?:\\\\.|[^\"])*)\"",
        RegexOptions.Compiled);

    private sealed class UninstallEntry
    {
        public string Key = "";
        public string Name = "";
        public string Publisher = "";
        public string Location = "";
        public string? IconExe;
    }

    public static List<DetectedGame> Scan()
    {
        var found = new List<DetectedGame>();
        var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(DetectedGame? game)
        {
            if (game is null)
                return;

            game.Name = game.Name.Trim();
            game.ProcessName = WindowInfo.NormalizeProcessName(game.ProcessName);
            game.ProcessPath = game.ProcessPath.Trim().Replace('/', '\\');
            game.Store = game.Store.Trim();
            game.StoreId = game.StoreId.Trim();
            game.SteamAppId = game.SteamAppId.Trim();

            if (game.Name.Length == 0 || game.ProcessName.Length == 0 || game.ProcessPath.Length == 0)
                return;
            if (game.Name.Length > 80)
                game.Name = game.Name[..80];
            if (!File.Exists(game.ProcessPath))
                return;
            if (IsLauncherName(game.Name) || JunkExe(game.ProcessName))
                return;

            string identity = game.Store.Length > 0 && game.StoreId.Length > 0
                ? game.Store + ":" + game.StoreId
                : "path:" + game.ProcessPath;
            if (!paths.Add(game.ProcessPath) || !identities.Add(identity))
                return;

            found.Add(game);
        }

        var uninstall = new List<UninstallEntry>();
        Try("uninstall", () => uninstall.AddRange(ReadUninstall()));
        Try("steam", () => ScanSteam(Add));
        Try("epic", () => ScanEpic(Add));
        Try("gog", () => ScanGog(Add));
        Try("xbox", () => ScanXbox(Add));
        Try("riot", () => ScanRiot(Add));
        Try("ubisoft", () => ScanUbisoft(Add, uninstall));
        Try("rockstar", () => ScanRockstar(Add, uninstall));
        Try("origin", () => ScanOrigin(Add, uninstall));
        Try("stores", () => ScanPublishers(Add, uninstall));

        Log.Write($"library scan found {found.Count}");
        return found;
    }

    public static int Merge(AppSettings settings, IReadOnlyList<DetectedGame> found)
    {
        lock (MergeLock)
        {
            settings.Games ??= [];
            settings.IgnoredGames ??= [];
            settings.ExcludedProcesses ??= [];

            int added = 0;
            foreach (DetectedGame game in found)
            {
                if (IsExcluded(settings, game.ProcessName))
                    continue;

                GameRule? existing = settings.Games
                    .Where(rule => SameGame(rule, game))
                    .OrderBy(rule => rule.AutoDetected)
                    .FirstOrDefault();
                if (existing is not null)
                {
                    if (Enrich(existing, game))
                        added++;
                    CoverArt.AttachCached(existing);
                    int removed = settings.Games.RemoveAll(rule =>
                        !ReferenceEquals(rule, existing) && SameGame(rule, game));
                    if (removed > 0)
                        added++;
                    continue;
                }

                if (IsIgnored(settings, game))
                    continue;

                var rule = new GameRule
                {
                    Name = game.Name,
                    ProcessName = game.ProcessName,
                    WindowTitleContains = "",
                    Enabled = true,
                    AutoDetected = true,
                    ProcessPath = game.ProcessPath,
                    Store = game.Store,
                    StoreId = game.StoreId,
                    SteamAppId = game.SteamAppId,
                    LastSeenUtcTicks = DateTime.UtcNow.Ticks
                };
                CoverArt.AttachCached(rule);
                settings.Games.Add(rule);
                added++;
            }

            return added;
        }
    }

    public static void Ignore(AppSettings settings, GameRule rule)
    {
        settings.IgnoredGames ??= [];
        string storeKey = StoreKey(rule.Store, rule.StoreId);
        if (storeKey.Length > 0)
            AddKey(settings, storeKey);

        bool shared = settings.Games.Any(other =>
            !ReferenceEquals(other, rule) &&
            other.SameProcess(rule.ProcessName));
        if (!shared)
            AddKey(settings, ProcessKey(rule.ProcessName));
    }

    public static void UnignoreProcess(AppSettings settings, string process)
    {
        string key = ProcessKey(process);
        if (key.Length == 0)
            return;

        settings.IgnoredGames ??= [];
        settings.IgnoredGames.RemoveAll(item =>
            item.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsProcessIgnored(AppSettings settings, string process)
    {
        string key = ProcessKey(process);
        if (key.Length == 0)
            return false;

        settings.IgnoredGames ??= [];
        return settings.IgnoredGames.Any(item =>
            item.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public static string Fold(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        var chars = new char[value.Length];
        int count = 0;
        foreach (char c in value)
        {
            if (char.IsLetterOrDigit(c))
                chars[count++] = char.ToLowerInvariant(c);
        }

        return new string(chars, 0, count);
    }

    private static void Try(string store, Action scan)
    {
        try
        {
            scan();
        }
        catch (Exception ex)
        {
            Log.Write($"library {store} failed: {ex.Message}");
        }
    }

    private static bool SameGame(GameRule rule, DetectedGame game)
    {
        bool ruleStore = rule.Store.Length > 0 && rule.StoreId.Length > 0;
        bool gameStore = game.Store.Length > 0 && game.StoreId.Length > 0;
        if (ruleStore && gameStore)
        {
            return rule.Store.Equals(game.Store, StringComparison.OrdinalIgnoreCase) &&
                   rule.StoreId.Equals(game.StoreId, StringComparison.OrdinalIgnoreCase);
        }

        if (SameInstall(rule.ProcessPath, game.ProcessPath))
            return true;

        string process = WindowInfo.NormalizeProcessName(rule.ProcessName);
        return process.Length > 0 &&
               process.Equals(game.ProcessName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameInstall(string pathA, string pathB)
    {
        if (string.IsNullOrWhiteSpace(pathA) || string.IsNullOrWhiteSpace(pathB))
            return false;

        string? steamA = SteamGameFolder(pathA);
        string? steamB = SteamGameFolder(pathB);
        if (steamA is not null && steamA.Equals(steamB, StringComparison.OrdinalIgnoreCase))
            return true;

        string dirA = Path.GetDirectoryName(pathA) ?? "";
        string dirB = Path.GetDirectoryName(pathB) ?? "";
        if (dirA.Length == 0 || dirB.Length == 0)
            return false;
        if (dirA.Equals(dirB, StringComparison.OrdinalIgnoreCase))
            return true;

        return IsNearChild(dirA, dirB) || IsNearChild(dirB, dirA);
    }

    private static bool IsNearChild(string parent, string child)
    {
        string root = parent.TrimEnd('\\') + "\\";
        if (!child.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return false;

        int depth = child[root.Length..].Count(ch => ch == '\\');
        return depth <= 2;
    }

    private static string? SteamGameFolder(string path)
    {
        const string marker = "\\steamapps\\common\\";
        int index = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return null;

        string rest = path[(index + marker.Length)..];
        int slash = rest.IndexOf('\\');
        string folder = slash < 0 ? rest : rest[..slash];
        return folder.Length == 0 ? null : path[..(index + marker.Length)] + folder;
    }

    private static bool Enrich(GameRule rule, DetectedGame game)
    {
        bool changed = false;

        changed |= SetIfEmpty(rule.Store, game.Store, value => rule.Store = value);
        changed |= SetIfEmpty(rule.StoreId, game.StoreId, value => rule.StoreId = value);
        if (string.IsNullOrWhiteSpace(rule.SteamAppId) || rule.SteamAppId == "0")
            changed |= SetIfEmpty("", game.SteamAppId, value => rule.SteamAppId = value);
        if (string.IsNullOrWhiteSpace(rule.ProcessPath) || !File.Exists(rule.ProcessPath))
            changed |= SetIfEmpty("", game.ProcessPath, value => rule.ProcessPath = value);
        if (string.IsNullOrWhiteSpace(rule.ProcessName))
            changed |= SetIfEmpty("", game.ProcessName, value => rule.ProcessName = value);

        string name = rule.Name.Trim();
        string process = WindowInfo.NormalizeProcessName(rule.ProcessName);
        if ((name.Length == 0 ||
             name.Equals(process, StringComparison.OrdinalIgnoreCase) ||
             rule.AutoDetected) &&
            !name.Equals(game.Name, StringComparison.Ordinal))
        {
            rule.Name = game.Name;
            changed = true;
        }

        return changed;
    }

    private static bool SetIfEmpty(string current, string value, Action<string> assign)
    {
        if (!string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(value))
            return false;

        assign(value);
        return true;
    }

    private static bool IsIgnored(AppSettings settings, DetectedGame game)
    {
        string storeKey = StoreKey(game.Store, game.StoreId);
        string processKey = ProcessKey(game.ProcessName);
        return settings.IgnoredGames.Any(key =>
            (storeKey.Length > 0 && key.Equals(storeKey, StringComparison.OrdinalIgnoreCase)) ||
            (processKey.Length > 0 && key.Equals(processKey, StringComparison.OrdinalIgnoreCase)));
    }

    private static bool IsExcluded(AppSettings settings, string process)
    {
        foreach (string excluded in settings.ExcludedProcesses)
        {
            if (process.Equals(
                    WindowInfo.NormalizeProcessName(excluded),
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string StoreKey(string store, string id)
    {
        store = store.Trim();
        id = id.Trim();
        return store.Length == 0 || id.Length == 0
            ? ""
            : $"{store}:{id}".ToLowerInvariant();
    }

    private static string ProcessKey(string process)
    {
        process = WindowInfo.NormalizeProcessName(process);
        return process.Length == 0 ? "" : "process:" + process.ToLowerInvariant();
    }

    private static void AddKey(AppSettings settings, string key)
    {
        if (key.Length == 0)
            return;

        if (!settings.IgnoredGames.Any(item => item.Equals(key, StringComparison.OrdinalIgnoreCase)))
            settings.IgnoredGames.Add(key);
    }

    private static void ScanSteam(Action<DetectedGame?> add)
    {
        foreach (string steamapps in SteamLibraries())
        {
            IEnumerable<string> manifests;
            try
            {
                manifests = Directory.EnumerateFiles(steamapps, "appmanifest_*.acf");
            }
            catch
            {
                continue;
            }

            foreach (string manifest in manifests)
            {
                try
                {
                    Dictionary<string, string> map = ReadPairs(File.ReadAllText(manifest));
                    map.TryGetValue("appid", out string? appId);
                    map.TryGetValue("name", out string? name);
                    map.TryGetValue("installdir", out string? installDir);
                    map.TryGetValue("StateFlags", out string? flagsText);

                    if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(installDir))
                        continue;
                    if (appId == "228980")
                        continue;

                    name = string.IsNullOrWhiteSpace(name) ? installDir.Trim() : name.Trim();
                    if (IsSteamTool(name))
                        continue;
                    if (int.TryParse(flagsText, out int flags) && (flags & 4) == 0)
                        continue;

                    string folder = Path.Combine(steamapps, "common", installDir);
                    if (!Directory.Exists(folder))
                        continue;

                    string? exe = FindExecutable(folder, name);
                    if (exe is null)
                        continue;

                    add(new DetectedGame
                    {
                        Name = name,
                        ProcessPath = exe,
                        ProcessName = exe,
                        Store = "Steam",
                        StoreId = appId,
                        SteamAppId = appId
                    });
                }
                catch (Exception ex)
                {
                    Log.Write($"steam manifest skipped: {ex.Message}");
                }
            }
        }
    }

    private static IEnumerable<string> SteamLibraries()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? steam = RegistryValue(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath")
            ?? RegistryValue(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
            ?? RegistryValue(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

        if (!string.IsNullOrWhiteSpace(steam))
        {
            steam = steam.Replace('/', '\\');
            roots.Add(steam);

            foreach (string vdf in new[]
            {
                Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                Path.Combine(steam, "config", "libraryfolders.vdf")
            })
            {
                if (!File.Exists(vdf))
                    continue;

                foreach (string path in LibraryPaths(File.ReadAllText(vdf)))
                    roots.Add(path);
            }
        }

        foreach (string root in roots)
        {
            string apps = Path.Combine(root, "steamapps");
            if (Directory.Exists(apps))
                yield return apps;
        }
    }

    private static IEnumerable<string> LibraryPaths(string text)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in PathKeyRegex.Matches(text))
        {
            string path = CleanPath(UnescapeVdf(match.Groups[1].Value));
            if (path.Length > 0 && seen.Add(path))
                yield return path;
        }

        foreach (Match match in NumberPathRegex.Matches(text))
        {
            string path = CleanPath(UnescapeVdf(match.Groups[2].Value));
            if (path.Length >= 3 && path[1] == ':' && seen.Add(path))
                yield return path;
        }
    }

    private static void ScanEpic(Action<DetectedGame?> add)
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic",
            "EpicGamesLauncher",
            "Data",
            "Manifests");

        if (!Directory.Exists(dir))
            return;

        foreach (string file in Directory.EnumerateFiles(dir, "*.item"))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
                JsonElement root = doc.RootElement;
                if (JsonFlag(root, "bIsIncompleteInstall"))
                    continue;

                string name = JsonString(root, "DisplayName");
                string install = CleanPath(JsonString(root, "InstallLocation"));
                string launch = JsonString(root, "LaunchExecutable").Replace('/', '\\').Trim();
                string app = JsonString(root, "AppName");
                if (name.Length == 0 || install.Length == 0 || launch.Length == 0)
                    continue;
                if (!Path.IsPathRooted(launch))
                    launch = Path.Combine(install, launch);
                if (!File.Exists(launch))
                    continue;

                add(new DetectedGame
                {
                    Name = name,
                    ProcessPath = launch,
                    ProcessName = launch,
                    Store = "Epic",
                    StoreId = app
                });
            }
            catch (Exception ex)
            {
                Log.Write($"epic manifest skipped: {ex.Message}");
            }
        }
    }

    private static void ScanGog(Action<DetectedGame?> add)
    {
        foreach (RegistryKey hive in Hives())
        {
            foreach (string path in new[]
            {
                @"SOFTWARE\GOG.com\Games",
                @"SOFTWARE\WOW6432Node\GOG.com\Games"
            })
            {
                using RegistryKey? root = hive.OpenSubKey(path);
                if (root is null)
                    continue;

                foreach (string id in root.GetSubKeyNames())
                {
                    using RegistryKey? game = root.OpenSubKey(id);
                    if (game is null)
                        continue;

                    string name = (game.GetValue("gameName") as string ?? "").Trim();
                    string exe = (game.GetValue("exe") as string ?? "").Trim().Trim('"').Replace('/', '\\');
                    string folder = CleanPath(game.GetValue("path") as string ?? "");
                    string gameId = (game.GetValue("gameID") as string ?? id).Trim();
                    if (exe.Length == 0)
                        continue;
                    if (!Path.IsPathRooted(exe) && folder.Length > 0)
                        exe = Path.Combine(folder, exe);
                    if (!File.Exists(exe))
                        continue;
                    if (name.Length == 0)
                        name = PrettyFolder(folder.Length > 0 ? folder : Path.GetDirectoryName(exe) ?? exe);

                    add(new DetectedGame
                    {
                        Name = name,
                        ProcessPath = exe,
                        ProcessName = exe,
                        Store = "GOG",
                        StoreId = gameId
                    });
                }
            }
        }
    }

    private static void ScanXbox(Action<DetectedGame?> add)
    {
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                    continue;

                string root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                if (!Directory.Exists(root))
                    continue;

                foreach (string gameDir in Directory.EnumerateDirectories(root))
                    AddXboxGame(add, gameDir);
            }
            catch (Exception ex)
            {
                Log.Write($"xbox drive skipped: {ex.Message}");
            }
        }
    }

    private static void AddXboxGame(Action<DetectedGame?> add, string gameDir)
    {
        string config = new[]
        {
            Path.Combine(gameDir, "MicrosoftGame.config"),
            Path.Combine(gameDir, "Content", "MicrosoftGame.config")
        }.FirstOrDefault(File.Exists) ?? "";

        string name = PrettyFolder(gameDir);
        string? exe = null;

        if (config.Length > 0)
        {
            try
            {
                var doc = System.Xml.Linq.XDocument.Load(config);
                string? title = doc.Descendants()
                    .FirstOrDefault(element => element.Name.LocalName == "ShellVisuals")
                    ?.Attribute("DefaultDisplayName")?.Value;
                if (!string.IsNullOrWhiteSpace(title) &&
                    !title.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase))
                {
                    name = title.Trim();
                }

                string? relative = doc.Descendants()
                    .FirstOrDefault(element =>
                        element.Name.LocalName == "Executable" &&
                        !string.Equals(element.Attribute("IsDevOnly")?.Value, "true", StringComparison.OrdinalIgnoreCase))
                    ?.Attribute("Name")?.Value;

                exe = ResolveXboxExe(gameDir, relative);
            }
            catch (Exception ex)
            {
                Log.Write($"xbox config skipped: {ex.Message}");
            }
        }

        exe ??= FindExecutable(
            Directory.Exists(Path.Combine(gameDir, "Content"))
                ? Path.Combine(gameDir, "Content")
                : gameDir,
            name);

        if (exe is null)
            return;

        add(new DetectedGame
        {
            Name = name,
            ProcessPath = exe,
            ProcessName = exe,
            Store = "Xbox",
            StoreId = PrettyFolder(gameDir)
        });
    }

    private static string? ResolveXboxExe(string gameDir, string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return null;

        relative = relative.Replace('/', '\\').Trim();
        string content = Path.Combine(gameDir, "Content");
        foreach (string candidate in new[]
        {
            Path.IsPathRooted(relative) ? relative : Path.Combine(gameDir, relative),
            Path.Combine(content, relative),
            Path.Combine(content, Path.GetFileName(relative))
        })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static void ScanRiot(Action<DetectedGame?> add)
    {
        string metadata = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Riot Games",
            "Metadata");

        if (Directory.Exists(metadata))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(metadata, "*.json", SearchOption.AllDirectories);
            }
            catch
            {
                files = [];
            }

            foreach (string file in files)
            {
                try
                {
                    if (new FileInfo(file).Length > 512 * 1024)
                        continue;

                    string text = File.ReadAllText(file);
                    Match pathMatch = Regex.Match(
                        text,
                        "\"product_install_full_path\"\\s*:\\s*\"([^\"]+)\"");
                    if (!pathMatch.Success)
                        continue;

                    string install = CleanPath(pathMatch.Groups[1].Value);
                    if (!Directory.Exists(install))
                        continue;

                    string product = Regex.Match(text, "\"product_id\"\\s*:\\s*\"([^\"]+)\"")
                        .Groups[1].Value;
                    string name = RiotTitle(product, install);
                    string? exe = FindExecutable(install, name);
                    if (exe is null)
                        continue;

                    add(new DetectedGame
                    {
                        Name = name,
                        ProcessPath = exe,
                        ProcessName = exe,
                        Store = "Riot",
                        StoreId = product.Length > 0 ? product : name
                    });
                }
                catch
                {
                }
            }
        }

        (string Relative, string Name, string Exe)[] known =
        [
            ("VALORANT\\live", "VALORANT", "VALORANT.exe"),
            ("League of Legends\\Game", "League of Legends", "League of Legends.exe"),
            ("LoR\\live", "Legends of Runeterra", "LoR.exe")
        ];

        foreach (string root in CandidateRoots("Riot Games"))
        {
            if (!Directory.Exists(root))
                continue;

            foreach ((string relative, string name, string exeName) in known)
            {
                string exe = Path.Combine(root, relative, exeName);
                if (!File.Exists(exe))
                    continue;

                add(new DetectedGame
                {
                    Name = name,
                    ProcessPath = exe,
                    ProcessName = exe,
                    Store = "Riot",
                    StoreId = name
                });
            }
        }
    }

    private static string RiotTitle(string productId, string installPath)
    {
        string id = productId.ToLowerInvariant();
        if (id.Contains("valorant"))
            return "VALORANT";
        if (id.Contains("league"))
            return "League of Legends";
        if (id.Contains("bacon") || id.Contains("lor"))
            return "Legends of Runeterra";
        if (id.Contains("lion"))
            return "2XKO";

        string folder = Path.GetFileName(installPath.TrimEnd('\\'));
        if (folder.Equals("live", StringComparison.OrdinalIgnoreCase) ||
            folder.Equals("game", StringComparison.OrdinalIgnoreCase))
        {
            folder = Path.GetFileName(Path.GetDirectoryName(installPath) ?? installPath);
        }

        return string.IsNullOrWhiteSpace(folder) ? "Riot" : folder;
    }

    private static void ScanUbisoft(Action<DetectedGame?> add, List<UninstallEntry> uninstall)
    {
        foreach (RegistryKey hive in Hives())
        {
            foreach (string path in new[]
            {
                @"SOFTWARE\Ubisoft\Launcher\Installs",
                @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs"
            })
            {
                using RegistryKey? root = hive.OpenSubKey(path);
                if (root is null)
                    continue;

                foreach (string id in root.GetSubKeyNames())
                {
                    using RegistryKey? game = root.OpenSubKey(id);
                    string dir = CleanPath(game?.GetValue("InstallDir") as string ?? "");
                    if (dir.Length == 0 || !Directory.Exists(dir))
                        continue;

                    string name = LookupName(uninstall, dir) ?? PrettyFolder(dir);
                    string? exe = FindExecutable(dir, name);
                    if (exe is null)
                        continue;

                    add(new DetectedGame
                    {
                        Name = name,
                        ProcessPath = exe,
                        ProcessName = exe,
                        Store = "Ubisoft",
                        StoreId = id
                    });
                }
            }
        }
    }

    private static void ScanRockstar(Action<DetectedGame?> add, List<UninstallEntry> uninstall)
    {
        foreach (RegistryKey hive in Hives())
        {
            foreach (string path in new[]
            {
                @"SOFTWARE\Rockstar Games",
                @"SOFTWARE\WOW6432Node\Rockstar Games"
            })
            {
                using RegistryKey? root = hive.OpenSubKey(path);
                if (root is null)
                    continue;

                foreach (string name in root.GetSubKeyNames())
                {
                    if (IsLauncherName(name))
                        continue;

                    using RegistryKey? game = root.OpenSubKey(name);
                    string dir = CleanPath(
                        game?.GetValue("InstallFolder") as string
                        ?? game?.GetValue("InstallDir") as string
                        ?? "");
                    if (dir.Length == 0 || !Directory.Exists(dir) || BoringLocation(dir))
                        continue;

                    string title = LookupName(uninstall, dir) ?? name;
                    string? exe = FindExecutable(dir, title);
                    if (exe is null)
                        continue;

                    add(new DetectedGame
                    {
                        Name = title,
                        ProcessPath = exe,
                        ProcessName = exe,
                        Store = "Rockstar",
                        StoreId = name
                    });
                }
            }
        }
    }

    private static void ScanOrigin(Action<DetectedGame?> add, List<UninstallEntry> uninstall)
    {
        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Origin",
            "LocalContent");
        if (!Directory.Exists(root))
            return;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(root, "*.mfst", SearchOption.AllDirectories);
        }
        catch
        {
            return;
        }

        foreach (string file in files)
        {
            try
            {
                Dictionary<string, string> map = ParseLoose(File.ReadAllText(file));
                if (!map.TryGetValue("dipinstallpath", out string? dir) &&
                    !map.TryGetValue("installpath", out dir))
                {
                    continue;
                }

                dir = CleanPath(dir);
                if (dir.Length == 0 || !Directory.Exists(dir))
                    continue;

                string name = First(map, "title", "itemname", "name", "displayname")
                    ?? LookupName(uninstall, dir)
                    ?? PrettyFolder(dir);
                if (IsLauncherName(name))
                    continue;

                string? exe = FindExecutable(dir, name);
                if (exe is null)
                    continue;

                map.TryGetValue("id", out string? id);
                add(new DetectedGame
                {
                    Name = name,
                    ProcessPath = exe,
                    ProcessName = exe,
                    Store = "EA",
                    StoreId = id ?? ""
                });
            }
            catch
            {
            }
        }
    }

    private static void ScanPublishers(Action<DetectedGame?> add, List<UninstallEntry> entries)
    {
        foreach (UninstallEntry entry in entries)
        {
            string? store = StoreFromPublisher(entry.Publisher);
            if (store is null || entry.Location.Length == 0 || IsLauncherName(entry.Name))
                continue;
            if (BoringLocation(entry.Location) || !Directory.Exists(entry.Location))
                continue;

            string? exe = PreferIcon(entry.IconExe, entry.Location)
                ?? FindExecutable(entry.Location, entry.Name);
            if (exe is null)
                continue;

            add(new DetectedGame
            {
                Name = entry.Name,
                ProcessPath = exe,
                ProcessName = exe,
                Store = store,
                StoreId = entry.Key
            });
        }
    }

    private static List<UninstallEntry> ReadUninstall()
    {
        var list = new List<UninstallEntry>();
        string[] paths =
        [
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        ];

        foreach (RegistryKey hive in Hives())
        {
            foreach (string path in paths)
            {
                try
                {
                    using RegistryKey? root = hive.OpenSubKey(path);
                    if (root is null)
                        continue;

                    foreach (string sub in root.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? app = root.OpenSubKey(sub);
                            if (app is null)
                                continue;
                            if (app.GetValue("SystemComponent") is int system && system == 1)
                                continue;

                            string name = (app.GetValue("DisplayName") as string ?? "").Trim();
                            if (name.Length == 0)
                                continue;

                            string location = CleanPath(app.GetValue("InstallLocation") as string ?? "");
                            if (location.Length > 0 && !Directory.Exists(location))
                                location = "";

                            list.Add(new UninstallEntry
                            {
                                Key = sub,
                                Name = name,
                                Publisher = (app.GetValue("Publisher") as string ?? "").Trim(),
                                Location = location,
                                IconExe = ExeFromIcon(app.GetValue("DisplayIcon") as string ?? "")
                            });
                        }
                        catch
                        {
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Write($"uninstall read failed: {ex.Message}");
                }
            }
        }

        return list;
    }

    private static string? StoreFromPublisher(string publisher)
    {
        string value = publisher.ToLowerInvariant();
        if (value.Contains("ubisoft"))
            return "Ubisoft";
        if (value.Contains("electronic arts") || value.Contains("ea sports") ||
            value == "ea" || value.StartsWith("ea "))
            return "EA";
        if (value.Contains("blizzard"))
            return "Battle.net";
        if (value.Contains("rockstar"))
            return "Rockstar";
        if (value.Contains("riot games"))
            return "Riot";
        return null;
    }

    private static string? LookupName(List<UninstallEntry> entries, string directory)
    {
        string norm = directory.TrimEnd('\\');
        string? best = null;
        int bestLen = -1;

        foreach (UninstallEntry entry in entries)
        {
            if (entry.Location.Length == 0 || IsLauncherName(entry.Name))
                continue;

            bool same = norm.Equals(entry.Location, StringComparison.OrdinalIgnoreCase);
            bool inside = norm.StartsWith(entry.Location + "\\", StringComparison.OrdinalIgnoreCase);
            bool covers = entry.Location.StartsWith(norm + "\\", StringComparison.OrdinalIgnoreCase);
            if (!same && !inside && !covers)
                continue;

            if (entry.Location.Length > bestLen)
            {
                bestLen = entry.Location.Length;
                best = entry.Name;
            }
        }

        return best;
    }

    private static string? FindExecutable(string directory, string gameName)
    {
        if (!Directory.Exists(directory))
            return null;

        string normGame = Fold(gameName);
        string normDir = Fold(Path.GetFileName(directory.TrimEnd('\\')));
        string? best = null;
        int bestScore = int.MinValue;
        int bestDepth = int.MaxValue;
        int dirs = 0;
        int exes = 0;

        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((directory, 0));

        while (queue.Count > 0 && dirs < 250 && exes < 300)
        {
            (string dir, int depth) = queue.Dequeue();
            if (bestScore >= 100 && depth > bestDepth)
                break;

            dirs++;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(dir, "*.exe");
            }
            catch
            {
                continue;
            }

            foreach (string exe in files)
            {
                if (++exes > 300)
                    break;

                string file = Path.GetFileNameWithoutExtension(exe);
                if (JunkExe(file))
                    continue;

                int score = ScoreExe(file, exe, normGame, normDir, depth);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = exe;
                    bestDepth = depth;
                }
            }

            if (depth >= 4 || (bestScore >= 100 && depth >= bestDepth))
                continue;

            IEnumerable<string> children;
            try
            {
                children = Directory.EnumerateDirectories(dir);
            }
            catch
            {
                continue;
            }

            foreach (string child in children)
            {
                if (SkipDirectory(Path.GetFileName(child)))
                    continue;

                try
                {
                    if (File.GetAttributes(child).HasFlag(FileAttributes.ReparsePoint))
                        continue;
                }
                catch
                {
                    continue;
                }

                queue.Enqueue((child, depth + 1));
            }
        }

        return best;
    }

    private static int ScoreExe(string file, string path, string normGame, string normDir, int depth)
    {
        string norm = Fold(file);
        int score = 40 - depth * 8;

        if (norm.Length > 0 && (norm == normGame || norm == normDir))
            score += 100;
        else if (norm.Length >= 4 && normGame.Length >= 4 &&
                 (normGame.Contains(norm, StringComparison.Ordinal) ||
                  norm.Contains(normGame, StringComparison.Ordinal)))
            score += 45;

        if (file.Contains("shipping", StringComparison.OrdinalIgnoreCase))
            score += 70;
        if (file.Contains("win64", StringComparison.OrdinalIgnoreCase))
            score += 10;
        if (file.Contains("launcher", StringComparison.OrdinalIgnoreCase))
            score -= 30;

        try
        {
            long megabytes = new FileInfo(path).Length / (1024 * 1024);
            score += (int)Math.Min(25, megabytes);
        }
        catch
        {
        }

        return score;
    }

    private static bool JunkExe(string fileName)
    {
        string name = fileName.ToLowerInvariant();
        string[] parts =
        [
            "uninstall", "unins", "crashreport", "crashpad", "crashhandler",
            "unitycrash", "easyanticheat", "battleye", "vcredist", "vc_redist",
            "dotnet", "dxsetup", "touchup", "bugreport", "redist", "setup",
            "installer", "notification_helper", "crashuploader", "start_protected",
            "eac_", "beservice"
        ];

        foreach (string part in parts)
        {
            if (name.Contains(part, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool SkipDirectory(string name)
    {
        return name.Equals("_CommonRedist", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Redist", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("_Redist", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Redistributables", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("DirectX", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("DotNet", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("EasyAntiCheat", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("BattlEye", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("__Installer", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Installers", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSteamTool(string name)
    {
        string value = name.ToLowerInvariant();
        return value.Contains("redistributable") ||
               value.Contains("dedicated server") ||
               value.Contains("proton") ||
               value.Contains("steamworks common") ||
               value.Contains("steam linux runtime") ||
               value.Contains("source sdk");
    }

    private static bool IsLauncherName(string name)
    {
        string value = name.Trim().ToLowerInvariant();
        if (value.Contains("redistributable"))
            return true;
        if (value.Contains("launcher") && !value.Contains("game"))
            return true;

        return value is "origin" or "ea app" or "ea desktop" or "ubisoft connect"
            or "battle.net" or "battlenet" or "riot client" or "steam"
            or "epic games launcher" or "gog galaxy" or "rockstar games launcher"
            or "social club";
    }

    private static bool BoringLocation(string path)
    {
        string value = path.ToLowerInvariant();
        return value.Contains("\\windows\\") ||
               value.Contains("\\common files\\") ||
               value.Contains("\\microsoft sql") ||
               value.Contains("\\dotnet\\");
    }

    private static string? PreferIcon(string? icon, string location)
    {
        if (string.IsNullOrWhiteSpace(icon) || !File.Exists(icon))
            return null;

        string full = Path.GetFullPath(icon);
        string root = Path.GetFullPath(location).TrimEnd('\\') + "\\";
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return null;
        if (JunkExe(Path.GetFileNameWithoutExtension(full)))
            return null;

        return full;
    }

    private static string? ExeFromIcon(string icon)
    {
        if (string.IsNullOrWhiteSpace(icon))
            return null;

        string trimmed = icon.Trim().Trim('"');
        int comma = trimmed.LastIndexOf(',');
        if (comma > 2 && int.TryParse(trimmed[(comma + 1)..].Trim().Trim('"'), out _))
            trimmed = trimmed[..comma].Trim().Trim('"');

        trimmed = trimmed.Replace('/', '\\');
        if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(trimmed))
            return null;

        return trimmed;
    }

    private static Dictionary<string, string> ReadPairs(string text)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in PairRegex.Matches(text))
            map[match.Groups[1].Value] = UnescapeVdf(match.Groups[2].Value);

        return map;
    }

    private static Dictionary<string, string> ParseLoose(string text)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in text.Split(['\r', '\n', '&', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = raw.IndexOf('=');
            if (eq <= 0)
                continue;

            string key = raw[..eq].Trim().TrimStart('[').Trim();
            if (key.Length == 0)
                continue;

            map[key] = Uri.UnescapeDataString(raw[(eq + 1)..].Trim());
        }

        return map;
    }

    private static string? First(Dictionary<string, string> map, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (map.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
    }

    private static string UnescapeVdf(string value)
        => value.Replace("\\\"", "\"").Replace("\\\\", "\\");

    private static string CleanPath(string value)
        => value.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');

    private static string PrettyFolder(string directory)
    {
        string name = Path.GetFileName(directory.TrimEnd('\\'));
        return name.Replace('_', ' ').Trim();
    }

    private static string? RegistryValue(RegistryKey hive, string path, string name)
    {
        try
        {
            using RegistryKey? key = hive.OpenSubKey(path);
            return key?.GetValue(name) as string;
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> CandidateRoots(string folder)
    {
        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), folder);

        string x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (x86.Length > 0)
            yield return Path.Combine(x86, folder);

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                continue;

            yield return Path.Combine(drive.RootDirectory.FullName, folder);
        }
    }

    private static RegistryKey[] Hives() => [Registry.LocalMachine, Registry.CurrentUser];

    private static bool JsonFlag(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
            return false;

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.String => string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static string JsonString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind != JsonValueKind.String)
        {
            return "";
        }

        return value.GetString()?.Trim() ?? "";
    }
}
