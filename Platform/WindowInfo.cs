using System.Diagnostics;
using System.Text;

namespace LayoutGuard;

internal static class WindowInfo
{
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    private static readonly Dictionary<uint, string> NameCache = new();
    private static readonly Dictionary<uint, string?> PathCache = new();
    private static readonly object CacheLock = new();

    public static string ProcessName(uint pid)
    {
        if (pid == 0)
            return "";

        lock (CacheLock)
        {
            if (NameCache.TryGetValue(pid, out string? cached))
                return cached;
        }

        string name;
        try
        {
            using Process process = Process.GetProcessById((int)pid);
            name = process.ProcessName;
        }
        catch
        {
            name = pid.ToString();
        }

        lock (CacheLock)
        {
            NameCache[pid] = name;
        }

        return name;
    }

    public static string? ProcessPath(uint pid)
    {
        if (pid == 0)
            return null;

        lock (CacheLock)
        {
            if (PathCache.TryGetValue(pid, out string? cached))
                return cached;
        }

        IntPtr handle = NativeMethods.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        string? path = null;

        if (handle != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (NativeMethods.QueryFullProcessImageName(handle, 0, sb, ref size))
                    path = sb.ToString();
            }
            finally
            {
                NativeMethods.CloseHandle(handle);
            }
        }

        lock (CacheLock)
        {
            PathCache[pid] = path;
        }

        return path;
    }

    public static string Title(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return "";

        var sb = new StringBuilder(512);
        int length = NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
        return length > 0 ? sb.ToString() : "";
    }

    public static string ClassName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return "";

        var sb = new StringBuilder(256);
        int length = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return length > 0 ? sb.ToString() : "";
    }

    public static string NormalizeProcessName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        string name = value.Trim().Replace('/', '\\');
        name = Path.GetFileName(name);

        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];

        return name;
    }
}
