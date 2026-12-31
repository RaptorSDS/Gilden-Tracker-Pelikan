using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TURZX.ASCT.Gilden;

public class State
{
    public string? GameFolder { get; set; }
    /// <summary>Completed guild contracts by mission id. The reputation is worked out when shown.</summary>
    public Dictionary<string, Mission> Missions { get; set; } = [];
    /// <summary>Value entered by the player per faction. Only contracts completed after that moment are added.</summary>
    public Dictionary<string, Calibration> Calibrations { get; set; } = [];
    /// <summary>Version 1.0 only: replaced by Calibrations.</summary>
    public Dictionary<string, int>? Offsets { get; set; }
    /// <summary>Accepted contracts, so that one still counts if the log that named it is gone when it ends.</summary>
    public Dictionary<string, Mission> Accepted { get; set; } = [];
    public int Schema { get; set; }
    /// <summary>Guild reputation set by the player, by contract name.</summary>
    public Dictionary<string, int> Overrides { get; set; } = [];
    public HashSet<string> ReadBackups { get; set; } = [];
    public bool FinalDone { get; set; }
}

public record Calibration(int Value, DateTime AtUtc);

/// <summary>Follows Game.log (read only), counts guild reputation and keeps it across game and program restarts.</summary>
public class Tracker
{
    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    readonly object gate = new();
    const int Schema = 2, KeepBackups = 14;

    readonly string statePath, backupFolder;
    readonly string? fixedFolder;
    State state;
    LogParser live;
    long position;
    string firstLine = "";
    byte[] rest = [];
    bool dirty, catchingUp = true;
    string status = "Suche Game.log …";
    bool found;
    string? lastBackup;

    /// <summary>Title and text of a message for the player.</summary>
    public event Action<string, string>? Notify;

    public Tracker(string dataFolder, string? gameFolder)
    {
        Directory.CreateDirectory(dataFolder);
        statePath = Path.Combine(dataFolder, "state.json");
        backupFolder = Path.Combine(dataFolder, "Sicherung");
        fixedFolder = gameFolder;
        Rules.UseTable(Path.Combine(dataFolder, "gildenruf.csv"));
        state = Load();
        Upgrade();
        live = NewParser();
    }

    LogParser NewParser() => new(OnCompleted, id => state.Accepted.GetValueOrDefault(id));

    void Upgrade()
    {
        if (state.Schema >= Schema) return;
        // 1.0 skipped contracts of other guilds and of Hockrow without a guild: read the old logs again.
        state.ReadBackups.Clear();
        // An entered value covers what 1.0 had counted; contracts it missed since then are still added.
        DateTime known = state.Missions.Values.Max(m => m.CompletedUtc) ?? DateTime.UtcNow;
        foreach (var (faction, offset) in state.Offsets ?? [])
            if (offset != 0) state.Calibrations[faction] = new Calibration(Math.Max(0, Counted(faction, null) + offset), known);
        state.Offsets = null;
        state.Schema = Schema;
        dirty = true;
    }

    State Load()
    {
        if (File.Exists(statePath))
        {
            if (Read(statePath) is { } s) return s;
            File.Copy(statePath, statePath + ".defekt", true);
        }
        // Missing or damaged: newest daily copy, else start again from the logs.
        return Backups().Select(Read).FirstOrDefault(s => s != null) ?? new State();
    }

    static State? Read(string path)
    {
        try { return Parse(File.ReadAllText(path)); }
        catch (IOException) { return null; }
    }

    static State? Parse(string json)
    {
        try
        {
            State? s = JsonSerializer.Deserialize<State>(json);
            return s is { Missions: not null, Calibrations: not null, Overrides: not null, ReadBackups: not null, Accepted: not null }
                && s.Missions.Values.All(m => m is { Title: not null, Contract: not null }) ? s : null;
        }
        catch (JsonException) { return null; }
    }

    IEnumerable<string> Backups() => Directory.Exists(backupFolder)
        ? Directory.GetFiles(backupFolder, "stand-*.json").OrderByDescending(Path.GetFileName) : [];

    public string Export()
    {
        lock (gate) return JsonSerializer.Serialize(state, Indented);
    }

    /// <summary>Restores an exported file. The present state is kept as a copy; contracts of both are united.</summary>
    public bool Import(string json)
    {
        if (Parse(json) is not { } s || s.Schema < 1) return false;
        lock (gate)
        {
            Save();
            Directory.CreateDirectory(backupFolder);
            File.Copy(statePath, Path.Combine(backupFolder, "vor-import.json"), true);
            foreach (var (id, m) in state.Missions) s.Missions.TryAdd(id, m);
            foreach (var (id, m) in state.Accepted) s.Accepted.TryAdd(id, m);
            s.ReadBackups.UnionWith(state.ReadBackups);
            s.FinalDone |= state.FinalDone;
            s.GameFolder = state.GameFolder;
            state = s;
            Upgrade();
            Save();
        }
        return true;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { Poll(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                lock (gate) { found = false; status = "Lesefehler: " + e.Message; }
            }
            try { await Task.Delay(2000, ct); } catch (OperationCanceledException) { break; }
        }
    }

    public void Poll()
    {
        string? folder = fixedFolder ?? FindGame(state.GameFolder);
        if (folder == null || !File.Exists(Path.Combine(folder, "Game.log")))
        {
            lock (gate)
            {
                found = false;
                status = state.GameFolder != null ? "Game.log fehlt gerade. Dein gespeicherter Stand bleibt erhalten, gezählt wird weiter, sobald das Spiel sie neu anlegt."
                    : "Game.log nicht gefunden. Starte das Tool mit --game \"D:\\…\\LIVE\".";
                if (dirty) Save();
            }
            return;
        }
        string log = Path.Combine(folder, "Game.log");
        lock (gate)
        {
            if (state.GameFolder != folder) { state.GameFolder = folder; dirty = true; }
            using (FileStream f = Open(log))
            {
                string head = FirstLine(f);
                if (head != firstLine || f.Length < position)
                {
                    // The game was restarted: the old log is now in LogBackups.
                    firstLine = head; position = 0; rest = [];
                    live = NewParser();
                    ReadBackups(folder);
                }
                f.Position = position;
                Feed(f);
            }
            found = true;
            status = "Liest " + log;
            catchingUp = false;
            Remember();
            if (dirty) Save();
        }
    }

    void Feed(FileStream f)
    {
        var buffer = new byte[1 << 20];
        int n;
        while ((n = f.Read(buffer)) > 0)
        {
            position += n;
            byte[] data = rest.Length == 0 ? buffer[..n] : [.. rest, .. buffer.AsSpan(0, n)];
            int end = Array.LastIndexOf(data, (byte)'\n');
            if (end < 0) { rest = data; continue; }
            rest = data[(end + 1)..];   // half a line: wait for the remainder
            foreach (string line in Encoding.UTF8.GetString(data, 0, end).Split('\n')) live.Line(line.TrimEnd('\r'));
        }
    }

    void ReadBackups(string folder)
    {
        string dir = Path.Combine(folder, "LogBackups");
        if (!Directory.Exists(dir)) return;
        bool before = catchingUp;
        foreach (string path in Directory.GetFiles(dir, "Game Build*.log").OrderBy(File.GetLastWriteTimeUtc))
        {
            string name = Path.GetFileName(path);
            if (state.ReadBackups.Contains(name)) continue;
            try
            {
                using FileStream f = Open(path);
                using var r = new StreamReader(f, Encoding.UTF8);
                bool guilds = false;
                for (int i = 0; i < 40 && r.ReadLine() is { } h; i++)
                {
                    Match v = Regex.Match(h, @"ProductVersion: (\d+)\.");
                    if (v.Success) { guilds = int.Parse(v.Groups[1].Value) >= 5; break; }   // guilds came with 5.0
                }
                if (guilds)
                {
                    LogParser parser = NewParser();
                    while (r.ReadLine() is { } line) parser.Line(line);
                }
                state.ReadBackups.Add(name);
                dirty = true;
            }
            catch (IOException) { }   // still being moved: next restart
        }
        catchingUp = before;
    }

    void Remember()
    {
        foreach (var (id, m) in live.Open)
            if (m.Contract.Length > 0 && Relevant(m) && !state.Accepted.ContainsKey(id)) { state.Accepted[id] = m; dirty = true; }
    }

    bool Relevant(Mission m) => Rate(m) is { } r && (r.Guild != null || r.HockrowRep != null)
        || m.Title.Equals(Rules.FinalTitle, StringComparison.OrdinalIgnoreCase);

    void OnCompleted(string id, Mission m)
    {
        if (state.Accepted.Remove(id)) dirty = true;
        if (m.Title.Equals(Rules.FinalTitle, StringComparison.OrdinalIgnoreCase) && !state.FinalDone)
        {
            state.FinalDone = dirty = true;
            if (!catchingUp) Notify?.Invoke("Pelican-Auftrag erledigt", "Der MISC Pelican sollte an deinem Heimatort stehen.");
        }
        Reward r = Rate(m);
        if ((r.Guild == null && r.HockrowRep == null) || state.Missions.ContainsKey(id)) return;
        bool ready = Ready();
        state.Missions[id] = m;
        dirty = true;
        if (catchingUp) return;
        var text = new List<string>();
        if (r.Guild != null)
        {
            string name = Rules.Factions.Select(f => (f.Id, f.Name)).Concat(Rules.OtherGuilds).First(f => f.Id == r.Guild).Name;
            text.Add(r.GuildRep is { } g ? $"+{g} {name}{(r.Estimated ? " (geschätzt)" : "")}: jetzt {Value(r.Guild)}"
                : $"{name}: Rufwert unbekannt, bitte im Tool eintragen");
        }
        if (r.HockrowRep is { } h) text.Add($"+{h} Hockrow Agency: jetzt {Value(Rules.Hockrow)}");
        Notify?.Invoke(m.Title, string.Join("\n", text));
        if (!ready && Ready()) Notify?.Invoke("Pelican-Auftrag frei", $"„{Rules.FinalTitle}“ liegt am Mercenary-Guild-Brett unter Intra-System.");
    }

    Reward Rate(Mission m)
    {
        Reward r = Rules.Evaluate(m.Contract, m.Title, m.TitleRep);
        return r.Guild != null && state.Overrides.TryGetValue(m.Contract, out int own)
            ? r with { GuildRep = own, Estimated = false } : r;
    }

    int Counted(string faction, DateTime? after) => state.Missions.Values
        .Where(m => after == null || m.CompletedUtc > after).Select(Rate)
        .Sum(r => faction == Rules.Hockrow ? r.HockrowRep ?? 0 : r.Guild == faction ? r.GuildRep ?? 0 : 0);
    int Value(string faction) => state.Calibrations.TryGetValue(faction, out Calibration? c)
        ? c.Value + Counted(faction, c.AtUtc) : Counted(faction, null);
    bool Ready() => Rules.Factions.All(f => Value(f.Id) >= f.Goal);

    /// <summary>Null goes back to the pure count from the logs.</summary>
    public bool SetValue(string faction, int? value)
    {
        if (Rules.Factions.All(f => f.Id != faction) && Rules.OtherGuilds.All(f => f.Id != faction) || value is < 0 or > 1_000_000) return false;
        lock (gate)
        {
            if (value is { } v) state.Calibrations[faction] = new Calibration(v, DateTime.UtcNow);
            else state.Calibrations.Remove(faction);
            Save();
        }
        return true;
    }

    public bool SetReward(string contract, int? guildRep)
    {
        if (guildRep is < 0 or > 100_000) return false;
        lock (gate)
        {
            if (state.Missions.Values.All(m => m.Contract != contract)) return false;
            if (guildRep is { } g) state.Overrides[contract] = g; else state.Overrides.Remove(contract);
            Save();
        }
        return true;
    }

    public string ToJson()
    {
        lock (gate)
        {
            int mg = Value(Rules.Mercenary), itg = Value(Rules.Transport), hr = Value(Rules.Hockrow);
            var (fight, haul) = Rules.Plan(mg, hr, itg);
            object Row(string id, Mission m)
            {
                Reward r = Rate(m);
                return new
                {
                    id, m.Title, m.Contract, completed = m.CompletedUtc, r.Guild, r.GuildRep, r.HockrowRep, r.Estimated,
                    own = state.Overrides.ContainsKey(m.Contract),
                };
            }
            return JsonSerializer.Serialize(new
            {
                version = AppInfo.Version, releases = AppInfo.ReleasesUrl, found, status, ready = Ready(), done = state.FinalDone, finalTitle = Rules.FinalTitle,
                factions = Rules.Factions.Select(f =>
                {
                    int v = Value(f.Id);
                    var (rank, next, nextAt) = Rules.Rank(f.Id, v);
                    return new { f.Id, f.Name, f.Goal, value = v, goalRank = Rules.Rank(f.Id, f.Goal).Rank, rank, next, nextAt,
                        corrected = state.Calibrations.GetValueOrDefault(f.Id)?.AtUtc };
                }),
                others = Rules.OtherGuilds.Select(f =>
                {
                    int v = Value(f.Id);
                    var (rank, next, nextAt) = Rules.Rank(f.Id, v);
                    return new { f.Id, f.Name, value = v, rank, next, nextAt, corrected = state.Calibrations.GetValueOrDefault(f.Id)?.AtUtc };
                }),
                saved = new { folder = Path.GetDirectoryName(statePath), backup = lastBackup },
                plan = new { fight, haul },
                open = live.Open.Where(p => Relevant(p.Value)).Select(p => Row(p.Key, p.Value)),
                history = state.Missions.OrderByDescending(p => p.Value.CompletedUtc).Select(p => Row(p.Key, p.Value)),
            }, Web);
        }
    }

    void Save()
    {
        File.WriteAllText(statePath + ".tmp", JsonSerializer.Serialize(state, Indented));
        File.Move(statePath + ".tmp", statePath, true);
        dirty = false;
        string today = $"stand-{DateTime.Now:yyyy-MM-dd}.json";
        if (lastBackup == today) return;
        // First save of the day: keep a copy, drop the oldest.
        Directory.CreateDirectory(backupFolder);
        File.Copy(statePath, Path.Combine(backupFolder, today), true);
        lastBackup = today;
        foreach (string old in Backups().Skip(KeepBackups).ToList()) File.Delete(old);
    }

    static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    static string FirstLine(FileStream f)
    {
        var b = new byte[512];
        f.Position = 0;
        int n = f.ReadAtLeast(b, b.Length, false);
        int end = Array.IndexOf(b, (byte)'\n', 0, n);
        return end < 0 ? "" : Encoding.UTF8.GetString(b, 0, end);
    }

    static string? FindGame(string? last)
    {
        if (last != null && File.Exists(Path.Combine(last, "Game.log"))) return last;
        string[] places = [@"StarCitizen\LIVE", @"Roberts Space Industries\StarCitizen\LIVE",
            @"Program Files\Roberts Space Industries\StarCitizen\LIVE", @"Games\StarCitizen\LIVE", @"Games\Roberts Space Industries\StarCitizen\LIVE"];
        return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .SelectMany(d => places.Select(p => Path.Combine(d.Name, p)))
            .Where(p => File.Exists(Path.Combine(p, "Game.log")))
            .OrderByDescending(p => File.GetLastWriteTimeUtc(Path.Combine(p, "Game.log"))).FirstOrDefault();
    }
}
