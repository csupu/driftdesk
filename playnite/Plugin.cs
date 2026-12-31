using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

/// Runs inside Playnite and lets the Driftdesk desktop read and control the library over a pipe. One JSON line in, one out.
public class DriftdeskPlugin : GenericPlugin
{
    public override Guid Id { get; } = Guid.Parse("6d1fb1c2-8e0a-4d0f-9a55-7c1a3b0e4d11");
    static readonly ILogger log = LogManager.GetLogger();
    volatile bool stop;
    public DriftdeskPlugin(IPlayniteAPI api) : base(api) { Properties = new GenericPluginProperties { HasSettings = false }; }

    public class Request { public string cmd { get; set; } public string id { get; set; } public string field { get; set; } public string value { get; set; } public string path { get; set; } }

    public override void OnApplicationStarted(OnApplicationStartedEventArgs args) => new Thread(Serve) { IsBackground = true, Name = "Driftdesk pipe" }.Start();
    public override void OnApplicationStopped(OnApplicationStoppedEventArgs args) => stop = true;

    void Serve()
    {
        var sec = new PipeSecurity();
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (!stop)
            try
            {
                using (var p = new NamedPipeServerStream("driftdesk-playnite", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None, 0, 0, sec))
                {
                    p.WaitForConnection();
                    var r = new StreamReader(p, Encoding.UTF8); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true };
                    string reply;
                    try
                    {
                        var q = Serialization.FromJson<Request>(r.ReadLine() ?? "{}");
                        object result = null; Exception fail = null;
                        PlayniteApi.MainView.UIDispatcher.Invoke(() => { try { result = Run(q); } catch (Exception e) { fail = e; } });
                        if (fail != null) throw fail;
                        reply = Serialization.ToJson(new Dictionary<string, object> { { "ok", true }, { "result", result ?? true } }, false);
                    }
                    catch (Exception e) { log.Error(e, "Driftdesk request failed"); reply = Serialization.ToJson(new Dictionary<string, object> { { "ok", false }, { "error", e.Message } }, false); }
                    w.WriteLine(reply); p.WaitForPipeDrain();
                }
            }
            catch (IOException e) { log.Warn("Driftdesk pipe: " + e.Message); Thread.Sleep(300); }
    }

    string Art(string f) => string.IsNullOrEmpty(f) ? null : f.StartsWith("http") ? f : PlayniteApi.Database.GetFullFilePath(f);
    static string[] Names<T>(IEnumerable<T> all) where T : DatabaseObject => all?.Select(x => x.Name).ToArray() ?? new string[0];

    object Run(Request q)
    {
        var db = PlayniteApi.Database;
        Game Find() => db.Games.Get(Guid.Parse(q.id)) ?? throw new Exception("That game is no longer in the library.");
        switch (q.cmd)
        {
            case "list":
                return new
                {
                    statuses = Names(db.CompletionStatuses), 
                    games = db.Games.Select(g => new
                    {
                        id = g.Id, name = g.Name, sort = string.IsNullOrEmpty(g.SortingName) ? g.Name : g.SortingName, source = g.Source?.Name ?? "Playnite", platforms = Names(g.Platforms), genres = Names(g.Genres), categories = Names(g.Categories),
                        installed = g.IsInstalled, running = g.IsRunning, busy = g.IsInstalling || g.IsUninstalling || g.IsLaunching, favorite = g.Favorite, hidden = g.Hidden, playtime = g.Playtime, played = g.LastActivity, added = g.Added,
                        status = g.CompletionStatus?.Name, score = g.UserScore, year = g.ReleaseYear, cover = Art(g.CoverImage)
                    }).ToArray()
                };
            case "get":
                {
                    var g = Find();
                    return new
                    {
                        id = g.Id, description = g.Description, notes = g.Notes, developers = Names(g.Developers), publishers = Names(g.Publishers), features = Names(g.Features), tags = Names(g.Tags), series = Names(g.Series), critic = g.CriticScore, community = g.CommunityScore,
                        folder = g.InstallDirectory, plays = g.PlayCount, size = g.InstallSize, background = Art(g.BackgroundImage),
                        links = g.Links?.Select(l => new { name = l.Name, url = l.Url }).ToArray(), achievements = (object)null
                    };
                }
            case "start": PlayniteApi.StartGame(Find().Id); return true;
            case "install": PlayniteApi.InstallGame(Find().Id); return true;
            case "uninstall": PlayniteApi.UninstallGame(Find().Id); return true; // the store or Playnite asks before removing anything
            case "show": PlayniteApi.MainView.SwitchToLibraryView(); PlayniteApi.MainView.SelectGame(Find().Id); return true;
            case "add":
                {
                    if (!File.Exists(q.path)) throw new Exception("There is no program at " + q.path);
                    var g = new Game(string.IsNullOrWhiteSpace(q.value) ? Path.GetFileNameWithoutExtension(q.path) : q.value.Trim())
                    { IsInstalled = true, InstallDirectory = Path.GetDirectoryName(q.path), Added = DateTime.Now, GameActions = new System.Collections.ObjectModel.ObservableCollection<GameAction> { new GameAction { Name = "Play", Type = GameActionType.File, Path = q.path, WorkingDir = Path.GetDirectoryName(q.path), IsPlayAction = true } } };
                    db.Games.Add(g); return g.Id;
                }
            case "set":
                {
                    var g = Find();
                    switch (q.field)
                    {
                        case "favorite": g.Favorite = q.value == "true"; break;
                        case "hidden": g.Hidden = q.value == "true"; break;
                        case "notes": g.Notes = q.value; break;
                        case "score": g.UserScore = string.IsNullOrEmpty(q.value) ? (int?)null : Math.Max(0, Math.Min(100, int.Parse(q.value))); break;
                        case "status": g.CompletionStatusId = string.IsNullOrEmpty(q.value) ? Guid.Empty : db.CompletionStatuses.First(s => s.Name == q.value).Id; break;
                        case "categories": g.CategoryIds = q.value.Split(',').Select(s => s.Trim()).Where(s => s != "").Select(s => db.Categories.Add(s).Id).ToList(); break;
                        default: throw new Exception("Cannot change " + q.field);
                    }
                    db.Games.Update(g); return true;
                }
            default: throw new Exception("Unknown request " + q.cmd);
        }
    }
}
