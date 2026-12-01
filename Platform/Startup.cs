using Microsoft.Win32;

namespace LayoutGuard;

internal static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "LayoutGuard";

    public static void Apply(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (key is null)
                return;

            if (enable)
                key.SetValue(AppName, $"\"{Application.ExecutablePath}\"");
            else
                key.DeleteValue(AppName, false);
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "autostart update failed");
        }
    }
}
