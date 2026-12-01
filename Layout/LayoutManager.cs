using System.Runtime.InteropServices;
using WinFormsTimer = System.Windows.Forms.Timer;

namespace LayoutGuard;

internal sealed class LayoutManager : IDisposable
{
    private sealed class PendingForce
    {
        public long DueTicks;
        public IntPtr Hwnd;
        public uint ThreadId;
    }

    private sealed class PendingRestore
    {
        public long DueTicks;
        public IntPtr Hwnd;
        public uint ThreadId;
        public IntPtr Layout;
    }

    private sealed class SavedLayout
    {
        public IntPtr Layout;
        public uint Pid;
    }

    private static readonly int[] RestoreDelayMs = [100, 300];
    private const long RestoreGraceMs = 600;
    private const long PruneIntervalMs = 30_000;

    private readonly AppSettings _settings;
    private readonly WinFormsTimer _timer;
    private readonly List<PendingForce> _pending = [];
    private readonly List<PendingRestore> _pendingRestores = [];
    private readonly Dictionary<IntPtr, SavedLayout> _windowLayouts = [];
    private readonly Dictionary<uint, SavedLayout> _processLayouts = [];
    private IntPtr _lastGameHwnd = IntPtr.Zero;
    private IntPtr _lastForegroundHwnd = IntPtr.Zero;
    private IntPtr _restoreHwnd = IntPtr.Zero;
    private long _restoreGraceUntil;
    private long _lastPruneTicks;
    private IntPtr _lastFallbackHwnd = IntPtr.Zero;
    private long _lastFallbackTicks;

    public event Action<string>? StatusChanged;

    public IntPtr LastExternalWindow { get; private set; } = IntPtr.Zero;

    public LayoutManager(AppSettings settings)
    {
        _settings = settings;

        if (_settings.SetEnglishAsDefaultOnStart)
            SetDefaultEnglish();

        _timer = new WinFormsTimer
        {
            Interval = Math.Clamp(_settings.PollIntervalMs, 50, 2000)
        };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
        Log.Write($"started; poll={_timer.Interval}ms");
    }

    public void ApplySettings()
    {
        _timer.Interval = Math.Clamp(_settings.PollIntervalMs, 50, 2000);

        if (_settings.SetEnglishAsDefaultOnStart)
            SetDefaultEnglish();
    }

    private void OnTick()
    {
        if (!_settings.Enabled)
        {
            _lastGameHwnd = IntPtr.Zero;
            _pending.Clear();
            _pendingRestores.Clear();
            StatusChanged?.Invoke(Locale.StatusOff());
            return;
        }

        IntPtr hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            _lastGameHwnd = IntPtr.Zero;
            _pendingRestores.Clear();
            StatusChanged?.Invoke(Locale.StatusNoWindow());
            return;
        }

        uint threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == (uint)Environment.ProcessId)
        {
            _lastGameHwnd = IntPtr.Zero;
            _pending.Clear();
            _pendingRestores.Clear();
            StatusChanged?.Invoke(Locale.StatusSettings());
            return;
        }

        LastExternalWindow = hwnd;

        string process = WindowInfo.ProcessName(pid);
        string title = WindowInfo.Title(hwnd);
        bool isGame = IsGame(hwnd, pid, process, title);
        IntPtr currentLayout = GetKeyboardLayoutForThread(threadId);
        long now = Environment.TickCount64;
        bool focusChanged = hwnd != _lastForegroundHwnd;

        if (isGame || _lastGameHwnd != IntPtr.Zero)
        {
            Log.Write(
                $"tick fg={hwnd} pid={pid} proc={process} title='{title}' " +
                $"game={isGame} hkl=0x{currentLayout.ToInt64():X8} " +
                $"english={IsEnglishLayout(currentLayout)}");
        }

        if (isGame)
        {
            bool justEntered = hwnd != _lastGameHwnd;
            _lastGameHwnd = hwnd;
            _pendingRestores.Clear();

            if (justEntered)
            {
                ForceEnglish(hwnd, threadId, scheduleBoost: true);
                StatusChanged?.Invoke(Locale.StatusGame(process));
            }
            else if (!IsEnglishLayout(currentLayout))
            {
                ForceEnglish(hwnd, threadId, scheduleBoost: false);
                StatusChanged?.Invoke(Locale.StatusGameBack(process));
            }
        }
        else
        {
            if (_lastGameHwnd != IntPtr.Zero)
                StatusChanged?.Invoke(Locale.StatusWindow(process));

            _lastGameHwnd = IntPtr.Zero;
            _pending.Clear();

            HandleNonGameWindow(hwnd, pid, threadId, currentLayout, focusChanged, now);
        }

        _lastForegroundHwnd = hwnd;
        ProcessPendingRestores();
        ProcessPendingForces();
    }

    private bool IsGame(IntPtr hwnd, uint pid, string process, string title)
    {
        bool matched = false;
        foreach (GameRule rule in _settings.Games)
        {
            if (!MatchesRule(rule, process, title))
                continue;

            matched = true;
            if (rule.Enabled)
                return true;
        }

        if (matched)
            return false;

        return AutoDetectGame(hwnd, pid, process);
    }

    private static bool MatchesRule(GameRule rule, string process, string title)
    {
        string ruleProcess = WindowInfo.NormalizeProcessName(rule.ProcessName);
        if (ruleProcess.Length > 0 &&
            process.Equals(ruleProcess, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string ruleTitle = rule.WindowTitleContains.Trim();
        return ruleTitle.Length > 0 &&
               title.Contains(ruleTitle, StringComparison.OrdinalIgnoreCase);
    }

    private bool AutoDetectGame(IntPtr hwnd, uint pid, string process)
    {
        if (!_settings.AutoDetectFullscreen || IsExcluded(process))
            return false;

        bool detected = LooksLikeGameWindow(hwnd) || IsFullscreenLike(hwnd);

        if (!detected)
        {
            string? path = WindowInfo.ProcessPath(pid);
            detected = path is not null &&
                       IsGameLibraryPath(path) &&
                       IsLargeWindow(hwnd, 0.55);
        }

        if (detected)
            RecordDetectedGame(pid, process, hwnd);

        return detected;
    }

    private void RecordDetectedGame(uint pid, string process, IntPtr hwnd)
    {
        if (process.Length == 0 || GameLibrary.IsProcessIgnored(_settings, process))
            return;

        foreach (GameRule existing in _settings.Games)
        {
            if (WindowInfo.NormalizeProcessName(existing.ProcessName)
                .Equals(process, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        string title = WindowInfo.Title(hwnd).Trim();

        _settings.Games.Add(new GameRule
        {
            Name = GameNameFrom(title, process),
            ProcessName = process,
            WindowTitleContains = "",
            Enabled = true,
            AutoDetected = true,
            ProcessPath = WindowInfo.ProcessPath(pid) ?? "",
            LastSeenUtcTicks = DateTime.UtcNow.Ticks
        });

        SettingsStore.Save(_settings);
        Log.Write($"auto-detected game process={process} title='{title}'");
    }

    private static string GameNameFrom(string title, string process)
    {
        string name = title.Trim();

        int dash = name.LastIndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0)
            name = name[..dash].Trim();

        if (name.Length == 0)
            name = process;

        return name.Length > 80 ? name[..80] : name;
    }

    private bool IsExcluded(string process)
    {
        foreach (string excluded in _settings.ExcludedProcesses)
        {
            if (process.Equals(WindowInfo.NormalizeProcessName(excluded),
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeGameWindow(IntPtr hwnd)
    {
        string cls = WindowInfo.ClassName(hwnd).ToLowerInvariant();
        if (cls.Length == 0)
            return false;

        return cls.Contains("unity") ||
               cls.Contains("unreal") ||
               cls.Contains("sdl") ||
               cls.Contains("riot") ||
               cls.Contains("frostbite") ||
               cls.Contains("cryengine") ||
               cls.Contains("gamelaunch");
    }

    private static bool IsFullscreenLike(IntPtr hwnd)
    {
        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            return false;

        if (NativeMethods.IsZoomed(hwnd))
            return false;

        if (!NativeMethods.GetWindowRect(hwnd, out NativeMethods.RECT rect))
            return false;

        IntPtr monitor = NativeMethods.MonitorFromWindow(
            hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);

        var info = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
            return false;

        const int tolerance = 8;

        bool coversMonitor =
            rect.Left <= info.rcMonitor.Left + tolerance &&
            rect.Top <= info.rcMonitor.Top + tolerance &&
            rect.Right >= info.rcMonitor.Right - tolerance &&
            rect.Bottom >= info.rcMonitor.Bottom - tolerance &&
            rect.Width >= info.rcMonitor.Width - tolerance * 2 &&
            rect.Height >= info.rcMonitor.Height - tolerance * 2;

        if (!coversMonitor)
            return false;

        int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_STYLE);
        if (style == 0)
            return false;

        bool isPopup = (style & NativeMethods.WS_POPUP) != 0;
        bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;

        return isPopup || !hasCaption;
    }

    private static bool IsLargeWindow(IntPtr hwnd, double minFraction)
    {
        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            return false;

        if (!NativeMethods.GetWindowRect(hwnd, out NativeMethods.RECT rect))
            return false;

        IntPtr monitor = NativeMethods.MonitorFromWindow(
            hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);

        var info = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
            return false;

        return rect.Width >= info.rcMonitor.Width * minFraction &&
               rect.Height >= info.rcMonitor.Height * minFraction;
    }

    private static bool IsGameLibraryPath(string path)
    {
        string normalized = path.Replace('/', '\\').ToLowerInvariant();

        return normalized.Contains("\\steamapps\\common\\") ||
               normalized.Contains("\\epic games\\") ||
               normalized.Contains("\\gog galaxy\\") ||
               normalized.Contains("\\xboxgames\\") ||
               normalized.Contains("\\riot games\\");
    }

    private void HandleNonGameWindow(
        IntPtr hwnd,
        uint pid,
        uint threadId,
        IntPtr currentLayout,
        bool focusChanged,
        long now)
    {
        PruneLayouts(now);

        if (focusChanged)
        {
            _pendingRestores.Clear();
            BeginRestoreWindow(hwnd, pid, threadId, currentLayout, now);
        }

        if (now < _restoreGraceUntil && hwnd == _restoreHwnd)
            return;

        RememberLayout(hwnd, pid, currentLayout);
    }

    private void BeginRestoreWindow(
        IntPtr hwnd,
        uint pid,
        uint threadId,
        IntPtr currentLayout,
        long now)
    {
        if (!TryGetSavedLayout(hwnd, pid, out IntPtr saved))
            return;

        IntPtr installed = FindInstalledLayout(saved);
        if (installed == IntPtr.Zero)
            return;

        _restoreHwnd = hwnd;
        _restoreGraceUntil = now + RestoreGraceMs;

        if (!SameLanguage(currentLayout, installed))
        {
            Log.Write(
                $"restore layout hwnd={hwnd} pid={pid} " +
                $"from=0x{currentLayout.ToInt64():X8} to=0x{installed.ToInt64():X8}");

            ForceLayout(hwnd, threadId, installed, scheduleBoost: false, rateLimitFallback: false);
        }

        foreach (int delay in RestoreDelayMs)
        {
            _pendingRestores.Add(new PendingRestore
            {
                DueTicks = now + delay,
                Hwnd = hwnd,
                ThreadId = threadId,
                Layout = installed
            });
        }
    }

    private void ProcessPendingRestores()
    {
        if (_pendingRestores.Count == 0)
            return;

        long now = Environment.TickCount64;

        for (int i = _pendingRestores.Count - 1; i >= 0; i--)
        {
            PendingRestore pending = _pendingRestores[i];
            if (pending.DueTicks > now)
                continue;

            _pendingRestores.RemoveAt(i);

            if (NativeMethods.GetForegroundWindow() != pending.Hwnd)
                continue;

            IntPtr current = GetKeyboardLayoutForThread(pending.ThreadId);
            if (SameLanguage(current, pending.Layout))
                continue;

            Log.Write(
                $"restore recheck hwnd={pending.Hwnd} " +
                $"from=0x{current.ToInt64():X8} to=0x{pending.Layout.ToInt64():X8}");

            ForceLayout(
                pending.Hwnd,
                pending.ThreadId,
                pending.Layout,
                scheduleBoost: false,
                rateLimitFallback: false);
        }
    }

    private void RememberLayout(IntPtr hwnd, uint pid, IntPtr layout)
    {
        if (hwnd == IntPtr.Zero || layout == IntPtr.Zero)
            return;

        bool changed = false;

        if (_windowLayouts.TryGetValue(hwnd, out SavedLayout? window))
        {
            changed = window.Layout != layout || window.Pid != pid;
            window.Layout = layout;
            window.Pid = pid;
        }
        else
        {
            changed = true;
            _windowLayouts[hwnd] = new SavedLayout { Layout = layout, Pid = pid };
        }

        if (_processLayouts.TryGetValue(pid, out SavedLayout? proc))
        {
            proc.Layout = layout;
        }
        else
        {
            _processLayouts[pid] = new SavedLayout { Layout = layout, Pid = pid };
        }

        if (changed)
            Log.Write($"remember layout hwnd={hwnd} pid={pid} hkl=0x{layout.ToInt64():X8}");
    }

    private bool TryGetSavedLayout(IntPtr hwnd, uint pid, out IntPtr layout)
    {
        if (_windowLayouts.TryGetValue(hwnd, out SavedLayout? window) &&
            window.Pid == pid &&
            window.Layout != IntPtr.Zero)
        {
            layout = window.Layout;
            return true;
        }

        if (_processLayouts.TryGetValue(pid, out SavedLayout? proc) &&
            proc.Layout != IntPtr.Zero)
        {
            layout = proc.Layout;
            return true;
        }

        layout = IntPtr.Zero;
        return false;
    }

    private static bool SameLanguage(IntPtr left, IntPtr right)
    {
        long a = left.ToInt64();
        long b = right.ToInt64();

        if (a == 0 || b == 0)
            return a == b;

        return (a & 0xFFFF) == (b & 0xFFFF);
    }

    private static IntPtr FindInstalledLayout(IntPtr layout)
    {
        int count = NativeMethods.GetKeyboardLayoutList(0, null);
        if (count <= 0)
            return IntPtr.Zero;

        var layouts = new IntPtr[count];
        int received = NativeMethods.GetKeyboardLayoutList(count, layouts);
        if (received <= 0)
            return IntPtr.Zero;

        long target = layout.ToInt64();

        for (int i = 0; i < received; i++)
        {
            if (layouts[i].ToInt64() == target)
                return layouts[i];
        }

        for (int i = 0; i < received; i++)
        {
            if ((layouts[i].ToInt64() & 0xFFFF) == (target & 0xFFFF))
                return layouts[i];
        }

        return IntPtr.Zero;
    }

    private void PruneLayouts(long now)
    {
        if (now - _lastPruneTicks < PruneIntervalMs &&
            _windowLayouts.Count < 128 &&
            _processLayouts.Count < 128)
        {
            return;
        }

        _lastPruneTicks = now;

        List<IntPtr> deadWindows = _windowLayouts
            .Where(pair => !NativeMethods.IsWindow(pair.Key))
            .Select(pair => pair.Key)
            .ToList();

        foreach (IntPtr hwnd in deadWindows)
            _windowLayouts.Remove(hwnd);

        List<uint> deadProcesses = _processLayouts
            .Where(pair => !IsProcessAlive(pair.Key))
            .Select(pair => pair.Key)
            .ToList();

        foreach (uint pid in deadProcesses)
            _processLayouts.Remove(pid);
    }

    private static bool IsProcessAlive(uint pid)
    {
        try
        {
            using System.Diagnostics.Process process =
                System.Diagnostics.Process.GetProcessById((int)pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private void ForceEnglish(IntPtr hwnd, uint threadId, bool scheduleBoost)
    {
        IntPtr english = FindEnglishLayout();
        if (english == IntPtr.Zero)
        {
            StatusChanged?.Invoke(Locale.StatusNoEnglish());
            return;
        }

        ForceLayout(hwnd, threadId, english, scheduleBoost, rateLimitFallback: true);
    }

    private void ForceLayout(
        IntPtr hwnd,
        uint threadId,
        IntPtr target,
        bool scheduleBoost,
        bool rateLimitFallback)
    {
        if (target == IntPtr.Zero)
            return;

        if (NativeMethods.GetForegroundWindow() != hwnd)
        {
            Log.Write($"force layout skipped: hwnd={hwnd} is not foreground");
            return;
        }

        uint actualThread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        if (actualThread == 0)
            actualThread = threadId;

        IntPtr before = GetKeyboardLayoutForThread(actualThread);
        bool changed = !SameLanguage(before, target);
        uint myThread = NativeMethods.GetCurrentThreadId();
        bool attached = false;

        Log.Write(
            $"force layout start hwnd={hwnd} thread={actualThread} " +
            $"before=0x{before.ToInt64():X8} target=0x{target.ToInt64():X8}");

        if (actualThread != 0 && actualThread != myThread)
        {
            attached = NativeMethods.AttachThreadInput(myThread, actualThread, true);
            if (!attached)
                Log.Write($"attach failed my={myThread} target={actualThread} err={Marshal.GetLastWin32Error()}");
        }

        try
        {
            IntPtr activated = NativeMethods.ActivateKeyboardLayout(target, 0);
            Log.Write($"activate returned=0x{activated.ToInt64():X8} attached={attached}");

            IntPtr sendResult = NativeMethods.SendMessageTimeout(
                hwnd,
                NativeMethods.WM_INPUTLANGCHANGEREQUEST,
                IntPtr.Zero,
                target,
                NativeMethods.SMTO_ABORTIFHUNG,
                100,
                out _);
            Log.Write($"input-lang request sent={sendResult != IntPtr.Zero}" +
                (sendResult == IntPtr.Zero
                    ? $" err={Marshal.GetLastWin32Error()}"
                    : ""));
        }
        finally
        {
            if (attached)
                NativeMethods.AttachThreadInput(myThread, actualThread, false);
        }

        IntPtr afterPrimary = GetKeyboardLayoutForThread(actualThread);
        Log.Write(
            $"force after primary hkl=0x{afterPrimary.ToInt64():X8} " +
            $"english={IsEnglishLayout(afterPrimary)}");

        if (scheduleBoost)
            ScheduleBoost(hwnd, actualThread);

        if (!changed)
            return;

        Thread.Sleep(30);

        IntPtr afterWait = GetKeyboardLayoutForThread(actualThread);
        Log.Write(
            $"force after wait hkl=0x{afterWait.ToInt64():X8} " +
            $"english={IsEnglishLayout(afterWait)}");

        TryAltShiftFallback(hwnd, actualThread, target, rateLimitFallback);
    }

    private void TryAltShiftFallback(IntPtr hwnd, uint threadId, IntPtr target, bool rateLimit)
    {
        if (!_settings.UseAltShiftFallback)
            return;

        if (SameLanguage(GetKeyboardLayoutForThread(threadId), target))
            return;

        long now = Environment.TickCount64;

        if (rateLimit && hwnd == _lastFallbackHwnd && now - _lastFallbackTicks < 1000)
            return;

        _lastFallbackHwnd = hwnd;
        _lastFallbackTicks = now;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (NativeMethods.GetForegroundWindow() != hwnd)
                return;

            SendAltShift();
            Thread.Sleep(45);

            IntPtr layout = GetKeyboardLayoutForThread(threadId);
            Log.Write(
                $"fallback target=0x{target.ToInt64():X8} attempt={attempt + 1} " +
                $"hkl=0x{layout.ToInt64():X8} english={IsEnglishLayout(layout)}");

            if (SameLanguage(layout, target))
                return;
        }
    }

    private static void SendAltShift()
    {
        NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(NativeMethods.VK_SHIFT, 0, 0, UIntPtr.Zero);
        Thread.Sleep(20);
        NativeMethods.keybd_event(NativeMethods.VK_SHIFT, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        NativeMethods.keybd_event(NativeMethods.VK_MENU, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    private void ScheduleBoost(IntPtr hwnd, uint threadId)
    {
        long now = Environment.TickCount64;

        foreach (int delay in _settings.ForceDelayMs)
        {
            _pending.Add(new PendingForce
            {
                DueTicks = now + Math.Max(0, delay),
                Hwnd = hwnd,
                ThreadId = threadId
            });
        }
    }

    private void ProcessPendingForces()
    {
        if (_pending.Count == 0)
            return;

        long now = Environment.TickCount64;

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            PendingForce pending = _pending[i];
            if (pending.DueTicks > now)
                continue;

            _pending.RemoveAt(i);

            if (NativeMethods.GetForegroundWindow() != pending.Hwnd)
                continue;

            ForceEnglish(pending.Hwnd, pending.ThreadId, scheduleBoost: false);
        }
    }

    private static IntPtr GetKeyboardLayoutForThread(uint threadId)
    {
        return threadId == 0
            ? NativeMethods.GetKeyboardLayout(0)
            : NativeMethods.GetKeyboardLayout(threadId);
    }

    private static bool IsEnglishLayout(IntPtr hkl)
    {
        long value = hkl.ToInt64();
        if (value == 0)
            return false;

        return (value & 0xFF) == 0x09;
    }

    private static IntPtr FindEnglishLayout()
    {
        int count = NativeMethods.GetKeyboardLayoutList(0, null);
        if (count <= 0)
            return IntPtr.Zero;

        var layouts = new IntPtr[count];
        int received = NativeMethods.GetKeyboardLayoutList(count, layouts);
        if (received <= 0)
            return IntPtr.Zero;

        IntPtr firstEnglish = IntPtr.Zero;

        for (int i = 0; i < received; i++)
        {
            long hkl = layouts[i].ToInt64();
            long langId = hkl & 0xFFFF;

            if (langId == 0x0409)
                return layouts[i];

            if (firstEnglish == IntPtr.Zero && (langId & 0xFF) == 0x09)
                firstEnglish = layouts[i];
        }

        return firstEnglish;
    }

    private static void SetDefaultEnglish()
    {
        IntPtr english = FindEnglishLayout();
        if (english == IntPtr.Zero)
            return;

        IntPtr buffer = Marshal.AllocHGlobal(IntPtr.Size);

        try
        {
            Marshal.WriteIntPtr(buffer, english);
            NativeMethods.SystemParametersInfo(
                NativeMethods.SPI_SETDEFAULTINPUTLANG,
                0,
                buffer,
                NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
    }
}
