using System.Diagnostics;

namespace LayoutGuard;

internal static class GameRun
{
    private static readonly HashSet<string> SharedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "launcher", "game", "start", "play", "app", "client",
        "bootstrap", "unity", "application"
    };

    public static bool IsRunning(GameRule rule)
    {
        List<Process> found = Match(rule);
        bool any = found.Count > 0;
        foreach (Process process in found)
            process.Dispose();
        return any;
    }

    public static void Stop(GameRule rule)
    {
        foreach (Process process in Match(rule))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    private static List<Process> Match(GameRule rule)
    {
        string name = WindowInfo.NormalizeProcessName(rule.ProcessName);
        if (name.Length == 0)
            name = WindowInfo.NormalizeProcessName(rule.ProcessPath);

        if (name.Length == 0 || IsProtected(name))
            return [];

        Process[] found;
        try
        {
            found = Process.GetProcessesByName(name);
        }
        catch
        {
            return [];
        }

        string wanted = FullPath(rule.ProcessPath);
        bool shared = SharedNames.Contains(name);
        bool sawPath = false;
        var samePath = new List<Process>();
        var hidden = new List<Process>();

        foreach (Process process in found)
        {
            string? path = TryPath(process);
            if (path is null)
            {
                hidden.Add(process);
                continue;
            }

            sawPath = true;
            bool hit = wanted.Length > 0
                ? path.Equals(wanted, StringComparison.OrdinalIgnoreCase)
                : !shared;
            if (hit)
                samePath.Add(process);
            else
                process.Dispose();
        }

        if (samePath.Count > 0)
        {
            foreach (Process process in hidden)
                process.Dispose();
            return samePath;
        }

        if (!shared && !sawPath)
            return hidden;

        foreach (Process process in hidden)
            process.Dispose();
        return [];
    }

    private static bool IsProtected(string name)
        => name.Equals("steam", StringComparison.OrdinalIgnoreCase)
           || name.Equals("explorer", StringComparison.OrdinalIgnoreCase)
           || name.Equals("LayoutGuard", StringComparison.OrdinalIgnoreCase);

    private static string FullPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "";

        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            return path.Trim();
        }
    }

    private static string? TryPath(Process process)
    {
        try
        {
            string? file = process.MainModule?.FileName;
            return string.IsNullOrWhiteSpace(file) ? null : Path.GetFullPath(file);
        }
        catch
        {
            return null;
        }
    }
}
