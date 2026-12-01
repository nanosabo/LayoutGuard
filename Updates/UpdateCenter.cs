namespace LayoutGuard;

internal enum UpdateAvailability
{
    Unknown,
    Checking,
    UpToDate,
    None,
    Available,
    Failed
}

internal enum UpdateProblem
{
    None,
    Offline,
    Rejected,
    NoAsset,
    Replace
}

internal static class UpdateCenter
{
    private static UpdateForm? _open;
    private static Task? _check;
    private static int _prompted;

    public static event Action? Changed;
    public static event Action? RestartRequested;

    public static UpdateAvailability Availability { get; private set; } = UpdateAvailability.Unknown;
    public static UpdateProblem Problem { get; private set; }
    public static ReleaseInfo? Offer { get; private set; }
    public static bool Busy { get; private set; }

    public static void Start()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 2200 };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            await CheckAsync();
            if (Offer is null || Interlocked.Exchange(ref _prompted, 1) == 1)
                return;
            if (UpdateStore.IsScheduled(Offer.Version))
                return;

            Prompt();
        };
        timer.Start();
    }

    public static void MarkReplaceFailed()
    {
        Problem = UpdateProblem.Replace;
        Changed?.Invoke();
    }

    public static void Show(IWin32Window? owner, bool refresh = false)
    {
        if (_open is { IsDisposed: false } existing)
        {
            existing.Activate();
            if (refresh)
                _ = existing.RefreshReleaseAsync();
            return;
        }

        var form = new UpdateForm(refresh);
        _open = form;
        form.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_open, form))
                _open = null;
        };

        if (owner is Control { IsDisposed: false })
        {
            form.StartPosition = FormStartPosition.CenterParent;
            form.Show(owner);
        }
        else
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.Show();
        }
    }

    public static Task CheckAsync()
    {
        if (_check is { IsCompleted: false })
            return _check;

        _check = CheckCoreAsync();
        return _check;
    }

    public static async Task<bool> DownloadAsync(IProgress<double>? progress, CancellationToken token)
    {
        ReleaseInfo? offer = Offer;
        if (offer is null)
            return false;
        if (UpdateStore.IsReady(offer.Version))
            return true;

        Busy = true;
        Changed?.Invoke();
        try
        {
            await ReleaseFeed.DownloadAsync(offer, progress, token);
            UpdateStore.Remember(offer.Version, UpdateStore.IsScheduled(offer.Version), offer.Installer, offer.AssetFileName);
            Problem = UpdateProblem.None;
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (InvalidDataException ex)
        {
            Log.Write($"update rejected: {ex.Message}");
            Problem = UpdateProblem.Rejected;
            return false;
        }
        catch (Exception ex)
        {
            Log.Write($"update download failed: {ex.Message}");
            Problem = UpdateProblem.Offline;
            return false;
        }
        finally
        {
            Busy = false;
            Changed?.Invoke();
        }
    }

    public static void ScheduleCurrent()
    {
        if (Offer is not { } offer || !UpdateStore.IsReady(offer.Version))
            return;

        UpdateStore.Remember(offer.Version, applyOnNextLaunch: true, offer.Installer, offer.AssetFileName);
        Changed?.Invoke();
    }

    public static bool ApplyNow()
    {
        if (Offer is not { } offer || !UpdateStore.IsReady(offer.Version))
            return false;

        string? target = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(target))
            return false;

        try
        {
            UpdateStore.Remember(offer.Version, applyOnNextLaunch: true, offer.Installer, offer.AssetFileName);
            UpdateApply.Launch(target, Path.GetFullPath(UpdateStore.PackagePath), Environment.ProcessId, offer.Installer);
            RestartRequested?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "update start failed");
            Problem = UpdateProblem.Replace;
            Changed?.Invoke();
            return false;
        }
    }

    private static async Task CheckCoreAsync()
    {
        Availability = UpdateAvailability.Checking;
        if (Problem != UpdateProblem.Replace)
            Problem = UpdateProblem.None;
        Changed?.Invoke();

        try
        {
            ReleaseLookup latest = await ReleaseFeed.LatestAsync(CancellationToken.None);
            if (latest.NoReleases)
            {
                Offer = null;
                Availability = UpdateAvailability.None;
            }
            else if (latest.Release is { } release && release.Version > AppVersion.Current)
            {
                Offer = release;
                Availability = UpdateAvailability.Available;
                if (Problem != UpdateProblem.Replace)
                    Problem = UpdateProblem.None;
            }
            else if (latest.MissingAsset)
            {
                Offer = null;
                Availability = UpdateAvailability.Failed;
                Problem = UpdateProblem.NoAsset;
            }
            else
            {
                Offer = null;
                Availability = UpdateAvailability.UpToDate;
            }
        }
        catch (Exception ex)
        {
            Log.Write($"update check failed: {ex.Message}");
            Availability = UpdateAvailability.Failed;
            Problem = UpdateProblem.Offline;
        }

        Changed?.Invoke();
    }

    private static void Prompt()
    {
        if (Offer is not { } offer)
            return;

        Prompted?.Invoke(offer);
    }

    public static event Action<ReleaseInfo>? Prompted;
}
