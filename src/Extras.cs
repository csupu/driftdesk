using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using NAudio.CoreAudioApi;
using static Driftdesk.Native;
namespace Driftdesk;

/// Per-core load, processes and disk traffic for the performance widget. No admin rights needed.
class Perf
{
    [DllImport("ntdll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int need);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string n, uint access, int share, IntPtr sec, int mode, int flags, IntPtr t);
    [DllImport("kernel32")] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, IntPtr i, int il, byte[] o, int ol, out int n, IntPtr ov);

    public record Row(int pid, string name, double cpu, double mem, int threads, int count);
    readonly object gate = new();
    long[] idle, busy; Dictionary<int, (long start, long cpu)> times = new(); Dictionary<string, (long r, long w)> io = new(); long at;
    double[] cores = []; List<Row> rows = new(); object[] disks = [];

    static T Query<T>(int cls, int size, Func<IntPtr, int, T> read)
    {
        while (true)
        {
            var p = Marshal.AllocHGlobal(size);
            try
            {
                int st = NtQuerySystemInformation(cls, p, size, out int need);
                if (st == unchecked((int)0xC0000004)) { size = Math.Max(size * 2, need + 65536); continue; }
                if (st != 0) throw new Exception($"Windows refused process data (0x{st:x})");
                return read(p, need);
            }
            finally { Marshal.FreeHGlobal(p); }
        }
    }

    void Sample()
    {
        long now = Stopwatch.GetTimestamp(); double sec = Stopwatch.GetElapsedTime(at, now).TotalSeconds;
        if (at != 0 && sec < 0.8) return; // several widgets may ask; they share one sample
        at = now;
        var (i1, b1) = Query(8, 48 * Environment.ProcessorCount, (p, n) =>
        {
            int c = n / 48; var i = new long[c]; var b = new long[c];
            for (int k = 0; k < c; k++) { i[k] = Marshal.ReadInt64(p, k * 48); b[k] = Marshal.ReadInt64(p, k * 48 + 8) + Marshal.ReadInt64(p, k * 48 + 16); } // kernel time includes idle
            return (i, b);
        });
        if (idle?.Length == i1.Length) cores = i1.Select((v, k) => { double t = b1[k] - busy[k]; return t > 0 ? Math.Clamp(100 * (1 - (v - idle[k]) / t), 0, 100) : 0; }).ToArray();
        (idle, busy) = (i1, b1);

        var next = new Dictionary<int, (long, long)>(); int cpus = Environment.ProcessorCount;
        rows = Query(5, 1 << 20, (p, _) =>
        {
            var o = new List<Row>();
            for (int off = 0; ;)
            {
                var e = p + off; int pid = (int)Marshal.ReadInt64(e, 80); long start = Marshal.ReadInt64(e, 32), cpu = Marshal.ReadInt64(e, 40) + Marshal.ReadInt64(e, 48);
                if (pid != 0)
                {
                    next[pid] = (start, cpu); var buf = Marshal.ReadIntPtr(e, 64);
                    var name = buf == 0 ? "System" : Marshal.PtrToStringUni(buf, Marshal.ReadInt16(e, 56) / 2);
                    double use = times.TryGetValue(pid, out var was) && was.start == start ? (cpu - was.cpu) / 1e7 / sec / cpus * 100 : 0;
                    o.Add(new(pid, name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name, use, Marshal.ReadInt64(e, 8) / 1048576.0, Marshal.ReadInt32(e, 4), 1));
                }
                int step = Marshal.ReadInt32(e); if (step == 0) return o; off += step;
            }
        });
        times = next;

        disks = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d =>
        {
            var k = d.Name[..2]; var o = new byte[88]; double r = 0, w = 0;
            using var h = CreateFileW(@"\\.\" + k, 0, 3, 0, 3, 0, 0);
            if (!h.IsInvalid && DeviceIoControl(h, 0x70020, 0, 0, o, 88, out _, 0))
            {
                var cur = (BitConverter.ToInt64(o, 0), BitConverter.ToInt64(o, 8));
                if (io.TryGetValue(k, out var was)) { r = (cur.Item1 - was.r) / sec; w = (cur.Item2 - was.w) / sec; }
                io[k] = cur;
            }
            return (object)new { name = k, used = (d.TotalSize - d.TotalFreeSpace) / 1073741824.0, total = d.TotalSize / 1073741824.0, read = Math.Max(0, r), write = Math.Max(0, w) };
        }).ToArray();
    }

    public static IEnumerable<Row> Pick(IEnumerable<Row> all, string sort, string filter, bool group, int n)
    {
        if (!string.IsNullOrWhiteSpace(filter)) all = all.Where(r => r.name.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase) || r.pid.ToString() == filter.Trim());
        if (group) all = all.GroupBy(r => r.name).Select(g => new Row(g.Count() == 1 ? g.First().pid : 0, g.Key, g.Sum(r => r.cpu), g.Sum(r => r.mem), g.Sum(r => r.threads), g.Count()));
        return (sort switch { "Memory" => all.OrderByDescending(r => r.mem), "Name" => all.OrderBy(r => r.name, StringComparer.OrdinalIgnoreCase), "PID" => all.OrderBy(r => r.pid), _ => all.OrderByDescending(r => r.cpu).ThenByDescending(r => r.mem) }).Take(Math.Clamp(n, 1, 200));
    }

    public object Read(string sort, string filter, bool group, int n) { lock (gate) { Sample(); return new { cores, disks, total = rows.Count, procs = Pick(rows, sort, filter, group, n).ToArray() }; } }

    /// Ends one process. The name must still match, because Windows reuses process numbers.
    public static void Kill(int pid, string name)
    {
        using var p = Process.GetProcessById(pid);
        if (!string.Equals(p.ProcessName, name, StringComparison.OrdinalIgnoreCase)) throw new Exception("That process has already ended.");
        try { p.Kill(); } catch (System.ComponentModel.Win32Exception) { throw new Exception($"Windows does not allow ending {name} without administrator rights."); }
    }
}

/// Volume for each app and the output device, the job EarTrumpet does from the tray.
static class Mixer
{
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
        void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    static IEnumerable<(string name, AudioSessionControl s)> Sessions(MMDevice d)
    {
        var all = d.AudioSessionManager.Sessions;
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i]; string n;
            if (s.IsSystemSoundsSession) n = "System sounds";
            else try { using var p = Process.GetProcessById((int)s.GetProcessID); n = p.ProcessName; } catch (ArgumentException) { continue; }
            yield return (n, s);
        }
    }
    public static object List()
    {
        using var e = new MMDeviceEnumerator(); using var d = e.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return new
        {
            master = d.AudioEndpointVolume.MasterVolumeLevelScalar, muted = d.AudioEndpointVolume.Mute,
            devices = e.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Select(x => new { id = x.ID, name = x.FriendlyName, on = x.ID == d.ID }).ToArray(),
            apps = Sessions(d).GroupBy(x => x.name).Select(g => new { name = g.Key, volume = g.Max(x => x.s.SimpleAudioVolume.Volume), muted = g.All(x => x.s.SimpleAudioVolume.Mute) }).OrderBy(a => a.name).ToArray()
        };
    }
    public static void Set(string app, double? volume, bool? mute)
    {
        using var e = new MMDeviceEnumerator(); using var d = e.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        if (app == null) { if (volume is double m) d.AudioEndpointVolume.MasterVolumeLevelScalar = (float)Math.Clamp(m, 0, 1); if (mute is bool q) d.AudioEndpointVolume.Mute = q; return; }
        foreach (var (_, s) in Sessions(d).Where(x => x.name == app).ToArray())
        {
            if (volume is double v) s.SimpleAudioVolume.Volume = (float)Math.Clamp(v, 0, 1);
            if (mute is bool b) s.SimpleAudioVolume.Mute = b;
        }
    }
    public static void Use(string id)
    {
        using var e = new MMDeviceEnumerator();
        if (!e.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Any(d => d.ID == id)) throw new Exception("That output is no longer connected.");
        var p = (IPolicyConfig)new PolicyConfigClient();
        for (int role = 0; role < 3; role++) { int hr = p.SetDefaultEndpoint(id, role); if (hr != 0) throw new Exception($"Windows refused the change (0x{hr:x})"); }
    }
}

/// Desktop apps this project hands work to.
static class Tools
{
    static string Local(string p) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), p);
    static string Programs(string p) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), p);
    static string First(params string[] p) => p.FirstOrDefault(File.Exists);
    public static string Twinkle() => First(Local(@"Programs\twinkle-tray\Twinkle Tray.exe"), Programs(@"Twinkle Tray\Twinkle Tray.exe"));
    public static string Filelight() => First(Programs(@"Filelight\bin\filelight.exe"), Local(@"Programs\Filelight\bin\filelight.exe"), Programs(@"KDE\Filelight\bin\filelight.exe"));
    public static string Playnite() => First(Local(@"Playnite\Playnite.DesktopApp.exe"), Programs(@"Playnite\Playnite.DesktopApp.exe"));

    public static void DiskMap(string drive)
    {
        if (!Regex.IsMatch(drive ?? "", "^[A-Za-z]:$")) throw new Exception("Not a drive: " + drive);
        Process.Start(new ProcessStartInfo(Filelight() ?? throw new Exception("Filelight is not installed.")) { ArgumentList = { drive + "\\" } });
    }

    // ---- brightness, through Twinkle Tray's command line
    public static async Task<object> Screens()
    {
        var exe = Twinkle() ?? throw new Exception("Twinkle Tray is not installed.");
        if (Process.GetProcessesByName("Twinkle Tray").Length == 0) { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); await Task.Delay(6000); }
        return ParseScreens(await Proc.Run(exe, ["--List"], 12));
    }
    public record Monitor(int num, string name, int level);
    public static List<Monitor> ParseScreens(string text)
    {
        var o = new List<Monitor>();
        foreach (var block in Regex.Split(Regex.Replace(text, @"\x1b\[[0-9;]*m", ""), @"(?=MonitorNum:)"))
        {
            string F(string k) => Regex.Match(block, k + @":\s*(.+?)\s*(?:\r|\n|$)") is { Success: true } m ? m.Groups[1].Value : null;
            if (int.TryParse(F("MonitorNum"), out int n) && int.TryParse(F("Brightness"), out int b)) o.Add(new(n, F("Name") ?? "Monitor " + n, b));
        }
        return o;
    }
    public static async Task Brightness(int num, int level) => await Proc.Run(Twinkle() ?? throw new Exception("Twinkle Tray is not installed."), [$"--MonitorNum={num}", $"--Set={Math.Clamp(level, 0, 100)}"], 12);

    // ---- app updates, from winget, which UniGetUI also uses
    public record Update(string name, string id, string from, string to);
    public static List<Update> ParseUpdates(string text)
    {
        var o = new List<Update>(); int[] c = null;
        foreach (var raw in text.Split('\n'))
        {
            var l = raw.TrimEnd('\r'); l = l[(l.LastIndexOf('\r') + 1)..];
            var h = Regex.Match(l, @"^\s*(Name\s+)(Id\s+)(Version\s+)(Available\s*)(Source)?");
            if (h.Success) { c = [h.Groups[1].Index, h.Groups[2].Index, h.Groups[3].Index, h.Groups[4].Index, h.Groups[5].Success ? h.Groups[5].Index : 9999]; continue; }
            if (c == null || l.StartsWith("---") || l.Length <= c[3]) continue;
            string Cut(int i) => l[c[i]..Math.Min(l.Length, c[i + 1])].Trim();
            if (Regex.IsMatch(Cut(1), @"^[^\s]+$") && Cut(3) != "") o.Add(new(Cut(0), Cut(1), Cut(2), Cut(3)));
        }
        return o;
    }
    public static async Task<object> Updates() => ParseUpdates(await Proc.Run("winget.exe", ["upgrade", "--source", "winget", "--accept-source-agreements", "--disable-interactivity"], 120));
    /// winget's own last line rarely says what to do about it.
    public static string Why(int code) => (uint)code switch
    {
        0x80190193 => "The download was refused. Get this one from the app's website.",
        0x8A15002B or 0x8A15008E => "This version does not match how the app was installed. Update it from inside the app.",
        0x8A150006 or 0x8A150052 => "The installer stopped, often because the app is in use. Close it and anything using it, then try again.",
        _ => null
    };
    static readonly SemaphoreSlim upgrading = new(1); // Windows installs one thing at a time
    public static async Task<object> Upgrade(string id)
    {
        if (!Regex.IsMatch(id ?? "", @"^[\w][\w.+-]*$")) throw new Exception("Not a package id: " + id);
        await upgrading.WaitAsync();
        // No time limit: closing an installer partway can break the app, and it may be waiting for an admin prompt.
        try { await Proc.Run("winget.exe", ["upgrade", "--id", id, "-e", "--source", "winget", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"], 0, true); }
        catch (Exception e) when (Why(e.HResult) is string why) { throw new Exception(why); }
        finally { upgrading.Release(); }
        return true;
    }
}

/// Equalizer settings written for Equalizer APO, the Windows counterpart of JamesDSP.
static class Sound
{
    static string Dir() => (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\EqualizerAPO", "ConfigPath", null) as string) is string d && Directory.Exists(d) ? d : null;
    public static object State() => new { installed = Dir() != null };
    static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public static readonly int[] Bands = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public static string Text(bool on, double[] eq, double bass, double treble, double wide, double preamp, string impulse)
    {
        var s = new StringBuilder("# Written by Driftdesk. Changes here are replaced.\r\nStage: post-mix\r\n"); // playback only, or it would also change microphones the APO is installed on
        if (!on) return s.ToString();
        eq = Bands.Select((_, i) => Math.Clamp(i < eq.Length ? eq[i] : 0, -12, 12)).ToArray(); bass = Math.Clamp(bass, 0, 12); treble = Math.Clamp(treble, 0, 12); wide = Math.Clamp(wide, 0, 100) / 200;
        // Lower the input by the largest boost, so nothing clips.
        double head = Math.Max(0, eq.Max()) + Math.Max(bass, treble) + 20 * Math.Log10(1 + 2 * wide);
        s.Append($"Preamp: {N(Math.Clamp(preamp, -30, 0) - head)} dB\r\n");
        s.Append("GraphicEQ: " + string.Join("; ", Bands.Select((f, i) => $"{f} {N(eq[i])}")) + "\r\n");
        if (bass > 0) s.Append($"Filter: ON LSC Fc 105 Hz Gain {N(bass)} dB Q 0.71\r\n");
        if (treble > 0) s.Append($"Filter: ON HSC Fc 8000 Hz Gain {N(treble)} dB Q 0.71\r\n");
        if (wide > 0) s.Append($"Copy: L={N(1 + wide)}*L+{N(-wide)}*R R={N(1 + wide)}*R+{N(-wide)}*L\r\n");
        if (!string.IsNullOrWhiteSpace(impulse)) s.Append("Convolution: " + impulse.Trim().ReplaceLineEndings("") + "\r\n");
        return s.ToString();
    }
    public static void Apply(string text)
    {
        var d = Dir() ?? throw new Exception("Equalizer APO is not installed yet.");
        File.WriteAllText(Path.Combine(d, "driftdesk.txt"), text);
        var main = Path.Combine(d, "config.txt"); var cur = File.Exists(main) ? File.ReadAllText(main) : "";
        if (!cur.Contains("Include: driftdesk.txt")) File.AppendAllText(main, (cur == "" || cur.EndsWith('\n') ? "" : "\r\n") + "Include: driftdesk.txt\r\n");
    }
}

/// Talks to the small extension in playnite/, which runs inside Playnite and answers on a pipe only this account can open.
static class Games
{
    static readonly SemaphoreSlim one = new(1);
    public static bool Linked => Tools.Playnite() != null && Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Playnite\Extensions\Driftdesk"));
    public static async Task<JsonElement> Ask(object request, bool launch)
    {
        await one.WaitAsync();
        try
        {
            var exe = Tools.Playnite() ?? throw new Exception("Playnite is not installed.");
            bool up = Process.GetProcessesByName("Playnite.DesktopApp").Concat(Process.GetProcessesByName("Playnite.FullscreenApp")).Any();
            if (!up) { if (!launch) throw new Exception("Playnite is not running."); Process.Start(new ProcessStartInfo(exe) { ArgumentList = { "--hidesplashscreen" } }); }
            using var p = new NamedPipeClientStream(".", "driftdesk-playnite", PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await p.ConnectAsync(up ? 3000 : 30000); }
            catch (TimeoutException) { throw new Exception("Playnite is open but its Driftdesk extension is not answering. Finish Playnite's first-run setup, then restart it."); }
            using var w = new StreamWriter(p, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true }; using var r = new StreamReader(p, leaveOpen: true);
            await w.WriteLineAsync(JsonSerializer.Serialize(request));
            var j = JsonDocument.Parse(await r.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)) ?? throw new Exception("Playnite closed the connection.")).RootElement;
            return j.GetProperty("ok").GetBoolean() ? j.GetProperty("result") : throw new Exception(j.GetProperty("error").GetString());
        }
        finally { one.Release(); }
    }
}

/// Real browser views laid over the Mini browser widgets. They have their own profile and no access to Driftdesk's commands.
class Browsers
{
    readonly Control host; readonly string folder; readonly Action<string, object> post;
    readonly Dictionary<string, WebView2> views = new(); Task<CoreWebView2Environment> env;
    public Browsers(Control host, string folder, Action<string, object> post) { this.host = host; this.folder = folder; this.post = post; }

    /// Addresses pass through; anything else becomes a search.
    public static string Address(string text)
    {
        text = (text ?? "").Trim();
        if (Regex.IsMatch(text, "^https?://", RegexOptions.IgnoreCase) && Uri.TryCreate(text, UriKind.Absolute, out _)) return text;
        if (Regex.IsMatch(text, @"^localhost(:\d+)?(/|$)")) return "http://" + text;
        if (Regex.IsMatch(text, @"^[^\s/:]+\.[a-zA-Z]{2,}(:\d+)?(/\S*)?$")) return "https://" + text;
        return "https://duckduckgo.com/?q=" + Uri.EscapeDataString(text);
    }

    public async Task Place(string id, string url, Rectangle r, bool visible)
    {
        if (!views.TryGetValue(id, out var v))
        {
            if (!visible) return;
            views[id] = v = new WebView2 { Bounds = r, DefaultBackgroundColor = Color.FromArgb(24, 26, 30) };
            host.Controls.Add(v); v.BringToFront();
            await v.EnsureCoreWebView2Async(await (env ??= CoreWebView2Environment.CreateAsync(null, folder)));
            var c = v.CoreWebView2;
            void Tell(bool loading) => post("browser:" + id, new { url = c.Source, title = c.DocumentTitle, back = c.CanGoBack, forward = c.CanGoForward, loading });
            c.NavigationStarting += (_, a) => { if (!Regex.IsMatch(a.Uri, "^(https?:|about:blank|data:|blob:)", RegexOptions.IgnoreCase)) a.Cancel = true; else Tell(true); };
            c.NavigationCompleted += (_, _) => Tell(false); c.SourceChanged += (_, _) => Tell(false); c.DocumentTitleChanged += (_, _) => Tell(false);
            c.NewWindowRequested += (_, a) => { a.Handled = true; if (Regex.IsMatch(a.Uri, "^https?:", RegexOptions.IgnoreCase)) c.Navigate(a.Uri); };
            c.Navigate(Address(url));
        }
        v.Bounds = r; v.Visible = visible;
        // Out of sight: let the page sleep, unless it is playing something. Showing it again wakes it.
        if (!visible && v.CoreWebView2 is { IsDocumentPlayingAudio: false } sleepy) await sleepy.TrySuspendAsync();
    }
    public void Go(string id, string act, string url)
    {
        if (!views.TryGetValue(id, out var v) || v.CoreWebView2 is not { } c) throw new Exception("That browser is not open.");
        switch (act) { case "back": c.GoBack(); break; case "forward": c.GoForward(); break; case "reload": c.Reload(); break; case "go": c.Navigate(Address(url)); break;
            case "out": Process.Start(new ProcessStartInfo(c.Source) { UseShellExecute = true }); break; default: throw new Exception("Unknown browser action " + act); }
    }
    /// Drops the views of widgets that no longer exist.
    public void Keep(ICollection<string> ids) { foreach (var id in views.Keys.Where(k => !ids.Contains(k)).ToArray()) { host.Controls.Remove(views[id]); views[id].Dispose(); views.Remove(id); } }
}

/// The window that draws moving wallpapers. It sits behind the desktop icons, where Windows paints the normal picture.
class Backdrop : Form
{
    [DllImport("user32")] static extern IntPtr SetParent(IntPtr c, IntPtr p);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr after, string cls, string title);
    [DllImport("user32")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32")] static extern int MapWindowPoints(IntPtr from, IntPtr to, ref POINT p, int n);

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
    IntPtr parent; string json; bool ready; public WebView2 View => web;
    public Backdrop() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Text = "Driftdesk backdrop"; Controls.Add(web); }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= WS_EX_TOOLWINDOW | 0x08000000; return p; } } // never takes focus

    public async Task Open(CoreWebView2Environment env, string ui, Rectangle area)
    {
        Bounds = area; _ = Handle;
        var prog = FindWindowW("Progman", null);
        SendMessageTimeoutW(prog, 0x052C, 0xD, 1, 0, 1000, out _); // asks Explorer to split the icons from the picture
        var icons = FindWindowExW(prog, 0, "SHELLDLL_DefView", null);
        if (icons != 0) parent = prog; // Windows 11 24H2 and later keep both inside Progman
        else EnumWindows((h, _) => { if (FindWindowExW(h, 0, "SHELLDLL_DefView", null) != 0) parent = FindWindowExW(0, h, "WorkerW", null); return parent == 0; }, 0);
        if (parent == 0) throw new Exception("Could not find the desktop's picture layer.");
        SetLong(Handle, GWL_STYLE, (IntPtr)(((long)GetLong(Handle, GWL_STYLE) & ~0x80000000L) | 0x40000000L)); // popup to child
        MakeTransparent(Handle);
        SetParent(Handle, parent); Fit(area, icons);
        Show(); Fit(area, icons);
        await web.EnsureCoreWebView2Async(env);
        var c = web.CoreWebView2;
        c.SetVirtualHostNameToFolderMapping("drift.example", ui, CoreWebView2HostResourceAccessKind.Deny);
        c.NavigationStarting += (_, a) => { if (a.Uri != "https://drift.example/scene.html") a.Cancel = true; };
        c.NavigationCompleted += (_, _) => { ready = true; if (json != null) c.PostWebMessageAsJson(json); };
        c.Navigate("https://drift.example/scene.html");
    }
    void Fit(Rectangle a, IntPtr icons)
    {
        var p = new POINT { X = a.Left, Y = a.Top }; MapWindowPoints(0, parent, ref p, 1);
        SetWindowPos(Handle, icons != 0 ? icons : 0, p.X, p.Y, a.Width, a.Height, SWP_NOACTIVATE);
    }
    public void Tell(string message) { json = message; if (ready) web.CoreWebView2.PostWebMessageAsJson(message); }
}

/// The top bar of one monitor: a window of its own above your apps. Windows keeps its strip of the screen free, like it does for the taskbar.
class Bar : Form
{
    struct APPBARDATA { public int size; public IntPtr hwnd; public uint callback, edge; public RECT rc; public IntPtr l; }
    [DllImport("shell32")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
    const int Notify = 0x8001, High = 30; // High matches --barh in ui/style.css

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };
    static readonly Dictionary<string, string> last = new(); // shared by every bar: newest message of each kind, for a page that loads later
    public readonly string Monitor; public Screen Here => Screen.AllScreens.FirstOrDefault(s => s.DeviceName == Monitor) ?? Screen.PrimaryScreen;
    bool ready, reserved; Rectangle strip;
    public Bar(string monitor) { Monitor = monitor; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Text = "Driftdesk bar"; Controls.Add(web); }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= WS_EX_TOOLWINDOW | 0x08000000 | 8; return p; } } // never takes focus, always on top

    public async Task Open(CoreWebView2Environment env, string ui, EventHandler<CoreWebView2WebMessageReceivedEventArgs> onPage)
    {
        MakeTransparent(Handle); // no owner: sharing Progman with the desktop window would drop the bar whenever that one is lowered
        var d = Data(); SHAppBarMessage(0, ref d); reserved = true; Reserve(); Show();
        await web.EnsureCoreWebView2Async(env);
        var c = web.CoreWebView2;
        c.Settings.IsStatusBarEnabled = c.Settings.IsZoomControlEnabled = c.Settings.AreBrowserAcceleratorKeysEnabled = c.Settings.AreDefaultContextMenusEnabled = false;
        c.SetVirtualHostNameToFolderMapping("drift.example", ui, CoreWebView2HostResourceAccessKind.Deny);
        c.NavigationStarting += (_, a) => { ready = false; if (a.Uri != "https://drift.example/bar.html") a.Cancel = true; };
        c.NewWindowRequested += (_, a) => a.Handled = true;
        c.PermissionRequested += (_, a) => a.State = CoreWebView2PermissionState.Deny;
        c.WebMessageReceived += onPage;
        c.NavigationCompleted += (_, _) => { ready = true; foreach (var m in last.Values) c.PostWebMessageAsJson(m); };
        c.ProcessFailed += (_, a) => { if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); };
        c.Navigate("https://drift.example/bar.html");
    }
    APPBARDATA Data() => new() { size = Marshal.SizeOf<APPBARDATA>(), hwnd = Handle, callback = Notify, edge = 1 };

    /// Asks Windows for the top strip of the monitor. Does nothing when it is already ours.
    public void Reserve()
    {
        if (!reserved) return;
        var s = Here.Bounds; int high = High * DeviceDpi / 96;
        var d = Data(); d.rc = RECT.From(new(s.Left, s.Top, s.Width, high));
        SHAppBarMessage(2, ref d); d.rc.B = d.rc.T + high;
        var want = Rectangle.FromLTRB(d.rc.L, d.rc.T, d.rc.R, d.rc.B);
        if (want != strip) { SHAppBarMessage(3, ref d); strip = want; }
        SetWindowPos(Handle, HWND_TOPMOST, strip.X, strip.Y, strip.Width, strip.Height, SWP_NOACTIVATE);
    }
    /// Shows or hides the bar, and lets clicks through while a full-screen app is under it. The strip stays reserved, so no window moves.
    public void Keep(bool on, bool full)
    {
        if (!reserved) return;
        long ex = (long)GetLong(Handle, GWL_EXSTYLE), want = full ? ex | WS_EX_TRANSPARENT : ex & ~(long)WS_EX_TRANSPARENT;
        if (want != ex) SetLong(Handle, GWL_EXSTYLE, (IntPtr)want);
        if (on != Visible) Visible = on;
        if (on && full) Raise(); // a full-screen game is often always on top too
    }
    public void Raise() => SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    public void Reload() { if (ready) web.CoreWebView2.Reload(); }
    public void Tell(string type, string message)
    {
        if (type is not ("stats" or "media" or "weather" or "orca" or "strip" or "wallpaper" or "config")) return;
        if (type != "config") last[type] = message; // a page that loads later asks for the config itself
        if (ready) web.CoreWebView2.PostWebMessageAsJson(message);
    }
    /// Front to back: the first window that fills the usable screen decides. It is full screen when it also covers the bar and the taskbar.
    public static bool Full(IEnumerable<Rectangle> front, Rectangle work, Rectangle all) => front.FirstOrDefault(r => r.Contains(work)).Contains(all);

    /// A window as big as the monitor that starts where the free space starts, so it hangs off the far edges.
    public static bool Slid(Rectangle r, Rectangle work, Rectangle all) => r.Size == all.Size && r.Location == work.Location && r.Location != all.Location;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = 3; return; } // WM_MOUSEACTIVATE: a click keeps your app focused
        if (m.Msg == Notify && m.WParam == 1) Reserve(); // the taskbar or another bar moved
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { if (reserved) { reserved = false; var d = Data(); SHAppBarMessage(1, ref d); } base.OnFormClosed(e); }
}

/// freecode's chats, read from its own database. Opened read-only: freecode has no public way to take messages from another app.
static class Freecode
{
    const string Lib = "winsqlite3"; // ships with Windows
    [DllImport(Lib)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string f, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport(Lib)] static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int n, out IntPtr st, IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_bind_text(IntPtr st, int i, [MarshalAs(UnmanagedType.LPUTF8Str)] string v, int n, IntPtr free);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr st);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text(IntPtr st, int i);
    [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr st);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr st);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg(IntPtr db);

    public static bool Here => File.Exists(Db);
    static string Db => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".freecode\native\data\opencode\opencode.db");
    static List<string[]> Query(string sql, string arg = null)
    {
        if (!File.Exists(Db)) throw new Exception("freecode has no chats on this PC yet.");
        IntPtr db = 0, st = 0;
        try
        {
            if (sqlite3_open_v2(Db, out db, 1 /* read only */, 0) != 0) throw new Exception("Could not open freecode's chats.");
            sqlite3_busy_timeout(db, 1500);
            if (sqlite3_prepare_v2(db, sql, -1, out st, 0) != 0) throw new Exception("freecode changed how it stores chats: " + Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
            if (arg != null) sqlite3_bind_text(st, 1, arg, -1, -1);
            var o = new List<string[]>(); int n = sqlite3_column_count(st), rc;
            while ((rc = sqlite3_step(st)) == 100) o.Add(Enumerable.Range(0, n).Select(i => Marshal.PtrToStringUTF8(sqlite3_column_text(st, i))).ToArray());
            return rc == 101 ? o : throw new Exception("Could not read freecode's chats: " + Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
        }
        finally { if (st != 0) sqlite3_finalize(st); if (db != 0) sqlite3_close(db); }
    }
    static string Cut(string s, int n) => s == null || s.Length <= n ? s : s[..n] + "…";

    public static object List() => Query("""
        select id, title, directory, time_updated, coalesce(time_busy,0) > coalesce(time_idle,0) and time_updated > (unixepoch() - 900) * 1000,
          (select json_extract(data,'$.text') from session_message m where m.session_id = s.id and m.type = 'user' order by seq limit 1),
          (select json_extract(data,'$.text') from session_part p where p.session_id = s.id and p.type = 'text' order by time_created desc limit 1)
        from session_v2 s where id like 'ses_freecode%' and time_archived is null and parent_id is null order by time_updated desc limit 40
        """).Select(r => new { id = r[0], kind = "freecode", agent = "freecode", title = Cut(r[1] is null or "New chat" ? r[5] ?? "New chat" : r[1], 120), workspace = Path.GetFileName(r[2]?.TrimEnd('/', '\\')), updated = r[3], state = r[4] == "1" ? "working" : "done", last = Cut(r[6], 280) }).ToArray();

    public static object Read(string id) => new
    {
        entries = Query("""
            select type, text from (
              select seq, 0 ord, 'user' type, json_extract(data,'$.text') text from session_message where session_id = ?1 and type = 'user'
              union all select m.seq, p.ordinal, 'assistant', json_extract(p.data,'$.text') from session_part p join session_message m on m.id = p.message_id where p.session_id = ?1 and p.type = 'text'
              order by seq desc, ord desc limit 60) where text <> ''
            """, id).AsEnumerable().Reverse().Select(r => new { role = r[0], text = r[1] }).ToArray()
    };
}
