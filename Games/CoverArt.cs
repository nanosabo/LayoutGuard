using System.Drawing.Drawing2D;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace LayoutGuard;

internal static class CoverArt
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly SemaphoreSlim Gate = new(4);
    private static readonly Dictionary<string, Image> Memory = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheLock = new();
    private static Dictionary<string, string>? _search;

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LayoutGuard",
        "covers");

    public static void AttachCached(GameRule rule)
    {
        string? file = CacheFile(rule);
        if (file is not null && File.Exists(file))
            rule.PosterPath = file;
    }

    public static Image? TryLoad(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        lock (Memory)
        {
            if (Memory.TryGetValue(path, out Image? cached))
                return cached;
        }

        try
        {
            Image image = Decode(File.ReadAllBytes(path));
            lock (Memory)
                Memory[path] = image;
            return image;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<bool> DownloadMissingAsync(
        IReadOnlyList<GameRule> games,
        Action<GameRule>? onUpdated,
        CancellationToken cancellationToken)
    {
        List<GameRule> pending = games.Where(NeedsDownload).ToList();
        if (pending.Count == 0)
            return false;

        int changed = 0;
        await Task.WhenAll(pending.Select(async rule =>
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            bool ok = await DownloadOne(rule, cancellationToken);
            if (!ok)
                return;

            Interlocked.Exchange(ref changed, 1);
            onUpdated?.Invoke(rule);
        }));

        return changed == 1;
    }

    public static async Task<bool> RematchAsync(GameRule rule, CancellationToken cancellationToken)
    {
        if (rule.HasLibraryCover)
            return false;

        string? found = await SearchSteam(rule.Name, cancellationToken);
        if (found is null)
        {
            if (LookupSearch(GameLibrary.Fold(rule.Name)) != "0")
                return false;

            if (string.IsNullOrWhiteSpace(rule.PosterPath) && rule.SteamAppId is "" or "0")
                return false;

            rule.SteamAppId = "0";
            rule.PosterPath = "";
            return true;
        }

        if (found == rule.PosterSteamId && File.Exists(rule.PosterPath))
            return false;

        string previousId = rule.SteamAppId;
        string previousPath = rule.PosterPath;
        bool ok = await DownloadSteam(rule, found, cancellationToken);
        if (!ok)
        {
            rule.SteamAppId = previousId;
            rule.PosterPath = previousPath;
            return false;
        }

        return true;
    }

    private static bool NeedsDownload(GameRule rule)
    {
        AttachCached(rule);
        if (File.Exists(rule.PosterPath))
            return false;

        string? steam = rule.PosterSteamId;
        if (steam is not null)
            return !File.Exists(GiveUpFile(Path.Combine(Folder, "steam-" + steam + ".jpg")));

        if (rule.SteamAppId == "0")
            return rule.HasGogLibrary && !File.Exists(GiveUpFile(GogFile(rule)));

        return rule.Name.Trim().Length > 0;
    }

    private static async Task<bool> DownloadOne(GameRule rule, CancellationToken cancellationToken)
    {
        try
        {
            string? steam = rule.PosterSteamId;
            if (steam is not null)
                return await DownloadSteam(rule, steam, cancellationToken);

            if (rule.SteamAppId == "0")
                return await DownloadGog(rule, cancellationToken);

            string? found = await SearchSteam(rule.Name, cancellationToken);
            if (found is not null)
            {
                rule.SteamAppId = found;
                return await DownloadSteam(rule, found, cancellationToken);
            }

            if (found is null && LookupSearch(GameLibrary.Fold(rule.Name)) == "0")
                rule.SteamAppId = "0";

            return await DownloadGog(rule, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Write($"cover failed '{rule.Name}': {ex.Message}");
            return false;
        }
    }

    private static async Task<bool> DownloadSteam(
        GameRule rule, string appId, CancellationToken cancellationToken)
    {
        string destination = Path.Combine(Folder, "steam-" + appId + ".jpg");
        if (File.Exists(destination))
        {
            rule.PosterPath = destination;
            rule.SteamAppId = appId;
            return true;
        }

        if (File.Exists(GiveUpFile(destination)))
            return false;

        string[] urls =
        [
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900.jpg",
            $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900.jpg",
            $"https://cdn.akamai.steamstatic.com/steam/apps/{appId}/library_600x900.jpg",
            $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg",
            $"https://cdn.akamai.steamstatic.com/steam/apps/{appId}/header.jpg"
        ];

        bool networkError = false;
        foreach (string url in urls)
        {
            (byte[]? data, bool missing, bool failed) = await GetBytes(url, cancellationToken);
            networkError |= failed;
            if (data is null)
            {
                if (missing)
                    continue;
                continue;
            }

            if (!IsImage(data))
                continue;

            Save(destination, data);
            rule.PosterPath = destination;
            rule.SteamAppId = appId;
            return true;
        }

        if (!networkError)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(GiveUpFile(destination), "");
        }

        return false;
    }

    private static async Task<bool> DownloadGog(GameRule rule, CancellationToken cancellationToken)
    {
        if (!rule.HasGogLibrary)
            return false;

        string destination = GogFile(rule);
        if (File.Exists(destination))
        {
            rule.PosterPath = destination;
            return true;
        }

        if (File.Exists(GiveUpFile(destination)))
            return false;

        string api = $"https://api.gog.com/products/{rule.StoreId}?expand=description";
        (byte[]? body, bool missing, bool failed) = await GetBytes(api, cancellationToken);
        if (body is null || missing || failed)
            return false;

        string? imageUrl;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            imageUrl = GogImage(doc.RootElement);
        }
        catch
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(GiveUpFile(destination), "");
            return false;
        }

        (byte[]? data, _, bool imageFailed) = await GetBytes(imageUrl, cancellationToken);
        if (data is null || imageFailed || !IsImage(data))
            return false;

        Save(destination, data);
        rule.PosterPath = destination;
        return true;
    }

    private static string? GogImage(JsonElement root)
    {
        if (!root.TryGetProperty("images", out JsonElement images) ||
            images.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string name in new[] { "background", "logo" })
        {
            if (!images.TryGetProperty(name, out JsonElement value) ||
                value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            string? url = value.GetString();
            if (string.IsNullOrWhiteSpace(url))
                continue;
            if (url.StartsWith("//", StringComparison.Ordinal))
                url = "https:" + url;
            if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return url;
        }

        return null;
    }

    private static async Task<string?> SearchSteam(string name, CancellationToken cancellationToken)
    {
        string folded = GameLibrary.Fold(name);
        if (folded.Length < 3)
            return null;

        string? cached = LookupSearch(folded);
        if (cached == "0")
            return null;
        if (cached is not null)
            return cached;

        string primary = SteamLanguage();
        string? id = await SearchSteam(name, primary, cancellationToken);
        if (id is null && primary != "english")
            id = await SearchSteam(name, "english", cancellationToken);

        if (id is null)
        {
            // Distinguish "catalogue said no" from "request failed": the latter leaves no cache.
            if (LookupSearch(folded) == "0")
                return null;
            return null;
        }

        RememberSearch(folded, id);
        return id;
    }

    private static async Task<string?> SearchSteam(
        string name, string language, CancellationToken cancellationToken)
    {
        string url =
            "https://store.steampowered.com/api/storesearch/?term=" +
            Uri.EscapeDataString(name) +
            "&l=" + language +
            "&cc=US";

        (byte[]? body, bool missing, bool failed) = await GetBytes(url, cancellationToken);
        if (body is null || missing || failed)
            return null;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("items", out JsonElement items) ||
                items.ValueKind != JsonValueKind.Array)
            {
                RememberSearch(GameLibrary.Fold(name), "0");
                return null;
            }

            string? exact = null;
            string? close = null;
            foreach (JsonElement item in items.EnumerateArray())
            {
                string type = item.TryGetProperty("type", out JsonElement typeValue)
                    ? typeValue.GetString() ?? ""
                    : "";
                if (type.Length > 0 && !type.Equals("app", StringComparison.OrdinalIgnoreCase))
                    continue;

                string candidate = item.TryGetProperty("name", out JsonElement nameValue)
                    ? nameValue.GetString() ?? ""
                    : "";
                if (!SameTitle(name, candidate))
                    continue;

                string id = item.TryGetProperty("id", out JsonElement idValue)
                    ? idValue.ToString()
                    : "";
                if (!GameRule.IsDigits(id))
                    continue;

                if (GameLibrary.Fold(name) == GameLibrary.Fold(candidate))
                    exact ??= id;
                else
                    close ??= id;
            }

            string? found = exact ?? close;
            if (found is null && language == "english")
                RememberSearch(GameLibrary.Fold(name), "0");

            return found;
        }
        catch
        {
            return null;
        }
    }

    private static bool SameTitle(string game, string candidate)
    {
        if (candidate.Contains("soundtrack", StringComparison.OrdinalIgnoreCase) &&
            !game.Contains("soundtrack", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (candidate.Contains("demo", StringComparison.OrdinalIgnoreCase) &&
            !game.Contains("demo", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string left = GameLibrary.Fold(game);
        string right = GameLibrary.Fold(candidate);
        if (left.Length == 0 || right.Length == 0)
            return false;
        if (left == right)
            return true;
        if (right.StartsWith(left, StringComparison.Ordinal) && IsEditionSuffix(right[left.Length..]))
            return true;
        if (left.StartsWith(right, StringComparison.Ordinal) && IsEditionSuffix(left[right.Length..]))
            return true;
        if (left.Length < 6 || right.Length < 6)
            return false;
        if (!left.Contains(right, StringComparison.Ordinal) &&
            !right.Contains(left, StringComparison.Ordinal))
        {
            return false;
        }

        int min = Math.Min(left.Length, right.Length);
        int max = Math.Max(left.Length, right.Length);
        return min / (double)max >= 0.72;
    }

    private static bool IsEditionSuffix(string extra)
    {
        return extra is
            "remastered" or "remaster" or "remake" or "redux" or
            "definitiveedition" or "definitive" or
            "gameoftheyear" or "goty" or
            "completeedition" or "complete" or
            "enhancededition" or "enhanced" or
            "anniversaryedition" or "anniversary" or
            "ultimateedition" or "ultimate" or
            "directorscut" or "goldedition" or
            "hd" or "edition";
    }

    private static async Task<(byte[]? Data, bool Missing, bool Failed)> GetBytes(
        string url, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            using var response = await Http.GetAsync(url, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, true, false);
            if (!response.IsSuccessStatusCode)
                return (null, false, false);

            byte[] data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (data.Length is 0 or > 8_000_000)
                return (null, false, false);

            return (data, false, false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return (null, false, true);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static void Save(string path, byte[] data)
    {
        Directory.CreateDirectory(Folder);
        string temp = path + ".part";
        File.WriteAllBytes(temp, data);
        File.Move(temp, path, overwrite: true);
    }

    private static Image Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using Image raw = Image.FromStream(stream, false, true);
        var bitmap = new Bitmap(360, 540);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Black);
        DrawCover(graphics, raw, new RectangleF(0, 0, 360, 540));
        return bitmap;
    }

    private static void DrawCover(Graphics graphics, Image image, RectangleF destination)
    {
        float destinationAspect = destination.Width / destination.Height;
        float sourceAspect = image.Width / (float)image.Height;
        RectangleF source;
        if (sourceAspect > destinationAspect)
        {
            float width = image.Height * destinationAspect;
            float x = (image.Width - width) / 2f;
            source = new RectangleF(x, 0, width, image.Height);
        }
        else
        {
            float height = image.Width / destinationAspect;
            float y = (image.Height - height) / 2f;
            source = new RectangleF(0, y, image.Width, height);
        }

        graphics.DrawImage(image, destination, source, GraphicsUnit.Pixel);
    }

    private static bool IsImage(byte[] data)
    {
        if (data.Length < 8)
            return false;

        if (data[0] == 0xFF && data[1] == 0xD8)
            return true;
        if (data[0] == 0x89 && data[1] == 0x50)
            return true;

        return false;
    }

    private static string? CacheFile(GameRule rule)
    {
        string? steam = rule.PosterSteamId;
        if (steam is not null)
            return Path.Combine(Folder, "steam-" + steam + ".jpg");
        if (rule.HasGogLibrary)
            return GogFile(rule);
        return null;
    }

    private static string GogFile(GameRule rule)
        => Path.Combine(Folder, "gog-" + rule.StoreId + ".jpg");

    private static string GiveUpFile(string imagePath) => imagePath + ".none";

    private static string SteamLanguage()
    {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "ru" => "russian",
            "de" => "german",
            "fr" => "french",
            "es" => "spanish",
            "pl" => "polish",
            "pt" => "portuguese",
            "zh" => "schinese",
            "ja" => "japanese",
            "ko" => "koreana",
            "tr" => "turkish",
            "uk" => "ukrainian",
            _ => "english"
        };
    }

    private static string? LookupSearch(string folded)
    {
        lock (CacheLock)
        {
            LoadSearch();
            return _search!.TryGetValue(folded, out string? id) ? id : null;
        }
    }

    private static void RememberSearch(string folded, string id)
    {
        lock (CacheLock)
        {
            LoadSearch();
            _search![folded] = id;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(
                    Path.Combine(Folder, "search.json"),
                    JsonSerializer.Serialize(_search));
            }
            catch (Exception ex)
            {
                Log.Write($"cover cache save failed: {ex.Message}");
            }
        }
    }

    private static void LoadSearch()
    {
        if (_search is not null)
            return;

        _search = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            string path = Path.Combine(Folder, "search.json");
            if (!File.Exists(path))
                return;

            Dictionary<string, string>? loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(path));
            if (loaded is null)
                return;

            foreach ((string key, string value) in loaded)
                _search[key] = value;
        }
        catch
        {
            _search = new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
        })
        {
            Timeout = TimeSpan.FromSeconds(12)
        };

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) LayoutGuard/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        return client;
    }
}
