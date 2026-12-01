namespace LayoutGuard;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Crash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException +=
            (_, e) =>
            {
                if (e.ExceptionObject is Exception exception)
                    Log.Crash(exception);
            };

        using var mutex = new Mutex(
            initiallyOwned: true,
            name: @"Local\LayoutGuard.SingleInstance",
            createdNew: out bool createdNew);

        if (!createdNew)
        {
            Locale.Use(Locale.Detect());
            MessageBox.Show(
                Locale.T("already"),
                "LayoutGuard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        try
        {
            if (UpdateApply.TryLaunchPending())
                return;
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "pending update failed");
        }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);

        var app = new TrayApp();

        bool settingsFlag = Environment.GetCommandLineArgs()
            .Any(arg => arg.Equals("--settings", StringComparison.OrdinalIgnoreCase));
        bool updatesFlag = Environment.GetCommandLineArgs()
            .Any(arg => arg.Equals("--updates", StringComparison.OrdinalIgnoreCase));

        if (settingsFlag || app.OpenWindowOnStart)
            app.OpenSettingsOnStartup();

        if (updatesFlag)
            app.OpenUpdatesOnStartup();

        Application.Run(app);
    }
}
