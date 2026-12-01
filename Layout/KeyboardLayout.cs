using System.Globalization;

namespace LayoutGuard;

internal static class KeyboardLayout
{
    public static string Abbreviation()
    {
        IntPtr hwnd = NativeMethods.GetForegroundWindow();
        uint thread = hwnd == IntPtr.Zero
            ? 0
            : NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        IntPtr hkl = NativeMethods.GetKeyboardLayout(thread);
        int lang = (int)(hkl.ToInt64() & 0xFFFF);
        if (lang == 0)
            return "—";

        try
        {
            string iso = new CultureInfo(lang).TwoLetterISOLanguageName;
            if (string.IsNullOrWhiteSpace(iso))
                return "??";

            return iso.Length <= 3 ? iso.ToUpperInvariant() : iso[..3].ToUpperInvariant();
        }
        catch (CultureNotFoundException)
        {
            return "??";
        }
    }
}
