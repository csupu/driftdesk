using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

/// One source, two programs: with payload.zip inside it is the setup, without it the uninstaller. Everything is per user, so neither needs an administrator.
static class Setup
{
    const string Version = "1.0", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Driftdesk";
    const string WebView = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", WebViewPage = "https://developer.microsoft.com/microsoft-edge/webview2/";
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Driftdesk");
    static readonly string Exe = Path.Combine(Home, @"app\Driftdesk.exe"), Remover = Path.Combine(Home, "uninstall.exe");
    static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Driftdesk.lnk");

    [STAThread]
    static int Main(string[] args)
    {
        bool quiet = args.Contains("/quiet"); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            using (var zip = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (zip == null) return Remove(quiet);
                if (Missing() is string why)
                {
                    if (!quiet && MessageBox.Show(why, "Driftdesk setup", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK && why.Contains("WebView2")) Process.Start(new ProcessStartInfo(WebViewPage) { UseShellExecute = true });
                    return 3;
                }
                if (quiet) { Install(zip, _ => { }); return 0; }
                Application.Run(new Window(zip)); return 0;
            }
        }
        catch (Exception e) { if (!quiet) MessageBox.Show(e.Message, "Driftdesk", MessageBoxButtons.OK, MessageBoxIcon.Error); else Console.Error.WriteLine(e); return 1; }
    }

    static string Missing()
    {
        var build = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string;
        if (!Environment.Is64BitOperatingSystem || !int.TryParse(build, out int b) || b < 19041) return "Driftdesk needs 64-bit Windows 11, or Windows 10 version 2004 or later.";
        bool has = new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\", @"HKEY_LOCAL_MACHINE\SOFTWARE\", @"HKEY_CURRENT_USER\Software\" }.Any(k => Registry.GetValue(k + WebView, "pv", null) is string v && v != "" && v != "0.0.0.0");
        return has ? null : "Driftdesk draws its widgets with Microsoft's WebView2 Runtime, which this PC does not have.\n\nPress OK to open Microsoft's download page. Install the Evergreen Bootstrapper, then run this setup again.";
    }

    public static void Install(Stream payload, Action<int> progress)
    {
        Close();
        var app = Path.Combine(Home, "app"); if (Directory.Exists(app)) Retry(() => Directory.Delete(app, true)); // an update: settings, pictures and data stay
        using (var zip = new ZipArchive(payload, ZipArchiveMode.Read))
        {
            int n = 0;
            foreach (var e in zip.Entries)
            {
                var to = Path.Combine(Home, e.FullName.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (e.Name != "") e.ExtractToFile(to, true);
                progress(++n * 100 / zip.Entries.Count);
            }
        }
        Directory.CreateDirectory(Path.Combine(Home, "wallpapers"));
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = shell.CreateShortcut(Link);
        l.TargetPath = Exe; l.WorkingDirectory = Home; l.Description = "Widgets on your Windows desktop"; l.Save();
        using (var k = Registry.CurrentUser.CreateSubKey(AppKey))
        {
            k.SetValue("DisplayName", "Driftdesk"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "Driftdesk"); k.SetValue("DisplayIcon", Exe); k.SetValue("InstallLocation", Home);
            k.SetValue("UninstallString", "\"" + Remover + "\""); k.SetValue("QuietUninstallString", "\"" + Remover + "\" /quiet"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(app).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024));
        }
    }
    public static void StartWithWindows() { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue("Driftdesk", "\"" + Exe + "\""); }
    public static void Open() { Process.Start(new ProcessStartInfo(Exe) { WorkingDirectory = Home, UseShellExecute = false }); }

    /// Closes the copy in Home, and no other.
    static void Close()
    {
        foreach (var p in Process.GetProcessesByName("Driftdesk"))
            using (p)
            {
                string at; try { at = p.MainModule.FileName; } catch (System.ComponentModel.Win32Exception) { continue; } catch (InvalidOperationException) { continue; }
                if (!at.Equals(Exe, StringComparison.OrdinalIgnoreCase)) continue;
                using (var ask = Process.Start(new ProcessStartInfo(Exe, "--send \"{\\\"cmd\\\":\\\"quit\\\"}\"") { UseShellExecute = false })) ask.WaitForExit(5000);
                if (!p.WaitForExit(8000)) { p.Kill(); p.WaitForExit(5000); }
            }
    }
    /// The browser engine lets go of its files a moment after the app closes.
    static void Retry(Action f) { for (int i = 0; ; i++) try { f(); return; } catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(500); } }

    static int Remove(bool quiet)
    {
        if (!AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\').Equals(Home, StringComparison.OrdinalIgnoreCase) || !File.Exists(Exe)) throw new Exception("Driftdesk is not installed here.");
        if (!quiet && MessageBox.Show("Remove Driftdesk?\n\nThis also deletes its settings, layouts, notes, mini browser sign-ins and anything you put in its folder:\n" + Home, "Driftdesk", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return 2;
        Close(); Silence();
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k?.GetValue("Driftdesk") is string run && run.IndexOf(Exe, StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteValue("Driftdesk");
        File.Delete(Link);
        foreach (var d in Directory.GetDirectories(Home)) Retry(() => Directory.Delete(d, true));
        foreach (var f in Directory.GetFiles(Home).Where(f => !f.Equals(Remover, StringComparison.OrdinalIgnoreCase))) Retry(() => File.Delete(f));
        Registry.CurrentUser.DeleteSubKeyTree(AppKey, false);
        if (!quiet) MessageBox.Show("Driftdesk is removed.", "Driftdesk", MessageBoxButtons.OK, MessageBoxIcon.Information);
        // A program cannot delete itself, so a command does it once this one has closed.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Remover + "\" & rd \"" + Home + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return 0;
    }
    /// If this copy used the Sound widget, its equalizer would keep running without it.
    static void Silence()
    {
        var config = Path.Combine(Home, "config.json");
        if (!File.Exists(config) || !Regex.IsMatch(File.ReadAllText(config), "\"type\":\\s*\"sound\"")) return;
        if (!(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\EqualizerAPO", "ConfigPath", null) is string d)) return;
        try
        {
            var main = Path.Combine(d, "config.txt"); if (File.Exists(main)) File.WriteAllLines(main, File.ReadAllLines(main).Where(x => x.Trim() != "Include: driftdesk.txt").ToArray());
            File.Delete(Path.Combine(d, "driftdesk.txt"));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // Equalizer APO's own Editor can still turn it off
    }
}

class Window : Form
{
    public Window(Stream payload)
    {
        Text = "Driftdesk setup"; Font = new Font("Segoe UI", 10); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(460, 250);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        var title = new Label { Text = "Driftdesk", Font = new Font("Segoe UI Semibold", 20), AutoSize = true, Location = new Point(20, 16) };
        var about = new Label { Text = "Widgets, music, weather and an endless desktop on your Windows wallpaper. Installs just for you, about 200 MB.", Location = new Point(24, 66), Size = new Size(412, 54) };
        var auto = new CheckBox { Text = "Start with Windows", AutoSize = true, Location = new Point(26, 124) };
        var bar = new ProgressBar { Location = new Point(26, 160), Size = new Size(408, 18), Visible = false };
        var go = new Button { Text = "Install", Size = new Size(110, 34), Location = new Point(324, 200) };
        Controls.AddRange(new Control[] { title, about, auto, bar, go }); AcceptButton = go; bool busy = false, done = false;
        FormClosing += (s, e) => e.Cancel = busy;
        go.Click += async (s, e) =>
        {
            if (done) { Setup.Open(); base.Close(); return; }
            busy = true; go.Enabled = auto.Enabled = false; bar.Visible = true;
            IProgress<int> p = new Progress<int>(v => bar.Value = v);
            try { await Task.Run(() => { payload.Position = 0; Setup.Install(payload, p.Report); }); if (auto.Checked) Setup.StartWithWindows(); done = true; about.Text = "Driftdesk is installed. Find it in the Start menu, or open it now."; go.Text = "Open"; }
            catch (Exception x) { MessageBox.Show(this, x.Message, "Driftdesk setup", MessageBoxButtons.OK, MessageBoxIcon.Error); auto.Enabled = true; }
            busy = false; go.Enabled = true;
        };
    }
}
