using System.Reflection;

namespace LayoutGuard;

internal static class AppVersion
{
    public static Version Current { get; } = Normalize(
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    public static string Text(Version version)
    {
        int build = version.Build < 0 ? 0 : version.Build;
        return $"{version.Major}.{version.Minor}.{build}";
    }

    public static bool TryParse(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
            text = text[1..];

        int dash = text.IndexOf('-');
        if (dash >= 0)
            text = text[..dash];

        if (!Version.TryParse(text, out Version? parsed) || parsed is null)
            return false;

        version = Normalize(parsed);
        return true;
    }

    private static Version Normalize(Version version)
        => new(version.Major, version.Minor, version.Build < 0 ? 0 : version.Build);
}
