using System.Runtime.InteropServices;
using System.Text.Json;
using static Driftdesk.Native;
namespace Driftdesk;

/// Infinite horizontal strip of window columns, after niri / PaperWM. Off until toggled; restores every window when turned off.
class Strip
{
    public class Col { public List<IntPtr> Wins = new(); public double Width = 0.5; }
    record Saved(long Hwnd, uint Pid, int[] P);

    static readonly double[] Widths = { 1 / 3.0, 0.5, 2 / 3.0, 1 };
    const int Gap = 12;
    readonly Func<Screen> screen;
    readonly Func<JsonElement> cfg;
    readonly string restoreFile;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 250 }, anim = new() { Interval = 8 };
    readonly Dictionary<IntPtr, WINDOWPLACEMENT> saved = new();
    readonly HashSet<IntPtr> refused = new();
    readonly List<Col> cols = new();
    readonly HookProc hookProc;
    IntPtr hook, lastFg;
    double scroll, from, to;
    long animStart;
    int focus;
    bool paused;
    public bool On { get; private set; }
    public event Action Changed;

    public Strip(Func<Screen> screen, Func<JsonElement> cfg, string restoreFile)
    {
        this.screen = screen; this.cfg = cfg; this.restoreFile = restoreFile;
        hookProc = Wheel;
        poll.Tick += (_, _) => Reconcile();
        anim.Tick += (_, _) => Step();
        RestoreAfterCrash();
    }

    // ---- pure layout maths (covered by --selftest)
    public static double[] Lefts(IList<double> widths, double view)
    {
        var x = new double[widths.Count]; double at = 0;
        for (int i = 0; i < widths.Count; i++) { x[i] = at; at += widths[i] * view; }
        return x;
    }
    /// Scroll position, always on a column edge, that shows column i with the least movement.
    /// Landing on an edge keeps a column from being cut in half by the left side of the screen.
    public static double ScrollFor(IList<double> widths, double view, double current, int i)
    {
        var x = Lefts(widths, view);
        if (x[i] <= current) return x[i];
        double right = x[i] + widths[i] * view;
        if (right <= current + view + 1) return current;
        return x.First(e => e >= right - view - 1);
    }

    bool Listed(string name, string proc)
    {
        var c = cfg();
        return c.ValueKind == JsonValueKind.Object && c.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            && a.EnumerateArray().Any(e => string.Equals(e.GetString(), proc, StringComparison.OrdinalIgnoreCase));
    }
    bool HasList(string name) { var c = cfg(); return c.ValueKind == JsonValueKind.Object && c.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0; }

    bool Manageable(IntPtr h)
    {
        if (refused.Contains(h) || !IsWindowVisible(h) || IsIconic(h) || Cloaked(h) || GetWindow(h, 4) != 0) return false;
        if ((GetLong(h, GWL_STYLE) & WS_THICKFRAME) == 0 || (GetLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return false;
        if (Title(h) == "" || Pid(h) == Environment.ProcessId) return false;
        if (Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        var p = ProcName(h);
        return !Listed("ignore", p) && (!HasList("only") || Listed("only", p));
    }

    List<IntPtr> Find(bool onScreenOnly)
    {
        var b = screen().Bounds; var list = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (cols.Any(c => c.Wins.Contains(h))) return true;
            if (!Manageable(h)) return true;
            var r = Frame(h);
            if (onScreenOnly && !b.Contains((r.L + r.R) / 2, (r.T + r.B) / 2)) return true;
            if (r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom && !IsZoomed(h)) return true; // fullscreen
            list.Add(h); return true;
        }, 0);
        return list;
    }

    public void Toggle() { if (On) Disable(); else Enable(); }

    void Enable()
    {
        On = true; refused.Clear(); cols.Clear(); scroll = to = 0; focus = 0;
        foreach (var h in Find(true).OrderBy(h => Frame(h).L)) Add(h, cols.Count);
        lastFg = GetForegroundWindow();
        int i = cols.FindIndex(c => c.Wins.Contains(lastFg));
        poll.Start(); SetHook(true);
        Focus(Math.Max(i, 0), false);
    }

    void Add(IntPtr h, int at)
    {
        var p = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        GetWindowPlacement(h, ref p); saved[h] = p; WriteRestore();
        var view = screen().WorkingArea.Width;
        double frac = IsZoomed(h) ? 1 : Widths.MinBy(w => Math.Abs(w - Frame(h).W / (double)view));
        if (IsZoomed(h)) ShowWindowAsync(h, 4);
        cols.Insert(Math.Min(at, cols.Count), new Col { Wins = { h }, Width = frac });
    }

    public void Disable()
    {
        if (!On) return;
        On = false; poll.Stop(); anim.Stop(); SetHook(false);
        foreach (var (h, p) in saved) Restore(h, p);
        saved.Clear(); cols.Clear();
        try { File.Delete(restoreFile); } catch (IOException e) { Log.Write("strip restore file: " + e.Message); }
        Changed?.Invoke();
    }

    static void Restore(IntPtr h, WINDOWPLACEMENT p)
    {
        if (!IsWindow(h)) return;
        p.length = Marshal.SizeOf<WINDOWPLACEMENT>();
        SetWindowPlacement(h, ref p);
    }

    void WriteRestore()
    {
        var rows = saved.Select(k => new Saved(k.Key, Pid(k.Key), new[] { k.Value.flags, k.Value.showCmd, k.Value.min.X, k.Value.min.Y, k.Value.max.X, k.Value.max.Y, k.Value.normal.L, k.Value.normal.T, k.Value.normal.R, k.Value.normal.B }));
        File.WriteAllText(restoreFile, JsonSerializer.Serialize(rows));
    }

    void RestoreAfterCrash()
    {
        if (!File.Exists(restoreFile)) return;
        try
        {
            foreach (var s in JsonSerializer.Deserialize<List<Saved>>(File.ReadAllText(restoreFile)))
                if (Pid((IntPtr)s.Hwnd) == s.Pid)
                    Restore((IntPtr)s.Hwnd, new WINDOWPLACEMENT { flags = s.P[0], showCmd = s.P[1], min = new() { X = s.P[2], Y = s.P[3] }, max = new() { X = s.P[4], Y = s.P[5] }, normal = new() { L = s.P[6], T = s.P[7], R = s.P[8], B = s.P[9] } });
        }
        catch (Exception e) { Log.Write("strip crash restore: " + e.Message); }
        File.Delete(restoreFile);
    }

    /// Fullscreen game in front: stop hooking the mouse and stop moving windows.
    public void Pause(bool p)
    {
        if (paused == p) return;
        paused = p;
        if (On) SetHook(!p);
    }

    void Reconcile()
    {
        if (paused || anim.Enabled) return;
        bool dirty = false;
        foreach (var c in cols.ToList())
        {
            // Minimised windows leave the strip and rejoin when restored.
            dirty |= c.Wins.RemoveAll(h => !IsWindow(h) || !IsWindowVisible(h) || IsIconic(h)) > 0;
            if (c.Wins.Count == 0) cols.Remove(c);
        }
        foreach (var dead in saved.Keys.Where(h => !IsWindow(h)).ToList()) { saved.Remove(dead); dirty = true; }
        foreach (var h in Find(true)) { Add(h, focus + 1); dirty = true; }
        focus = Math.Clamp(focus, 0, Math.Max(cols.Count - 1, 0));
        var fg = GetForegroundWindow();
        if (fg != lastFg)
        {
            lastFg = fg;
            int i = cols.FindIndex(c => c.Wins.Contains(fg));
            if (i >= 0) { Focus(i, false); return; }
        }
        if (dirty) Focus(focus, false);
    }

    public void Cmd(string act, int arg = 0)
    {
        if (act == "toggle") { Toggle(); return; }
        if (!On || cols.Count == 0) return;
        var c = cols[focus];
        switch (act)
        {
            case "left": Focus(focus - 1, true); break;
            case "right": Focus(focus + 1, true); break;
            case "goto": Focus(arg, true); break;
            case "moveLeft": Move(-1); break;
            case "moveRight": Move(1); break;
            case "width":
                c.Width = Widths[(Array.IndexOf(Widths, Widths.MinBy(w => Math.Abs(w - c.Width))) + 1) % Widths.Length];
                Focus(focus, false); break;
            case "stack" when focus > 0:
                cols[focus - 1].Wins.AddRange(c.Wins); cols.RemoveAt(focus); Focus(focus - 1, false); break;
            case "unstack" when c.Wins.Count > 1:
                var last = c.Wins[^1]; c.Wins.RemoveAt(c.Wins.Count - 1);
                cols.Insert(focus + 1, new Col { Wins = { last }, Width = c.Width }); Focus(focus + 1, true); break;
        }
    }

    void Move(int d)
    {
        int t = focus + d;
        if (t < 0 || t >= cols.Count) return;
        (cols[focus], cols[t]) = (cols[t], cols[focus]);
        Focus(t, false);
    }

    void Focus(int i, bool activate)
    {
        if (cols.Count > 0)
        {
            focus = Math.Clamp(i, 0, cols.Count - 1);
            if (activate)
            {
                lastFg = cols[focus].Wins[0];
                // Windows may refuse to hand over focus, so raise the column on its own as well.
                foreach (var h in cols[focus].Wins)
                    if ((GetLong(h, GWL_EXSTYLE) & 8) == 0)
                        foreach (var z in new[] { HWND_TOPMOST, HWND_NOTOPMOST }) SetWindowPos(h, z, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
                SetForegroundWindow(lastFg);
            }
            from = scroll;
            to = ScrollFor(cols.Select(c => c.Width).ToList(), screen().WorkingArea.Width, to, focus);
            animStart = Environment.TickCount64;
            anim.Start();
        }
        Changed?.Invoke();
    }

    void Step()
    {
        double t = Math.Min((Environment.TickCount64 - animStart) / 200.0, 1);
        scroll = from + (to - from) * (1 - Math.Pow(1 - t, 3));
        if (t >= 1) { scroll = to; anim.Stop(); }
        Place();
    }

    void Place()
    {
        var wa = screen().WorkingArea;
        var others = Screen.AllScreens.Where(s => s.DeviceName != screen().DeviceName).Select(s => s.Bounds).ToArray();
        int parkY = Screen.AllScreens.Max(s => s.Bounds.Bottom) + 200;
        var x = Lefts(cols.Select(c => c.Width).ToList(), wa.Width);
        for (int i = 0; i < cols.Count; i++)
        {
            var c = cols[i]; int n = c.Wins.Count;
            int left = wa.Left + (int)(x[i] - scroll) + Gap / 2, w = (int)(c.Width * wa.Width) - Gap, h = (wa.Height - Gap * (n + 1)) / n;
            for (int k = 0; k < n; k++)
            {
                var r = new Rectangle(left, wa.Top + Gap + k * (h + Gap), w, h);
                // A neighbouring monitor would show the part that hangs off this one, so park that column below every screen.
                if (others.Any(o => o.IntersectsWith(r))) r.Y = parkY;
                var hw = c.Wins[k];
                GetWindowRect(hw, out var wr); var fr = Frame(hw);
                if (!SetWindowPos(hw, 0, r.X - (fr.L - wr.L), r.Y - (fr.T - wr.T), r.Width + wr.W - fr.W, r.Height + wr.H - fr.H, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS))
                {
                    refused.Add(hw); // elevated window: Windows will not let us move it
                    Log.Write("strip: cannot move " + ProcName(hw));
                }
            }
        }
        if (cols.Any(c => c.Wins.RemoveAll(refused.Contains) > 0)) { cols.RemoveAll(c => c.Wins.Count == 0); focus = Math.Clamp(focus, 0, Math.Max(cols.Count - 1, 0)); }
    }

    public object State() => new
    {
        on = On, focus,
        cols = cols.Select(c => new { width = c.Width, titles = c.Wins.Select(Title), apps = c.Wins.Select(ProcName) })
    };

    void SetHook(bool on)
    {
        if (on && hook == 0) hook = SetWindowsHookExW(14, hookProc, 0, 0);
        else if (!on && hook != 0) { UnhookWindowsHookEx(hook); hook = 0; }
    }

    long lastWheel;
    IntPtr Wheel(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && w == 0x20A && GetAsyncKeyState(0x11) < 0 && GetAsyncKeyState(0x12) < 0)
        {
            short d = (short)(Marshal.PtrToStructure<MSLLHOOKSTRUCT>(l).mouseData >> 16);
            if (Environment.TickCount64 - lastWheel > 90)
            {
                lastWheel = Environment.TickCount64;
                SynchronizationContext.Current?.Post(_ => Cmd(d > 0 ? "left" : "right"), null);
            }
            return 1;
        }
        return CallNextHookEx(hook, code, w, l);
    }
}
