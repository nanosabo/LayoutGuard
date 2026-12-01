namespace LayoutGuard;

internal static class Log
{
    private static readonly string? FilePath =
        Environment.GetEnvironmentVariable("LAYOUTGUARD_LOG") == "1"
            ? Path.Combine(Path.GetTempPath(), "LayoutGuard.log")
            : null;

    public static void Write(string message)
    {
        if (FilePath is null)
            return;

        try
        {
            File.AppendAllText(
                FilePath,
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch
        {
        }
    }

    public static void Crash(Exception exception, string? context = null)
    {
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "LayoutGuard-crash.log");
            string prefix = string.IsNullOrEmpty(context) ? "" : context + ": ";
            File.AppendAllText(
                path,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {prefix}{exception}{Environment.NewLine}{new string('-', 60)}{Environment.NewLine}");
        }
        catch
        {
        }
    }
}
