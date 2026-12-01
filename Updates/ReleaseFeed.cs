using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace LayoutGuard;

internal sealed class ReleaseLookup
{
    public ReleaseInfo? Release { get; init; }
    public Version? Published { get; init; }
    public bool NoReleases { get; init; }
    public bool MissingAsset { get; init; }
}

internal sealed class ReleaseInfo
{
    public required Version Version { get; init; }
    public required string Name { get; init; }
    public required string Notes { get; init; }
    public required string PageUrl { get; init; }
    public required string DownloadUrl { get; init; }
    public string? ChecksumUrl { get; init; }
}

internal static class ReleaseFeed
{
    public const string Owner = "nanosabo";
    public const string Repository = "LayoutGuard";
    public const string AssetName = "LayoutGuard.exe";
    public const string ChecksumName = "SHA256SUMS";

    private static readonly HttpClient Http = Create();

    public static async Task<ReleaseLookup> LatestAsync(CancellationToken token)
    {
        string url = $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        using HttpResponseMessage response = await Http.SendAsync(request, token);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new ReleaseLookup { NoReleases = true };

        response.EnsureSuccessStatusCode();
        await using Stream stream = await response.Content.ReadAsStreamAsync(token);
        using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return Parse(document.RootElement);
    }

    public static async Task DownloadAsync(
        ReleaseInfo release,
        IProgress<double>? progress,
        CancellationToken token)
    {
        Directory.CreateDirectory(UpdateStore.Folder);
        string partial = UpdateStore.PackagePath + ".partial";

        try
        {
            using HttpResponseMessage response = await Http.GetAsync(
                release.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                token);
            response.EnsureSuccessStatusCode();

            long total = response.Content.Headers.ContentLength ?? 0;
            await using Stream input = await response.Content.ReadAsStreamAsync(token);
            await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, token)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                    received += read;
                    if (total > 0)
                        progress?.Report(Math.Clamp(received / (double)total, 0d, 1d));
                }
            }

            if (!UpdateStore.LooksLikePackage(partial))
                throw new InvalidDataException("download is not an executable");

            if (release.ChecksumUrl is not null)
                await RequireChecksumAsync(partial, release.ChecksumUrl, token);

            File.Move(partial, UpdateStore.PackagePath, overwrite: true);
            progress?.Report(1d);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }
    }

    private static ReleaseLookup Parse(JsonElement root)
    {
        if (Flag(root, "draft") || Flag(root, "prerelease"))
            return new ReleaseLookup();

        if (!AppVersion.TryParse(Text(root, "tag_name"), out Version version))
            return new ReleaseLookup();

        string? download = null;
        string? checksum = null;
        if (root.TryGetProperty("assets", out JsonElement assets))
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string assetName = Text(asset, "name");
                string url = Text(asset, "browser_download_url");
                if (url.Length == 0)
                    continue;

                if (assetName.Equals(AssetName, StringComparison.OrdinalIgnoreCase))
                    download = url;
                else if (assetName.Equals(ChecksumName, StringComparison.OrdinalIgnoreCase))
                    checksum = url;
            }
        }

        if (download is null)
        {
            return new ReleaseLookup
            {
                Published = version,
                MissingAsset = version > AppVersion.Current
            };
        }

        string notes = Text(root, "body").Replace("\r\n", "\n").Trim();
        while (notes.Contains("\n\n\n", StringComparison.Ordinal))
            notes = notes.Replace("\n\n\n", "\n\n", StringComparison.Ordinal);

        string name = Text(root, "name");
        return new ReleaseLookup
        {
            Published = version,
            Release = new ReleaseInfo
            {
                Version = version,
                Name = name.Length == 0 ? AppVersion.Text(version) : name,
                Notes = notes,
                PageUrl = Text(root, "html_url"),
                DownloadUrl = download,
                ChecksumUrl = checksum
            }
        };
    }

    private static async Task RequireChecksumAsync(string file, string checksumUrl, CancellationToken token)
    {
        string listing = await Http.GetStringAsync(checksumUrl, token);
        string? expected = ChecksumFor(listing, AssetName);
        if (expected is null)
            throw new InvalidDataException("checksum listing has no executable");

        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        string actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("checksum mismatch");
    }

    private static string? ChecksumFor(string listing, string fileName)
    {
        foreach (string raw in listing.Split('\n'))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !IsSha256(parts[0]))
                continue;

            if (parts[^1].EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                return parts[0];
        }

        return null;
    }

    private static bool IsSha256(string value)
    {
        if (value.Length != 64)
            return false;

        foreach (char character in value)
        {
            bool hex = character is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!hex)
                return false;
        }

        return true;
    }

    private static bool Flag(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) &&
           value.ValueKind == JsonValueKind.True;

    private static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static HttpClient Create()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("LayoutGuard/" + AppVersion.Text(AppVersion.Current));
        return http;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }
}
