namespace LayoutGuard;

internal static class AppIcon
{
    public static Icon Copy()
    {
        using Icon? extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        if (extracted is not null)
            return (Icon)extracted.Clone();

        return (Icon)SystemIcons.Application.Clone();
    }
}
