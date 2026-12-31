using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Driftdesk;

/// Files the page may load through https://file.example/<n>. Only paths registered here are served.
static class Files
{
    static readonly List<string> paths = new(); static readonly Dictionary<string, int> index = new(StringComparer.OrdinalIgnoreCase);
    public static string Url(string path)
    {
        if (path == null) return null;
        lock (paths) { if (!index.TryGetValue(path, out int i)) { i = paths.Count; paths.Add(path); index[path] = i; } return "https://file.example/" + i; }
    }
    public static string Path(string url) { lock (paths) return int.TryParse(url.Split('/')[^1], out int i) && i < paths.Count ? paths[i] : null; }
}

class Wallpapers
{
    readonly Func<JsonElement> cfg; readonly string ownFolder;
    public Wallpapers(Func<JsonElement> cfg, string ownFolder) { this.cfg = cfg; this.ownFolder = ownFolder; }
    string Opt(string k) { var c = cfg(); return c.ValueKind == JsonValueKind.Object && c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() != "" ? v.GetString() : null; }

    static IEnumerable<string> SteamLibraries()
    {
        var steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ?? @"C:\Program Files (x86)\Steam";
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        return File.Exists(vdf) ? Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"").Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).Where(Directory.Exists) : [];
    }
    static Process Running() => Process.GetProcessesByName("wallpaper64").Concat(Process.GetProcessesByName("wallpaper32")).FirstOrDefault();
    public string Exe()
    {
        if (Opt("enginePath") is string p && File.Exists(p)) return p;
        try { if (Running()?.MainModule?.FileName is string r) return r; } catch (System.ComponentModel.Win32Exception) { }
        return SteamLibraries().Select(l => Path.Combine(l, @"steamapps\common\wallpaper_engine\wallpaper64.exe")).FirstOrDefault(File.Exists);
    }

    public object List()
    {
        var items = new List<object>();
        if (Exe() != null)
            foreach (var root in SteamLibraries().SelectMany(l => new[] { @"steamapps\workshop\content\431960", @"steamapps\common\wallpaper_engine\projects\myprojects", @"steamapps\common\wallpaper_engine\projects\defaultprojects" }.Select(s => Path.Combine(l, s))).Where(Directory.Exists))
                foreach (var dir in Directory.GetDirectories(root))
                {
                    var pj = Path.Combine(dir, "project.json");
                    if (!File.Exists(pj)) continue;
                    try
                    {
                        var j = JsonDocument.Parse(File.ReadAllText(pj)).RootElement;
                        var prev = j.TryGetProperty("preview", out var pv) ? Path.Combine(dir, pv.GetString()) : null;
                        items.Add(new { kind = "engine", path = pj, title = j.TryGetProperty("title", out var t) ? t.GetString() : Path.GetFileName(dir), type = j.TryGetProperty("type", out var y) ? y.GetString().ToLower() : "", thumb = File.Exists(prev) ? Files.Url(prev) : null });
                    }
                    catch (Exception e) when (e is JsonException or IOException or InvalidOperationException) { Log.Write($"wallpaper {pj}: {e.Message}"); }
                }
        foreach (var dir in new[] { ownFolder, Opt("folder"), @"C:\Windows\Web\Wallpaper", @"C:\Windows\Web\4K" }.Where(d => d != null && Directory.Exists(d)))
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => Regex.IsMatch(f, @"\.(jpe?g|png|bmp)$", RegexOptions.IgnoreCase)).Take(200))
                items.Add(new { kind = "image", path = f, title = Path.GetFileNameWithoutExtension(f), type = "image", thumb = Files.Url(f) });
        return new { engine = Exe() != null, engineRunning = Running() != null, current = Current(), items };
    }

    public async Task Set(string kind, string path, int monitor)
    {
        if (!File.Exists(path)) throw new Exception("That wallpaper file is gone: " + path);
        if (kind == "engine")
        {
            var exe = Exe() ?? throw new Exception("Wallpaper Engine is not installed.");
            if (Running() == null)
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                for (int i = 0; i < 20 && Running() == null; i++) await Task.Delay(500);
                await Task.Delay(3000);
            }
            Process.Start(exe, new[] { "-control", "openWallpaper", "-file", path, "-monitor", monitor.ToString() });
        }
        else
        {
            if (Running() != null) Process.Start(Exe(), new[] { "-control", "closeWallpaper", "-monitor", monitor.ToString() }); // otherwise it keeps covering the picture
            Native.SystemParametersInfoW(0x14, 0, new StringBuilder(path), 3);
        }
    }

    public void Control(string act)
    {
        if (act is not ("pause" or "play" or "stop" or "mute" or "unmute" or "nextWallpaper")) throw new Exception("Unknown Wallpaper Engine action " + act);
        if (Running() == null) throw new Exception("Wallpaper Engine is not running.");
        Process.Start(Exe(), new[] { "-control", act });
    }

    static JsonElement ReadShared(string file) { using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return JsonDocument.Parse(f).RootElement; }

    /// Image that best represents what is on screen now.
    public string Current()
    {
        if (Running() != null)
            try
            {
                var j = ReadShared(Path.Combine(Path.GetDirectoryName(Exe()), "config.json"));
                foreach (var user in j.EnumerateObject())
                    if (user.Value.ValueKind == JsonValueKind.Object && user.Value.TryGetProperty("general", out var g) && g.ValueKind == JsonValueKind.Object && g.TryGetProperty("wallpaperconfig", out var w) && w.TryGetProperty("selectedwallpapers", out var s))
                        foreach (var m in s.EnumerateObject())
                        {
                            var dir = Path.GetDirectoryName(m.Value.GetProperty("file").GetString());
                            var prev = Directory.EnumerateFiles(dir, "preview.*").FirstOrDefault();
                            if (prev != null) return prev;
                        }
            }
            catch (Exception e) when (e is JsonException or IOException or KeyNotFoundException or InvalidOperationException) { Log.Write("wallpaper engine config: " + e.Message); }
        var sb = new StringBuilder(1024); Native.SystemParametersInfoW(0x73, 1024, sb, 0);
        return File.Exists(sb.ToString()) ? sb.ToString() : null;
    }

    /// The most vivid common hue in a picture, as "h s l".
    public static double[] Accent(string file)
    {
        using var img = Image.FromFile(file); using var b = new Bitmap(img, 72, 48);
        var w = new double[24]; var hue = new double[24]; var sat = new double[24]; double light = 0;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                var c = b.GetPixel(x, y); double s = c.GetSaturation(), l = c.GetBrightness();
                light += l / (72 * 48); double k = s * (1 - Math.Abs(2 * l - 1)); // chroma
                int i = (int)(c.GetHue() / 15) % 24; w[i] += k * k; hue[i] += c.GetHue() * k * k; sat[i] += s * k * k;
            }
        int m = Array.IndexOf(w, w.Max());
        return w[m] < 0.5 ? new[] { 0.0, 0, 82 } : new[] { hue[m] / w[m], Math.Clamp(sat[m] / w[m] * 100, 55, 95), light > 0.35 ? 76 : 64 }; // paler on bright pictures so text stays readable
    }
}

class Rainmeter
{
    static string Exe() => new[] { Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Rainmeter", "", null) as string, Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Rainmeter", "", null) as string, @"C:\Program Files\Rainmeter" }
        .Where(d => d != null).Select(d => Path.Combine(d, "Rainmeter.exe")).FirstOrDefault(File.Exists);
    static string Ini() => new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Rainmeter\Rainmeter.ini"), Exe() is string e ? Path.Combine(Path.GetDirectoryName(e), "Rainmeter.ini") : null }.FirstOrDefault(File.Exists);

    /// Section name -> active, plus the skin folder, from Rainmeter.ini.
    public static (HashSet<string> active, string skins) ParseIni(string text)
    {
        var on = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string sec = "", skins = null;
        foreach (var raw in text.Split('\n'))
        {
            var l = raw.Trim();
            if (l.StartsWith('[') && l.EndsWith(']')) sec = l[1..^1];
            else if (l.StartsWith("Active=", StringComparison.OrdinalIgnoreCase) && l[7..].Trim() is not ("0" or "")) on.Add(sec);
            else if (l.StartsWith("SkinPath=", StringComparison.OrdinalIgnoreCase)) skins = l[9..].Trim();
        }
        return (on, skins);
    }

    public static object List()
    {
        if (Exe() == null) return new { installed = false, skins = Array.Empty<object>() };
        var (active, dir) = ParseIni(Ini() is string f ? File.ReadAllText(f) : "");
        dir ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Rainmeter\Skins");
        var skins = !Directory.Exists(dir) ? [] : Directory.EnumerateFiles(dir, "*.ini", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(dir, p)).Where(p => p.Contains('\\') && !p.Contains("@Resources", StringComparison.OrdinalIgnoreCase) && !p.StartsWith("@"))
            .Select(p => new { config = Path.GetDirectoryName(p), file = Path.GetFileName(p), active = active.Contains(Path.GetDirectoryName(p)) }).ToArray();
        return new { installed = true, running = Process.GetProcessesByName("Rainmeter").Length > 0, skins };
    }

    public static async Task Bang(string bang, string config, string file)
    {
        if (bang is not ("!ToggleConfig" or "!ActivateConfig" or "!DeactivateConfig" or "!Refresh" or "!Manage")) throw new Exception("Unsupported Rainmeter bang " + bang);
        var exe = Exe() ?? throw new Exception("Rainmeter is not installed.");
        if (Process.GetProcessesByName("Rainmeter").Length == 0) { Process.Start(exe); await Task.Delay(2000); } // bangs are ignored unless it is running
        Process.Start(exe, new[] { bang, config, file }.Where(a => !string.IsNullOrEmpty(a)));
    }
}

/// Talks to Orca only through its own command line, always as JSON.
class Orca
{
    public static string Exe() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\orca\resources\bin"))
        .Where(d => d.Trim() != "").Select(d => Path.Combine(d.Trim(), "orca.exe")).FirstOrDefault(File.Exists);
    static async Task<JsonElement> Run(params string[] args)
    {
        var exe = Exe() ?? throw new Exception("Orca is not installed.");
        var j = JsonDocument.Parse(await Proc.Run(exe, args.Append("--json"))).RootElement;
        if (j.TryGetProperty("ok", out var ok) && !ok.GetBoolean()) throw new Exception(j.TryGetProperty("error", out var e) ? (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m) ? m.GetString() : e.ToString()) : "Orca refused the command");
        return j.TryGetProperty("result", out var r) ? r : j;
    }
    static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : null;
    static string Cut(string s, int n) => s == null || s.Length <= n ? s : s[..n] + "…";

    public async Task<object> List()
    {
        var r = await Run("agent", "list");
        return r.GetProperty("agents").EnumerateArray().Select(a => new
        {
            id = S(a, "orcaSessionId"), kind = S(a, "kind"), agent = S(a, "agent"), state = S(a, "state"), title = Cut(S(a, "title"), 120),
            workspace = S(a, "workspace"), repo = S(a, "repo"), last = Cut(S(a, "lastAssistantMessage"), 280), updated = S(a, "updatedAt")
        }).ToArray();
    }
    public async Task<object> Read(string id) => await Run("agent", "read", id, "--limit", "30");
    public async Task<object> Send(string id, string text, bool now) => await Run(now ? ["agent", "send", id, text, "--now"] : ["agent", "send", id, text]);
    public async Task<object> Targets()
    {
        var a = Run("agent", "installed"); var w = Run("worktree", "ps");
        return new
        {
            agents = (await a).GetProperty("agents").EnumerateArray().Select(x => new { id = S(x, "id"), name = S(x, "name"), isDefault = x.TryGetProperty("default", out var d) && d.GetBoolean() }),
            worktrees = (await w).GetProperty("worktrees").EnumerateArray().Select(x => new { id = S(x, "worktreeId"), kind = S(x, "workspaceKind"), name = S(x, "displayName"), repo = S(x, "repo") })
        };
    }
    public async Task<object> Launch(string agent, string worktree, string prompt)
    {
        var sel = worktree.Contains("::") ? "id:" + worktree : worktree;
        return await Run("agent", "launch", "--agent", agent, "--worktree", sel, "--prompt", prompt);
    }
    public static void Show()
    {
        if (!Native.Raise("Orca")) Process.Start(new ProcessStartInfo(Exe() ?? throw new Exception("Orca is not installed."), "open") { CreateNoWindow = true });
    }
}

/// Everything in the Start menu, including Store apps.
class Apps
{
    List<(string id, string name)> apps;
    readonly Dictionary<string, string> icons = new();
    readonly SemaphoreSlim one = new(1); // shell objects are shared between threads, so ask for one icon at a time
    static Task<T> Sta<T>(Func<T> f)
    {
        var t = new TaskCompletionSource<T>();
        var th = new Thread(() => { try { t.SetResult(f()); } catch (Exception e) { t.SetException(e); } }) { IsBackground = true };
        th.SetApartmentState(ApartmentState.STA); th.Start(); return t.Task;
    }
    public async Task<object> List()
    {
        apps = await Sta(() =>
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var o = new List<(string, string)>();
            foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items()) o.Add(((string)i.Path, (string)i.Name));
            return o;
        });
        apps.AddRange(ShelfFiles().Where(f => !apps.Any(a => string.Equals(a.name, f.name, StringComparison.OrdinalIgnoreCase))).ToArray());
        return apps.Where(a => !Regex.IsMatch(a.name, @"uninstall|readme|release notes|website", RegexOptions.IgnoreCase) && !a.id.StartsWith("http")).OrderBy(a => a.name).Select(a => new { a.id, a.name });
    }
    /// Shortcuts moved off the Windows desktop. Kept as files, so they can go back.
    static string ShelfDir => Path.Combine(Program.Root, "desktop-shortcuts");
    static IEnumerable<(string id, string name)> ShelfFiles() => !Directory.Exists(ShelfDir) ? [] : Directory.EnumerateFiles(ShelfDir, "*", SearchOption.AllDirectories)
        .Where(f => Path.GetExtension(f).ToLower() is ".lnk" or ".url").Select(f => (f, Path.GetFileNameWithoutExtension(f))).OrderBy(f => f.Item2, StringComparer.OrdinalIgnoreCase);
    public static object Shelf() => ShelfFiles().Select(f => new { f.id, f.name }).ToArray();
    static string Target(string id) => id.StartsWith(ShelfDir, StringComparison.OrdinalIgnoreCase) ? id : "shell:AppsFolder\\" + id;
    async Task<(string id, string name)> Find(string id)
    {
        if (apps == null) await List();
        // Dock entries may give a plain name such as "Spotify".
        var hit = apps.Concat(ShelfFiles()).FirstOrDefault(a => a.id == id); if (hit.id == null) hit = apps.FirstOrDefault(a => string.Equals(a.name, id, StringComparison.OrdinalIgnoreCase));
        return hit.id != null ? hit : throw new Exception("App not found: " + id);
    }
    public async Task<string> Icon(string id) { await one.WaitAsync(); try { return await LoadIcon(id); } finally { one.Release(); } }
    async Task<string> LoadIcon(string id)
    {
        var a = await Find(id);
        if (!icons.TryGetValue(a.id, out var url)) { var png = await Sta(() => Native.IconPng(File.Exists(a.id) ? a.id : Target(a.id), 64)); icons[a.id] = url = png == null ? null : "data:image/png;base64," + Convert.ToBase64String(png); }
        return url;
    }
    /// raise: show the window of an app that is already open instead of starting it again, which leaves Discord's window where it was.
    public async Task Launch(string id, bool raise = false)
    {
        var a = await Find(id);
        if (raise)
        {
            var exe = await Sta(() => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); return (string)(sh.NameSpace("shell:AppsFolder").ParseName(a.id)?.ExtendedProperty("System.Link.TargetParsingPath") as string); });
            if (exe?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true && Native.Raise(Path.GetFileNameWithoutExtension(exe))) return;
        }
        Process.Start("explorer.exe", new[] { Target(a.id) });
    }
}
