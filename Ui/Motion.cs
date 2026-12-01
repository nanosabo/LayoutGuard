using System.Runtime.InteropServices;

namespace LayoutGuard;

/// <summary>One UI timer shared by every animated control.</summary>
internal static class Motion
{
    private static readonly System.Windows.Forms.Timer Timer = new() { Interval = 8 };
    private static readonly List<Action> Ticks = [];
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    private static long _last;
    private static float _dt = 0.016f;
    private static bool _hooked;
    private static bool _hires;

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);

    public static IDisposable Every(Action tick)
    {
        Ticks.Add(tick);
        if (!_hooked)
        {
            _hooked = true;
            Timer.Tick += (_, _) =>
            {
                long now = Clock.ElapsedTicks;
                _dt = Math.Clamp((now - _last) / (float)System.Diagnostics.Stopwatch.Frequency, 0.001f, 0.032f);
                _last = now;

                foreach (Action item in Ticks.ToArray())
                    item();

                if (Ticks.Count == 0)
                    StopClock();
            };
        }

        if (!Timer.Enabled)
            StartClock();

        return new Subscription(tick);
    }

    /// <summary>
    /// Closes <paramref name="ease"/> of the remaining gap per 16 ms, independent of the real frame time.
    /// </summary>
    public static float Towards(float current, float target, float ease = 0.22f)
    {
        ease = Math.Clamp(ease, 0.05f, 0.85f);
        float rate = -MathF.Log(1f - ease) / 0.016f;
        float step = 1f - MathF.Exp(-rate * _dt);
        float next = current + (target - current) * step;
        return Math.Abs(target - next) < 0.004f ? target : next;
    }

    private static void StartClock()
    {
        _last = Clock.ElapsedTicks;
        if (!_hires)
        {
            timeBeginPeriod(1);
            _hires = true;
        }

        Timer.Start();
    }

    private static void StopClock()
    {
        Timer.Stop();
        if (!_hires)
            return;

        timeEndPeriod(1);
        _hires = false;
    }

    private sealed class Subscription(Action tick) : IDisposable
    {
        public void Dispose() => Ticks.Remove(tick);
    }
}
