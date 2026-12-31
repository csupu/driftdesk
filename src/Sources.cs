using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Windows.Media.Control;
namespace Driftdesk;

static class Log
{
    static readonly object gate = new();
    public static string File_;
    public static void Write(string s)
    {
        lock (gate)
            try
            {
                if (File.Exists(File_) && new FileInfo(File_).Length > 1_000_000) File.Move(File_, File_ + ".old", true);
                File.AppendAllText(File_, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}\n");
            }
            catch (IOException) { }
    }
}

/// CPU, RAM, disks, network from Windows; GPU from a long-running nvidia-smi.
class Stats : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct MEM { public int len, load; public ulong total, avail, tp, ap, tv, av, ax; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long i0, k0, u0, net0, netT;
    Process smi;
    volatile string gpuLine;
    public readonly string CpuName = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "")?.ToString().Trim();

    public Stats()
    {
        GetSystemTimes(out i0, out k0, out u0);
        try
        {
            smi = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total,power.draw --format=csv,noheader,nounits -l 2")
            { RedirectStandardOutput = true, CreateNoWindow = true });
            smi.OutputDataReceived += (_, e) => { if (e.Data != null) gpuLine = e.Data; };
            smi.BeginOutputReadLine();
        }
        catch (System.ComponentModel.Win32Exception) { Log.Write("nvidia-smi not found: no GPU stats"); }
    }

    public static object ParseGpu(string line)
    {
        var p = line?.Split(',').Select(s => s.Trim()).ToArray();
        if (p == null || p.Length < 6) return null;
        double N(string s) => double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
        return new { name = p[0].Replace("NVIDIA GeForce ", ""), load = N(p[1]), temp = Math.Round(N(p[2])), used = N(p[3]) / 1024, total = N(p[4]) / 1024, watts = N(p[5]) };
    }

    public object Read()
    {
        GetSystemTimes(out var i, out var k, out var u);
        double busy = (k - k0) + (u - u0), cpu = busy > 0 ? 100 * (1 - (i - i0) / busy) : 0; // kernel time includes idle
        (i0, k0, u0) = (i, k, u);
        var m = new MEM { len = Marshal.SizeOf<MEM>() }; GlobalMemoryStatusEx(ref m);
        const double G = 1 << 30;
        long now = Environment.TickCount64, rx = 0;
        foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                rx = Math.Max(rx, n.GetIPStatistics().BytesReceived);
        double down = netT == 0 ? 0 : Math.Max(0, (rx - net0) / ((now - netT) / 1000.0));
        (net0, netT) = (rx, now);
        return new
        {
            cpu, cpuName = CpuName, ram = m.load, ramUsed = (m.total - m.avail) / G, ramTotal = m.total / G,
            gpu = ParseGpu(gpuLine), down, uptime = now / 1000,
            disks = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new { name = d.Name[..2], label = d.VolumeLabel, used = (d.TotalSize - d.TotalFreeSpace) / G, total = d.TotalSize / G })
        };
    }
    public void Dispose() { try { smi?.Kill(); } catch (InvalidOperationException) { } }
}

/// Any player that reports to Windows' media controls: Spotify, browsers and so on.
class Media
{
    GlobalSystemMediaTransportControlsSessionManager mgr;
    string artKey, art;
    public async Task Init() => mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
    static string Name(string aumid) => Path.GetFileNameWithoutExtension(aumid.Split('!')[^1]);

    GlobalSystemMediaTransportControlsSession Pick(string prefer)
    {
        var all = mgr.GetSessions();
        bool Playing(GlobalSystemMediaTransportControlsSession s) => s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        if (!string.IsNullOrEmpty(prefer) && prefer != "auto")
            return all.FirstOrDefault(s => s.SourceAppUserModelId.Contains(prefer, StringComparison.OrdinalIgnoreCase));
        return all.FirstOrDefault(Playing) ?? mgr.GetCurrentSession();
    }

    public async Task<object> Read(string prefer)
    {
        if (mgr == null) return null;
        var sources = mgr.GetSessions().Select(s => Name(s.SourceAppUserModelId)).Distinct().ToArray();
        var s = Pick(prefer);
        if (s == null) return new { sources, source = (string)null };
        var p = await s.TryGetMediaPropertiesAsync(); var t = s.GetTimelineProperties(); var info = s.GetPlaybackInfo();
        bool playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        double pos = t.Position.TotalSeconds;
        if (playing && t.LastUpdatedTime.Year > 2000) pos += (DateTimeOffset.Now - t.LastUpdatedTime).TotalSeconds; // players only report every few seconds
        double len = (t.EndTime - t.StartTime).TotalSeconds;
        var key = s.SourceAppUserModelId + p.Title + p.Artist;
        if (key != artKey || art == null) { art = await Art(p); artKey = key; }
        return new { sources, source = Name(s.SourceAppUserModelId), title = p.Title, artist = p.Artist, album = p.AlbumTitle, playing, pos = len > 0 ? Math.Min(pos, len) : pos, len, art };
    }

    static async Task<string> Art(GlobalSystemMediaTransportControlsSessionMediaProperties p)
    {
        if (p.Thumbnail == null) return null;
        try
        {
            using var st = await p.Thumbnail.OpenReadAsync();
            using var ms = new MemoryStream(); await st.AsStreamForRead().CopyToAsync(ms);
            return ms.Length == 0 ? null : $"data:{(st.ContentType.StartsWith("image/") ? st.ContentType.Split(',')[0] : "image/png")};base64,{Convert.ToBase64String(ms.ToArray())}";
        }
        catch (Exception e) { Log.Write("album art: " + e.Message); return null; }
    }

    public async Task<object> Cmd(string prefer, string act, double pos)
    {
        var s = Pick(prefer) ?? throw new Exception("No music app is reporting to Windows. Start a song first.");
        return act switch
        {
            "toggle" => await s.TryTogglePlayPauseAsync(),
            "next" => await s.TrySkipNextAsync(),
            "prev" => await s.TrySkipPreviousAsync(),
            "seek" => await s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(pos).Ticks),
            _ => throw new Exception("Unknown media action " + act)
        };
    }
}

/// Loopback of whatever the speakers play, reduced to 64 bars.
class Audio : IDisposable
{
    public const int Bars = 64; const int N = 2048;
    readonly float[] ring = new float[N]; int at; int rate = 48000;
    readonly double[] level = new double[Bars], re = new double[N], im = new double[N];
    WasapiLoopbackCapture cap; string device;
    readonly MMDeviceEnumerator devs = new();

    MMDevice Default() => devs.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

    /// Called every few seconds: follows the default output when it changes.
    public void Ensure(bool wanted)
    {
        try
        {
            if (!wanted) { Stop(); return; }
            using var d = Default();
            if (cap != null && device == d.ID) return;
            Stop(); device = d.ID;
            var c = new WasapiLoopbackCapture(); rate = c.WaveFormat.SampleRate; int ch = c.WaveFormat.Channels;
            c.DataAvailable += (_, e) =>
            {
                var f = MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded)); // loopback mix format is float
                for (int i = 0; i + ch <= f.Length; i += ch) { float s = 0; for (int k = 0; k < ch; k++) s += f[i + k]; ring[at] = s / ch; at = (at + 1) % N; }
            };
            c.RecordingStopped += (_, e) => { if (e.Exception != null) { Log.Write("audio: " + e.Exception.Message); device = null; } };
            c.StartRecording(); cap = c;
        }
        catch (Exception e) { Log.Write("audio: " + e.Message); Stop(); }
    }
    void Stop() { var c = cap; cap = null; device = null; c?.StopRecording(); c?.Dispose(); Array.Clear(ring); }

    public int[] Read()
    {
        Array.Clear(im);
        for (int i = 0; i < N; i++) re[i] = ring[(at + i) % N] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1)));
        Fft(re, im);
        for (int b = 0; b < Bars; b++)
        {
            double lo = 40 * Math.Pow(350, b / (double)Bars), hi = 40 * Math.Pow(350, (b + 1) / (double)Bars); // 40 Hz to 14 kHz
            int a = Math.Max(1, (int)(lo * N / rate)), z = Math.Max(a + 1, (int)Math.Ceiling(hi * N / rate)); double m = 0;
            for (int i = a; i < z && i < N / 2; i++) m = Math.Max(m, Math.Sqrt(re[i] * re[i] + im[i] * im[i]) / (N / 4));
            double v = Math.Clamp((20 * Math.Log10(m + 1e-9) + 62 + b * 0.25) / 52, 0, 1);
            level[b] = Math.Max(v, level[b] * 0.82);
        }
        return level.Select(v => (int)(v * 100)).ToArray();
    }

    public static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            for (int i = 0; i < n; i += len)
                for (int k = 0; k < len / 2; k++)
                {
                    double c = Math.Cos(ang * k), s = Math.Sin(ang * k); int p = i + k, q = p + len / 2;
                    double r = re[q] * c - im[q] * s, m = re[q] * s + im[q] * c;
                    (re[q], im[q], re[p], im[p]) = (re[p] - r, im[p] - m, re[p] + r, im[p] + m);
                }
        }
    }

    public double Volume(double? set)
    {
        using var d = Default();
        if (set is double v) d.AudioEndpointVolume.MasterVolumeLevelScalar = (float)Math.Clamp(v, 0, 1);
        return d.AudioEndpointVolume.MasterVolumeLevelScalar;
    }
    public void Dispose() => Stop();
}

static class Web
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static Web() => http.DefaultRequestHeaders.UserAgent.ParseAdd("Driftdesk/1.0");
    static readonly Dictionary<string, object> lyrics = new();

    public static async Task<JsonElement> Weather(double lat, double lon, bool metric)
    {
        var q = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset&timezone=auto&forecast_days=6") + (metric ? "" : "&temperature_unit=fahrenheit&wind_speed_unit=mph");
        return JsonDocument.Parse(await http.GetStringAsync(q)).RootElement;
    }

    /// Towns by name. Only what was typed is sent.
    public static async Task<object> Towns(string name)
    {
        var j = JsonDocument.Parse(await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=8&language=en&name=" + Uri.EscapeDataString((name ?? "").Trim()))).RootElement;
        if (!j.TryGetProperty("results", out var r)) return Array.Empty<object>();
        static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetString() : null;
        return r.EnumerateArray().Select(t => new
        {
            place = string.Join(", ", new[] { S(t, "name"), S(t, "admin1") ?? S(t, "country") }.Where(x => x != null)), country = S(t, "country"),
            lat = t.GetProperty("latitude").GetDouble(), lon = t.GetProperty("longitude").GetDouble(), metric = S(t, "country_code") is not ("US" or "PR" or "GU" or "VI" or "AS" or "LR")
        }).ToArray();
    }

    /// Time-synced lyrics from lrclib.net. Sends title, artist and album; nothing else.
    public static async Task<object> Lyrics(string title, string artist, string album)
    {
        var key = title + "\n" + artist;
        if (lyrics.TryGetValue(key, out var hit)) return hit;
        static string E(string s) => Uri.EscapeDataString(s ?? "");
        using var r = await http.GetAsync($"https://lrclib.net/api/search?track_name={E(title)}&artist_name={E(artist)}");
        r.EnsureSuccessStatusCode();
        var rows = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.EnumerateArray();
        string synced = rows.Select(x => x.TryGetProperty("syncedLyrics", out var v) ? v.GetString() : null).FirstOrDefault(s => !string.IsNullOrEmpty(s));
        return lyrics[key] = new { lines = ParseLrc(synced) };
    }

    public record Line(double t, string text);
    public static List<Line> ParseLrc(string lrc)
    {
        var o = new List<Line>();
        foreach (var row in (lrc ?? "").Split('\n'))
        {
            var m = System.Text.RegularExpressions.Regex.Match(row, @"^\[(\d+):(\d+(?:\.\d+)?)\]\s*(.*?)\s*$");
            if (m.Success) o.Add(new(int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), m.Groups[3].Value));
        }
        return o;
    }
}

static class Proc
{
    public static async Task<string> Run(string exe, IEnumerable<string> args, int seconds = 30, bool strict = false) // 0 seconds: no limit; strict: a failure code counts even with output
    {
        var si = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
        foreach (var a in args) si.ArgumentList.Add(a);
        using var p = Process.Start(si);
        var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
        using var cts = seconds > 0 ? new CancellationTokenSource(TimeSpan.FromSeconds(seconds)) : new CancellationTokenSource();
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { p.Kill(true); throw new Exception($"{Path.GetFileName(exe)} took longer than {seconds}s"); }
        var text = await o; var err = await e;
        if (p.ExitCode != 0 && text.Trim() == "") throw new Exception(err.Trim() == "" ? $"exit code {p.ExitCode}" : err.Trim());
        if (p.ExitCode != 0 && strict) throw new Exception(text.Trim().Split('\n', '\r')[^1].Trim()) { HResult = p.ExitCode };
        return text;
    }
}
