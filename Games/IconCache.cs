namespace LayoutGuard;

internal static class IconCache
{
    private static readonly Dictionary<string, Image?> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    public static Image? Get(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        lock (Cache)
        {
            if (Cache.TryGetValue(path, out Image? cached))
                return cached;
        }

        Image? image = null;

        try
        {
            if (File.Exists(path))
            {
                using Icon? icon = Icon.ExtractAssociatedIcon(path);
                if (icon is not null)
                    image = icon.ToBitmap();
            }
        }
        catch
        {
            image = null;
        }

        lock (Cache)
        {
            Cache[path] = image;
        }

        return image;
    }
}
