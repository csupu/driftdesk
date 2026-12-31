using System.IO.Pipes;
using System.Text;
using System.Text.Json;
namespace Driftdesk;

static class Program
{
    public static readonly string Pipe = Environment.GetEnvironmentVariable("DRIFTDESK_NAME") ?? "driftdesk"; // another name lets a test copy run beside the real one
    public static string Root;

    [STAThread]
    static int Main(string[] args)
    {
        // The project folder is the first parent that holds ui/index.html, so the app runs from bin/ or a published folder alike.
        Root = AppContext.BaseDirectory;
        while (Root != null && !File.Exists(Path.Combine(Root, "ui", "index.html"))) Root = Path.GetDirectoryName(Root.TrimEnd('\\'));
        if (args.FirstOrDefault() == "--selftest") return SelfTest.Run(args.ElementAtOrDefault(1));
        if (Root == null) { MessageBox.Show("Driftdesk cannot find its ui folder."); return 1; }
        Directory.CreateDirectory(Path.Combine(Root, "data"));
        Log.File_ = Path.Combine(Root, "data", "driftdesk.log");
        if (args.FirstOrDefault() == "--send") return Send(args[1], args.ElementAtOrDefault(2));

        if (args.FirstOrDefault() == "--wait") Thread.Sleep(2500); // restarted by the copy that is still closing
        using var mutex = new Mutex(true, "Local\\" + Pipe, out bool first);
        if (!first) return Send("{\"cmd\":\"ui.peek\"}", null);
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => Log.Write("ui thread: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("fatal: " + e.ExceptionObject);
        Application.Run(new Desktop());
        return 0;
    }

    /// Sends one command to the running app and writes the JSON reply to a file or stdout.
    static int Send(string json, string outFile)
    {
        try
        {
            using var p = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            p.Connect(3000);
            using var w = new StreamWriter(p, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true }; using var r = new StreamReader(p, leaveOpen: true);
            w.WriteLine(json.ReplaceLineEndings(" "));
            var reply = r.ReadLine() ?? "";
            if (outFile != null) File.WriteAllText(outFile, reply);
            else using (var o = Console.OpenStandardOutput()) o.Write(Encoding.UTF8.GetBytes(reply + "\n"));
            return reply.Contains("\"ok\":true") ? 0 : 1;
        }
        catch (Exception e) when (e is TimeoutException or IOException) { return 2; }
    }
}

static class SelfTest
{
    public static int Run(string outFile)
    {
        var fails = new List<string>();
        void Is(string name, bool ok) { if (!ok) fails.Add(name); }
        double[] half = { .5, .5, .5, .5 };
        Is("lefts", Strip.Lefts(half, 1000).SequenceEqual(new double[] { 0, 500, 1000, 1500 }));
        Is("visible column does not scroll", Strip.ScrollFor(half, 1000, 0, 1) == 0);
        Is("next column scrolls one edge", Strip.ScrollFor(half, 1000, 0, 2) == 500);
        Is("back aligns left", Strip.ScrollFor(half, 1000, 1000, 1) == 500);
        Is("full width column aligns to itself", Strip.ScrollFor(new[] { .5, 1.0 }, 1000, 0, 1) == 500);
        double[] mix = { 1 / 3.0, 2 / 3.0, .5 }; double s = Strip.ScrollFor(mix, 1200, 0, 2);
        Is("scroll lands on an edge and shows the column", Strip.Lefts(mix, 1200).Contains(s) && s + 1200 >= 1800 - 1);
        var lrc = Web.ParseLrc("[ar:x]\n[00:01.50]one\n[01:02.00] two \nplain");
        Is("lrc", lrc.Count == 2 && lrc[0].t == 1.5 && lrc[1].t == 62 && lrc[1].text == "two");
        var (on, skins) = Rainmeter.ParseIni("[Rainmeter]\r\nSkinPath=C:\\S\\\r\n[illustro\\Clock]\r\nActive=1\r\n[a\\b]\r\nActive=0\r\n");
        Is("rainmeter ini", on.SetEquals(new[] { "illustro\\Clock" }) && skins == "C:\\S\\");
        Is("gpu line", JsonSerializer.Serialize(Stats.ParseGpu("NVIDIA GeForce RTX 5070, 24, 44, 5120, 12288, 56.08")).Contains("\"load\":24,\"temp\":44,\"used\":5,\"total\":12") && Stats.ParseGpu("") == null);
        var re = Enumerable.Range(0, 2048).Select(i => Math.Sin(2 * Math.PI * 50 * i / 2048)).ToArray(); var im = new double[2048]; Audio.Fft(re, im);
        var mag = re.Take(1024).Select((r, i) => Math.Sqrt(r * r + im[i] * im[i])).ToList();
        Is("fft peak", mag.IndexOf(mag.Max()) == 50);
        var up = Tools.ParseUpdates("Name    Id        Version Available Source\r\n------\r\nVLC     VideoLAN.VLC 1 2\r\nOne App A.B       1.0     2.0       winget\r\n2 upgrades available.\r\n");
        Is("winget table", up.Count == 1 && up[0] == new Tools.Update("One App", "A.B", "1.0", "2.0"));
        var pr = new Perf.Row[] { new(1, "a", 1, 5, 1, 1), new(2, "b", 3, 1, 1, 1), new(3, "a", 1, 5, 1, 1) };
        Is("process sort", Perf.Pick(pr, "CPU", "", false, 1).Single().pid == 2 && Perf.Pick(pr, "Memory", "A", true, 9).Single() is { mem: 10, count: 2, pid: 0 });
        Is("address", Browsers.Address("example.com/a") == "https://example.com/a" && Browsers.Address("javascript:alert(1)").StartsWith("https://duckduckgo.com") && Browsers.Address("two words").EndsWith("two%20words") && Browsers.Address("localhost:3000") == "http://localhost:3000");
        Is("sound never boosts the input", Sound.Text(true, [6, 0, 0, 0, 0, 0, 0, 0, 0, 0], 3, 0, 0, 0, null).Contains("Stage: post-mix\r\nPreamp: -9 dB") && !Sound.Text(false, [], 0, 0, 0, 0, null).Contains("Preamp"));
        Is("update failure reason", Tools.Why(unchecked((int)0x8A15002B)).Contains("inside the app") && Tools.Why(1) == null);
        Rectangle all = new(0, 0, 100, 50), work = new(5, 3, 95, 47), side = new(-90, 0, 90, 50);
        Is("bar knows a full-screen app", Bar.Full([side, all], work, all) && !Bar.Full([work, all], work, all) && !Bar.Full([side], work, all) && !Bar.Full([], work, all));
        Is("borderless game beside the taskbar", Bar.Slid(new(5, 3, 100, 50), work, all) && !Bar.Slid(work, work, all) && !Bar.Slid(all, work, all) && !Bar.Slid(all, all, all));
        var msg = fails.Count == 0 ? "selftest: all passed" : "selftest FAILED: " + string.Join("; ", fails);
        if (outFile != null) File.WriteAllText(outFile, msg);
        using var o = Console.OpenStandardOutput(); o.Write(Encoding.UTF8.GetBytes(msg + "\n"));
        return fails.Count;
    }
}
