using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static Driftdesk.Native;
namespace Driftdesk;

/// The see-through window that sits on the wallpaper, below every app. The page in ui/ draws everything on it.
class Desktop : Form
{
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string P(string rel) => Path.Combine(Program.Root, rel);

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };
    readonly Dictionary<string, Func<JsonElement, Task<object>>> cmds = new();
    readonly Stats stats = new(); readonly Media media = new(); readonly Audio audio = new(); readonly Orca orca = new(); readonly Apps apps = new();
    readonly Wallpapers walls; readonly Strip strip;
    readonly NotifyIcon tray = new() { Text = "Driftdesk", Visible = true };
    readonly List<System.Windows.Forms.Timer> timers = new();
    readonly List<FileSystemWatcher> watchers = new();
    JsonElement config; string configText;
    Rectangle[] hits = []; bool modal, peek, through, paused, ready, closing;
    readonly Perf perf = new(); Browsers browsers; Backdrop backdrop; readonly List<Bar> bars = new(); IntPtr front; RightDrag drag; CoreWebView2Environment env;
    string wallpaper; int quiet; IntPtr before;

    public Desktop()
    {
        LoadConfig();
        walls = new(() => Section("wallpaper"), P("wallpapers"));
        strip = new(() => Target(), () => Section("strip"), P(@"data\strip-restore.json"));
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Text = "Driftdesk";
        Bounds = Area();
        Controls.Add(web);
        RegisterCommands();
        SetupTray();
    }

    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= WS_EX_TOOLWINDOW; return p; } }

    // ---- config
    void LoadConfig()
    {
        var file = P("config.json");
        if (!File.Exists(file)) File.Copy(P("config.default.json"), file);
        try { configText = File.ReadAllText(file); config = JsonDocument.Parse(configText).RootElement; }
        catch (JsonException e)
        {
            Log.Write("config.json is not valid JSON, keeping the last good one: " + e.Message);
            if (config.ValueKind == JsonValueKind.Undefined) { configText = File.ReadAllText(P("config.default.json")); config = JsonDocument.Parse(configText).RootElement; }
        }
    }
    void SaveConfig(JsonElement c)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty("widgets", out var w) || w.ValueKind != JsonValueKind.Array) throw new Exception("Refusing to save a config without a widgets list");
        var text = JsonSerializer.Serialize(c, new JsonSerializerOptions(Json) { WriteIndented = true });
        File.WriteAllText(P("config.json.tmp"), text);
        File.Copy(P("config.json"), P(@"data\config.bak.json"), true);
        File.Move(P("config.json.tmp"), P("config.json"), true);
        configText = text; config = c.Clone();
    }
    JsonElement Section(string k) => config.TryGetProperty(k, out var v) ? v : default;
    string Str(string sec, string key, string or) => Section(sec) is { ValueKind: JsonValueKind.Object } s && s.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : or;
    double Num(string sec, string key, double or) => Section(sec) is { ValueKind: JsonValueKind.Object } s && s.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : or;
    Screen Target() => Screen.AllScreens.FirstOrDefault(s => s.DeviceName == Str("display", "monitor", "")) ?? Screen.PrimaryScreen;
    static Rectangle Area() => Screen.AllScreens.Select(s => s.Bounds).Aggregate(Rectangle.Union);

    // ---- window
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // Owned by the desktop, so Win+D does not hide it.
        SetLong(Handle, GWLP_HWNDPARENT, FindWindowW("Progman", null));
        MakeTransparent(Handle);
        Sink();
        Hotkeys(true);
        try
        {
            env = await CoreWebView2Environment.CreateAsync(null, P(@"data\webview"));
            await web.EnsureCoreWebView2Async(env);
            browsers = new(this, P(@"data\browser"), Post);
            await Bars();
        }
        catch (Exception x) { Log.Write("webview: " + x); MessageBox.Show("Driftdesk could not start WebView2:\n" + x.Message); Quit(); return; }
        var c = web.CoreWebView2;
        c.Settings.IsStatusBarEnabled = c.Settings.IsZoomControlEnabled = c.Settings.AreBrowserAcceleratorKeysEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsPasswordAutosaveEnabled = c.Settings.IsGeneralAutofillEnabled = false;
        c.SetVirtualHostNameToFolderMapping("drift.example", P("ui"), CoreWebView2HostResourceAccessKind.Deny);
        c.AddWebResourceRequestedFilter("https://file.example/*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += (_, a) =>
        {
            var f = Files.Path(a.Request.Uri);
            if (f == null || !File.Exists(f)) { a.Response = env.CreateWebResourceResponse(null, 404, "Not found", ""); return; }
            var type = Path.GetExtension(f).ToLower() switch { ".gif" => "image/gif", ".png" => "image/png", ".bmp" => "image/bmp", ".webp" => "image/webp", ".ico" => "image/x-icon", _ => "image/jpeg" };
            a.Response = env.CreateWebResourceResponse(File.Open(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), 200, "OK", "Content-Type: " + type + "\nCache-Control: max-age=3600");
        };
        // The page can run local actions, so it must never become a remote page.
        c.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith("https://drift.example/")) a.Cancel = true; };
        c.NewWindowRequested += (_, a) => { a.Handled = true; if (a.Uri.StartsWith("https://")) Process.Start(new ProcessStartInfo(a.Uri) { UseShellExecute = true }); };
        c.PermissionRequested += (_, a) => a.State = CoreWebView2PermissionState.Deny;
        c.WebMessageReceived += OnPage;
        c.ProcessFailed += (_, a) => { Log.Write("webview process failed: " + a.ProcessFailedKind); if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); };
        c.Navigate("https://drift.example/index.html");
        try { await media.Init(); } catch (Exception x) { Log.Write("media controls: " + x.Message); }
        drag = new(Handle, (phase, x, y) => { if (!closing) BeginInvoke(() => Post("drag", new { phase, x = x * 96.0 / DeviceDpi, y = y * 96.0 / DeviceDpi })); }); drag.Set(true);
        StartTimers(); Watch(); _ = PipeLoop();
        strip.Changed += () => Post("strip", strip.State());
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => BeginInvoke(Fit);
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => BeginInvoke(PostScreen); // the taskbar moved
    }

    /// One bar for each monitor, also after one is plugged in or taken away.
    async Task Bars()
    {
        var all = Screen.AllScreens.Select(s => s.DeviceName).ToArray();
        foreach (var b in bars.Where(b => !all.Contains(b.Monitor)).ToArray()) { bars.Remove(b); b.Close(); }
        foreach (var b in bars) b.Reserve();
        foreach (var name in all.Where(n => bars.All(b => b.Monitor != n)))
        {
            var b = new Bar(name); bars.Add(b);
            b.Activated += (_, _) => BeginInvoke(() => SetForegroundWindow(front)); // the browser inside takes the focus on a click: give it back
            try { await b.Open(env, P("ui"), OnPage); } catch (Exception e) { Log.Write("bar: " + e.Message); bars.Remove(b); b.Close(); }
        }
    }
    void Fit() { _ = Bars(); bool moved = Bounds != Area(); Bounds = Area(); Sink(); PostScreen(); if (moved && backdrop != null) { CloseScene(); _ = Scene(); } }

    // ---- moving wallpapers, drawn behind the icons
    void CloseScene() { backdrop?.Close(); backdrop?.Dispose(); backdrop = null; }
    async Task Scene()
    {
        bool on = Section("scene") is { ValueKind: JsonValueKind.Object } s && s.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.String && k.GetString() != "";
        if (!on) { CloseScene(); return; }
        if (backdrop == null)
        {
            var b = backdrop = new Backdrop();
            try { await b.Open(env, P("ui"), Area()); }
            catch (Exception e) { Log.Write("moving wallpaper: " + e.Message); if (backdrop == b) CloseScene(); return; }
        }
        TellScene();
    }
    static readonly string[] Modes = ["Full", "Balanced", "Light", "Minimal"]; // what each one runs is in ui/quality.js
    string Quality => Section("quality") is { ValueKind: JsonValueKind.String } q ? q.GetString() : Modes[0];
    bool hearing, watching = true; // a widget on the page uses the sound; Orca's list is on show
    void TellScene() => backdrop?.Tell(JsonSerializer.Serialize(new { scene = Section("scene"), paused = paused || peek, quality = Quality }, Json)); // while raised, the page draws it instead
    void Sink() => SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x46 && !peek && IsHandleCreated) // WM_WINDOWPOSCHANGING: stay below every app, even when clicked
        {
            var p = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
            p.after = HWND_BOTTOM; p.flags &= ~SWP_NOZORDER; Marshal.StructureToPtr(p, m.LParam, false);
        }
        if (m.Msg == 0x312) Hotkey((int)m.WParam);
        base.WndProc(ref m);
    }

    void Peek(bool on)
    {
        if (on == peek) return;
        peek = on;
        if (on) { before = GetForegroundWindow(); if (bars.Any(b => b.Handle == before)) before = front;
            // Straight after start Windows ignores TOPMOST until the window has been through NOTOPMOST once.
            foreach (var z in new[] { HWND_NOTOPMOST, HWND_TOPMOST }) SetWindowPos(Handle, z, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            Through(false); Activate(); web.Focus(); }
        else { SetWindowPos(Handle, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); Sink(); if (IsWindow(before) && GetForegroundWindow() == Handle) SetForegroundWindow(before); }
        ShowBars(); if (on) foreach (var b in bars) b.Raise(); Post("peek", on); TellScene(); if (on && !watching) _ = PollOrca();
    }

    void Through(bool on)
    {
        if (on == through) return;
        through = on; var ex = GetLong(Handle, GWL_EXSTYLE);
        SetLong(Handle, GWL_EXSTYLE, on ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT);
    }

    /// Clicks reach the page over a widget and the normal desktop everywhere else.
    void UpdateClickThrough()
    {
        var f = GetForegroundWindow(); if (f != 0 && bars.All(b => b.Handle != f)) front = f;
        if (peek || modal) { Through(false); return; }
        if (GetAsyncKeyState(1) < 0) return; // do not switch in the middle of a drag
        GetCursorPos(out var c); var p = new Point(c.X - Left, c.Y - Top);
        Through(!hits.Any(h => h.Contains(p)));
    }

    bool Covered()
    {
        var f = GetForegroundWindow();
        if (f == 0 || f == Handle || peek || Class(f) is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        var r = Frame(f); var b = Target().WorkingArea;
        return r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
    }
    bool Fullscreen() { var f = GetForegroundWindow(); var r = Frame(f); var b = Target().Bounds; return Covered() && !IsZoomed(f) && r.B >= b.Bottom; }

    /// A bar stays above every app. Over a full-screen one on its monitor it lets clicks through to the game or video, or hides if that is switched off.
    void ShowBars() { var f = Front().ToArray(); bool over = Section("barOverGames").ValueKind != JsonValueKind.False; foreach (var b in bars) { bool full = !peek && Bar.Full(f, b.Here.WorkingArea, b.Here.Bounds); b.Keep(over || !full, full); } }
    /// Some borderless games (Rocket League) start beside the taskbar and the bar. In the monitor's corner Windows sees a full-screen game and hides the taskbar.
    void Straighten()
    {
        var f = GetForegroundWindow();
        if (f == 0 || ((long)GetLong(f, GWL_STYLE) & 0xC00000) != 0 || !GetWindowRect(f, out var w)) return; // 0xC00000: it has a title bar
        var r = Rectangle.FromLTRB(w.L, w.T, w.R, w.B); var s = Screen.AllScreens.FirstOrDefault(s => Bar.Slid(r, s.WorkingArea, s.Bounds));
        if (s != null) SetWindowPos(f, 0, s.Bounds.X, s.Bounds.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }
    IEnumerable<Rectangle> Front()
    {
        var l = new List<Rectangle>();
        EnumWindows((h, _) =>
        {
            if (Class(h) is "Progman" or "WorkerW") return false; // the desktop: nothing below it matters
            if (h == Handle || bars.Any(b => b.Handle == h) || !IsWindowVisible(h) || IsIconic(h) || ((long)GetLong(h, GWL_EXSTYLE) & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW)) != 0 || Cloaked(h)) return true;
            var r = Frame(h); l.Add(Rectangle.FromLTRB(r.L, r.T, r.R, r.B)); return true;
        }, 0);
        return l;
    }

    // ---- hotkeys, all Ctrl+Alt
    static readonly (string name, uint mod, Keys key, string act)[] Keymap =
    {
        ("Ctrl+Alt+F", 3, Keys.F, "launcher"), ("Ctrl+Alt+E", 3, Keys.E, "edit"), ("Ctrl+Alt+A", 3, Keys.A, "agents"), ("Ctrl+Alt+D", 3, Keys.D, "peek"),
        ("Ctrl+Alt+S", 3, Keys.S, "strip:toggle"), ("Ctrl+Alt+Left", 3, Keys.Left, "strip:left"), ("Ctrl+Alt+Right", 3, Keys.Right, "strip:right"),
        ("Ctrl+Alt+Shift+Left", 7, Keys.Left, "strip:moveLeft"), ("Ctrl+Alt+Shift+Right", 7, Keys.Right, "strip:moveRight"),
        ("Ctrl+Alt+Up", 3, Keys.Up, "strip:stack"), ("Ctrl+Alt+Down", 3, Keys.Down, "strip:unstack"), ("Ctrl+Alt+W", 3, Keys.W, "strip:width"),
        ("Ctrl+Alt+Home", 3, Keys.Home, "pan:home"), ("Ctrl+Alt+G", 3, Keys.G, "games"),
    };
    void Hotkeys(bool on)
    {
        for (int i = 0; i < Keymap.Length; i++)
            if (!on) UnregisterHotKey(Handle, i);
            else if (!RegisterHotKey(Handle, i, Keymap[i].mod, (uint)Keymap[i].key)) Log.Write("hotkey already taken by another app: " + Keymap[i].name);
    }
    void Hotkey(int i)
    {
        var a = Keymap[i].act;
        // With scrolling windows off, the same arrow keys move around the infinite desktop.
        if (a is "strip:left" or "strip:right" or "strip:stack" or "strip:unstack" && !strip.On) Post("pan", a[6..] switch { "stack" => "up", "unstack" => "down", var d => d });
        else if (a == "pan:home") Post("pan", "home");
        else if (a.StartsWith("strip:")) strip.Cmd(a[6..]);
        else if (a == "peek") Peek(!peek);
        else { Peek(true); Post("open", a); }
    }

    // ---- talking to the page
    void Post(string type, object data)
    {
        if (closing) return;
        var m = JsonSerializer.Serialize(new { type, data }, Json); foreach (var b in bars) b.Tell(type, m);
        if (ready && !(paused && type is "stats" or "media")) web.CoreWebView2.PostWebMessageAsJson(m); // these two run on for the bar alone
    }
    void PostScreen()
    {
        var s = Target(); var k = DeviceDpi / 96.0;
        double[] R(Rectangle r) => [(r.X - Left) / k, (r.Y - Top) / k, r.Width / k, r.Height / k];
        Post("screen", new { main = R(s.WorkingArea), all = Screen.AllScreens.Select(x => R(x.Bounds)) });
    }

    async void OnPage(object page, CoreWebView2WebMessageReceivedEventArgs a)
    {
        if (!a.Source.StartsWith("https://drift.example/")) return;
        var m = JsonDocument.Parse(a.WebMessageAsJson).RootElement; var id = m.GetProperty("id").GetInt64();
        var reply = await Exec(m);
        if (!closing) ((CoreWebView2)page).PostWebMessageAsJson($"{{\"type\":\"reply\",\"id\":{id},\"data\":{reply}}}");
    }

    async Task<string> Exec(JsonElement m)
    {
        var name = m.TryGetProperty("cmd", out var c) ? c.GetString() : "";
        try
        {
            if (!cmds.TryGetValue(name, out var f)) throw new Exception($"Unknown command '{name}'. Try 'help'.");
            return JsonSerializer.Serialize(new { ok = true, result = await f(m.TryGetProperty("args", out var a) ? a : default) }, Json);
        }
        catch (Exception e) { Log.Write($"{name}: {e.Message}"); return JsonSerializer.Serialize(new { ok = false, error = e.Message }, Json); }
    }

    /// Lets scripts and agents on this account send the same commands: Driftdesk.exe --send '{"cmd":"help"}'
    async Task PipeLoop()
    {
        while (!closing)
            try
            {
                using var p = new NamedPipeServerStream(Program.Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await p.WaitForConnectionAsync();
                using var r = new StreamReader(p, leaveOpen: true); using var w = new StreamWriter(p, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
                var line = await r.ReadLineAsync();
                string reply;
                try { reply = await Exec(JsonDocument.Parse(line ?? "{}").RootElement); }
                catch (JsonException e) { reply = JsonSerializer.Serialize(new { ok = false, error = "Not valid JSON: " + e.Message }, Json); }
                await w.WriteLineAsync(reply); p.WaitForPipeDrain();
            }
            catch (IOException e) { Log.Write("pipe: " + e.Message); await Task.Delay(200); }
    }

    static string A(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double D(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    static bool B(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;

    void On(string name, Func<JsonElement, Task<object>> f) => cmds[name] = f;
    void On(string name, Func<JsonElement, object> f) => cmds[name] = a => Task.FromResult(f(a));
    void Do(string name, Action<JsonElement> f) => cmds[name] = a => { f(a); return Task.FromResult<object>(true); };

    void RegisterCommands()
    {
        On("help", _ => cmds.Keys.Order().ToArray());
        Do("ui.ready", a => { ready = true; PostScreen(); wallpaper = null; _ = Scene(); Post("strip", strip.State()); Post("paused", paused); _ = Weather(); _ = PollOrca(); });
        Do("ui.hits", a => { var k = DeviceDpi / 96.0; modal = B(a, "modal"); hits = a.GetProperty("rects").EnumerateArray().Select(r => { var v = r.EnumerateArray().Select(n => n.GetDouble() * k).ToArray(); return new Rectangle((int)v[0], (int)v[1], (int)v[2], (int)v[3]); }).ToArray(); });
        Do("ui.peek", a => Peek(A(a, "state") switch { "on" => true, "off" => false, _ => !peek }));
        Do("ui.open", a => { Peek(true); Post("open", A(a, "panel")); });
        Do("ui.toggle", a => { Peek(true); Post("toggle", A(a, "panel")); });
        Do("ui.pan", a => Post("pan", A(a, "dir")));
        Do("ui.running", a => { hearing = B(a, "audio"); watching = B(a, "orca"); audio.Ensure(hearing && !paused); browsers.Keep(a.GetProperty("browsers").EnumerateArray().Select(b => b.GetString()).ToHashSet()); });
        Do("quality", a => { var q = A(a, "mode"); if (!Modes.Contains(q)) throw new Exception("Quality is one of " + string.Join(", ", Modes)); Post("quality", q); });
        Do("ui.reload", _ => Reload());
        Do("ui.log", a => Log.Write("page: " + A(a, "text")));
        On("ui.shot", async a =>
        {
            var path = Path.GetFullPath(A(a, "path") ?? P(@"data\shot.png"));
            using var ms = new MemoryStream(); await (B(a, "scene") ? backdrop?.View ?? throw new Exception("No moving wallpaper is on.") : web).CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
            File.WriteAllBytes(path, ms.ToArray()); return path;
        });
        // Any script can feed any widget that listens for push:<channel>.
        Do("push", a => Post("push:" + A(a, "channel"), a.GetProperty("data")));

        On("config.get", _ => config);
        Do("config.set", a => { var was = Section("weather").ToString(); SaveConfig(a.GetProperty("config")); foreach (var b in bars) b.Tell("config", JsonSerializer.Serialize(new { type = "config", data = config }, Json)); ShowBars(); if (Section("weather").ToString() != was) _ = Weather(); Fit(); _ = Scene(); browsers.Keep(Section("widgets").EnumerateArray().Select(w => A(w, "id")).ToHashSet()); });
        On("widgets.list", _ => Directory.GetFiles(P(@"ui\widgets"), "*.js").Select(Path.GetFileNameWithoutExtension).Order().ToArray());

        On("apps.list", async _ => await apps.List());
        On("apps.shelf", async _ => await Task.Run(Apps.Shelf));
        On("apps.icon", async a => await apps.Icon(A(a, "id")));
        On("apps.launch", async a => { await apps.Launch(A(a, "id"), B(a, "raise")); Peek(false); return true; });

        On("media.cmd", async a => { var r = await media.Cmd(A(a, "source") ?? Str("music", "source", "auto"), A(a, "act"), D(a, "pos")); _ = PollMedia(); return r; });
        On("media.lyrics", async a => await Web.Lyrics(A(a, "title"), A(a, "artist"), A(a, "album")));
        On("weather.find", async a => await Web.Towns(A(a, "name")));
        // Which optional apps are here, so the page can leave out what would not work.
        On("tools", _ => new { agents = Orca.Exe() != null || Freecode.Here, games = Games.Linked });
        On("volume", a => audio.Volume(a.ValueKind == JsonValueKind.Object && a.TryGetProperty("set", out var v) ? v.GetDouble() : null));

        On("wall.list", async _ => await Task.Run(walls.List));
        On("wall.set", async a => { await walls.Set(A(a, "kind"), A(a, "path"), (int)Num("wallpaper", "engineMonitor", 0)); return true; });
        Do("wall.control", a => walls.Control(A(a, "act")));

        On("rain.list", async _ => await Task.Run(Rainmeter.List));
        On("rain.bang", async a => { await Rainmeter.Bang(A(a, "bang"), A(a, "config"), A(a, "file")); return true; });

        On("orca.list", async _ => await orca.List());
        On("orca.read", async a => await orca.Read(A(a, "id")));
        On("orca.send", async a => await orca.Send(A(a, "id"), A(a, "text"), B(a, "now")));
        On("orca.targets", async _ => await orca.Targets());
        On("orca.launch", async a => { var r = await orca.Launch(A(a, "agent"), A(a, "worktree"), A(a, "prompt")); _ = PollOrca(); return r; });
        On("freecode.list", async _ => await Task.Run(Freecode.List));
        On("freecode.read", async a => await Task.Run(() => Freecode.Read(A(a, "id"))));
        Do("orca.show", _ => { Peek(false); Orca.Show(); });

        Do("strip", a => strip.Cmd(A(a, "act"), (int)D(a, "arg")));
        On("strip.state", _ => strip.State());
        // Runs the command saved in config.json for that widget, never text supplied by the caller.
        On("command.run", async a =>
        {
            var w = Section("widgets").EnumerateArray().FirstOrDefault(x => A(x, "id") == A(a, "id") && A(x, "type") == "command");
            var cmd = w.ValueKind == JsonValueKind.Object && w.TryGetProperty("opts", out var o) ? A(o, "command") : null;
            if (string.IsNullOrWhiteSpace(cmd)) throw new Exception("This widget has no command yet.");
            return await Proc.Run("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + cmd]);
        });
        On("perf.read", async a => await Task.Run(() => perf.Read(A(a, "sort"), A(a, "filter"), B(a, "group"), (int)D(a, "rows"))));
        Do("perf.kill", a => Perf.Kill((int)D(a, "pid"), A(a, "name")));
        On("mixer.list", async _ => await Task.Run(Mixer.List));
        On("mixer.set", async a => { double? v = a.TryGetProperty("volume", out var x) ? x.GetDouble() : null; bool? m = a.TryGetProperty("mute", out var y) ? y.GetBoolean() : null; await Task.Run(() => Mixer.Set(A(a, "app"), v, m)); return true; });
        On("mixer.device", async a => { await Task.Run(() => Mixer.Use(A(a, "id"))); return true; });
        On("bright.list", async _ => await Tools.Screens());
        On("bright.set", async a => { await Tools.Brightness((int)D(a, "num"), (int)D(a, "level")); return true; });
        On("updates.list", async _ => await Tools.Updates());
        On("updates.install", async a => await Tools.Upgrade(A(a, "id")));
        Do("disk.map", a => { Tools.DiskMap(A(a, "drive")); Peek(false); });
        On("sound.state", _ => Sound.State());
        Do("sound.set", a => Sound.Apply(Sound.Text(B(a, "on"), a.GetProperty("eq").EnumerateArray().Select(x => x.GetDouble()).ToArray(), D(a, "bass"), D(a, "treble"), D(a, "wide"), D(a, "preamp"), A(a, "impulse"))));
        On("browser.place", async a => { var k = DeviceDpi / 96.0; await browsers.Place(A(a, "id"), A(a, "url"), new Rectangle((int)(D(a, "x") * k), (int)(D(a, "y") * k), (int)(D(a, "w") * k), (int)(D(a, "h") * k)), B(a, "visible")); return true; });
        Do("browser.go", a => browsers.Go(A(a, "id"), A(a, "act"), A(a, "url")));
        // Pictures come back as addresses the page may load.
        On("games", async a =>
        {
            var cmd = A(a, "act"); var r = await Games.Ask(new { cmd, id = A(a, "id"), field = A(a, "field"), value = A(a, "value"), path = A(a, "path") }, B(a, "launch"));
            if (cmd is "start" or "show") Peek(false);
            if (cmd is not ("list" or "get")) return r;
            var n = JsonNode.Parse(r.GetRawText());
            void Map(JsonNode o, string k) { if (o[k]?.GetValue<string>() is string f && !f.StartsWith("http")) o[k] = Files.Url(f); }
            if (cmd == "get") Map(n, "background"); else foreach (var g in n["games"].AsArray()) Map(g, "cover");
            return n;
        });
        Do("lock", _ => LockWorkStation());
        Do("quit", _ => BeginInvoke(Quit));
    }

    // ---- live data
    void Every(int ms, Action f)
    {
        var t = new System.Windows.Forms.Timer { Interval = ms };
        t.Tick += (_, _) => { try { f(); } catch (Exception e) { Log.Write("timer: " + e.Message); } };
        t.Start(); timers.Add(t);
    }

    void StartTimers()
    {
        Every(40, UpdateClickThrough);
        Every(33, () =>
        {
            if (paused || !ready || !hearing) return;
            var b = audio.Read(); quiet = b.All(v => v == 0) ? quiet + 1 : 0;
            if (quiet < 3) Post("audio", b);
        });
        Every(1000, () =>
        {
            bool c = Screen.AllScreens.Length > 1 ? Fullscreen() : Covered(); // a maximised app still leaves the other monitor in view
            strip.Pause(Fullscreen());
            if (c != paused) { paused = c; Post("paused", c); TellScene(); drag.Set(!c); web.CoreWebView2.MemoryUsageTargetLevel = c ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; }
            Straighten(); ShowBars();
            if (!paused || bars.Any(b => b.Visible)) _ = PollMedia();
        });
        Every(2000, () => { if (!paused || bars.Any(b => b.Visible)) Post("stats", stats.Read()); audio.Ensure(hearing && !paused); });
        Every(4000, () => { if (!paused) PollWallpaper(); });
        Every(12000, () => { if ((!paused || bars.Any(b => b.Visible)) && (watching || peek)) _ = PollOrca(); });
        Every(15 * 60000, () => _ = Weather());
    }

    async Task PollMedia() { try { Post("media", await media.Read(Str("music", "source", "auto"))); } catch (Exception e) { Log.Write("media: " + e.Message); } }
    bool orcaBusy;
    async Task PollOrca()
    {
        if (orcaBusy) return; orcaBusy = true;
        try { Post("orca", new { agents = await orca.List() }); }
        catch (Exception e) { Post("orca", new { error = e.Message }); }
        finally { orcaBusy = false; }
    }
    async Task Weather()
    {
        var place = Str("weather", "place", ""); bool metric = B(Section("weather"), "metric");
        if (place == "") { Post("weather", new { error = "Choose your city in Controls" }); return; }
        try { Post("weather", new { place, metric, data = await Web.Weather(Num("weather", "lat", 0), Num("weather", "lon", 0), metric) }); }
        catch (Exception e) { Log.Write("weather: " + e.Message); Post("weather", new { place, error = "Weather is offline" }); }
    }
    void PollWallpaper()
    {
        var w = walls.Current();
        if (w == null || w == wallpaper) return;
        wallpaper = w;
        Post("wallpaper", new { url = Files.Url(w), accent = Wallpapers.Accent(w) });
    }

    void Reload() { ready = false; web.CoreWebView2.Reload(); foreach (var b in bars) b.Reload(); }

    /// Saving a file in ui/ or config.json by hand reloads the page.
    void Watch()
    {
        var debounce = new System.Windows.Forms.Timer { Interval = 400 };
        debounce.Tick += (_, _) =>
        {
            debounce.Stop();
            LoadConfig(); Reload();
        };
        void Kick(object s, FileSystemEventArgs e)
        {
            if (e.Name.EndsWith(".tmp")) return;
            BeginInvoke(() =>
            {
                try { if (e.Name == "config.json" && File.ReadAllText(P("config.json")) == configText) return; } catch (IOException) { }
                debounce.Stop(); debounce.Start();
            });
        }
        foreach (var (dir, filter, sub) in new[] { (P("ui"), "*.*", true), (Program.Root, "config.json", false) })
        {
            var w = new FileSystemWatcher(dir, filter) { IncludeSubdirectories = sub, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            w.Changed += Kick; w.Created += Kick; w.Renamed += Kick; w.EnableRaisingEvents = true; watchers.Add(w);
        }
    }

    // ---- tray and exit
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    void SetupTray()
    {
        tray.Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        var m = new ContextMenuStrip();
        m.Items.Add("Edit desktop", null, (_, _) => { Peek(true); Post("open", "edit"); });
        var quality = new ToolStripMenuItem("Quality"); m.Items.Add(quality);
        foreach (var q in Modes) quality.DropDownItems.Add(q, null, (_, _) => Post("quality", q));
        m.Opening += (_, _) => { foreach (ToolStripMenuItem i in quality.DropDownItems) i.Checked = i.Text == Quality; };
        m.Items.Add("Scrolling windows on/off", null, (_, _) => strip.Toggle());
        var auto = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) auto.Checked = k?.GetValue("Driftdesk") != null;
        auto.CheckedChanged += (_, _) => { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey); if (auto.Checked) k.SetValue("Driftdesk", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("Driftdesk", false); };
        m.Items.Add(auto);
        m.Items.Add("Open project folder", null, (_, _) => Process.Start("explorer.exe", new[] { Program.Root }));
        m.Items.Add("Quit", null, (_, _) => Quit());
        tray.ContextMenuStrip = m; tray.DoubleClick += (_, _) => Peek(!peek);
    }

    void Quit() { closing = true; Close(); }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        drag?.Set(false); strip.Disable(); CloseScene(); foreach (var b in bars) b.Close();
        foreach (var t in timers) t.Stop();
        stats.Dispose(); audio.Dispose(); tray.Visible = false;
        // Explorer restarting destroys the desktop window that owns this one: come back.
        if (!closing && e.CloseReason != CloseReason.WindowsShutDown) { Log.Write("window closed from outside, restarting"); Process.Start(Environment.ProcessPath, "--wait"); }
        closing = true;
        base.OnFormClosed(e);
    }
}
