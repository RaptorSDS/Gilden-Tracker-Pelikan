using System.Reflection;
using System.Text.RegularExpressions;

namespace TURZX.ASCT.Gilden;

/// <summary>Reputation of one contract. Null = the faction gets nothing or the amount is unknown.</summary>
public record Reward(string? Guild, int? GuildRep, int? HockrowRep, bool Estimated);

/// <summary>Goals and route: citizen-starter-guide.com/misc-pelican-how-to-get-it. Ranks and reputation per contract: scmdb.net (gildenruf.csv).</summary>
public static class Rules
{
    public const string Mercenary = "mg", Transport = "itg", Hockrow = "hockrow", Resources = "urw", Science = "aos";
    public const string FinalTitle = "Tools Stolen from Teach's";

    static readonly string[] RankNames =
        ["Applicant", "Jr. Contractor", "Contractor", "Sr. Contractor", "Veteran Contractor", "Head Contractor"];
    static readonly int[] GuildRanks = [0, 650, 1550, 2600, 3750, 5050];
    static readonly int[] HockrowRanks = [0, 350, 750, 1650, 4800, 10250];

    public static readonly (string Id, string Name, int Goal)[] Factions =
    [
        (Mercenary, "Mercenary Guild", 5050),
        (Transport, "Interstellar Transport Guild", 5050),
        (Hockrow, "Hockrow Agency", 4800),
    ];

    /// <summary>Guilds that the Pelican does not need, shown for information.</summary>
    public static readonly (string Id, string Name)[] OtherGuilds =
        [(Resources, "United Resource Workers"), (Science, "Academy of Science")];

    /// <summary>Contract name -> guild, guild reputation, Hockrow reputation. Comes with the program (SCMDB).</summary>
    static Dictionary<string, Reward> table = Parse(ReadEmbedded());

    static string ReadEmbedded()
    {
        using Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("gildenruf.csv")!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    /// <summary>A newer table in the data folder replaces the built-in one, for example after a game patch.</summary>
    public static void UseTable(string path)
    {
        if (File.Exists(path) && Parse(File.ReadAllText(path)) is { Count: > 0 } own) table = own;
    }

    static Dictionary<string, Reward> Parse(string csv)
    {
        var d = new Dictionary<string, Reward>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in csv.Split('\n'))
        {
            string[] p = line.Trim().Split(',');
            if (p.Length != 3 || p[0].StartsWith('#')) continue;
            string? guild = p[1].Length == 0 ? null : p[1][0] switch
                { 'M' => Mercenary, 'T' => Transport, 'R' => Resources, 'S' => Science, _ => null };
            int? rep = guild != null && int.TryParse(p[1][1..], out int g) ? g : null;
            int? hockrow = int.TryParse(p[2], out int h) ? h : null;
            if (rep != null || hockrow != null) d[p[0]] = new Reward(guild, rep, hockrow, false);
        }
        return d;
    }

    public static (string Rank, string? Next, int? NextAt) Rank(string faction, int value)
    {
        int[] steps = faction == Hockrow ? HockrowRanks : GuildRanks;
        int i = Array.FindLastIndex(steps, s => value >= s);
        if (i < 0) i = 0;
        return i + 1 < steps.Length ? (RankNames[i], RankNames[i + 1], steps[i + 1]) : (RankNames[i], null, null);
    }

    public static Reward Evaluate(string contract, string title, int? companyRep)
    {
        if (table.TryGetValue(contract, out Reward? exact)) return exact;
        if (title.Equals(FinalTitle, StringComparison.OrdinalIgnoreCase)) return new Reward(null, null, null, false);

        // Not in the table (new contract): the known pairs follow a fixed step from difficulty to guild reputation.
        Match g = Regex.Match(contract, "^(?:CB_)?(MG|ITG|URWG?|AOS)_");
        string? guild = !g.Success ? null : g.Groups[1].Value switch
            { "MG" => Mercenary, "ITG" => Transport, "AOS" => Science, _ => Resources };
        if (guild == null) return new Reward(null, null, null, false);
        if (Regex.Match(contract, "BountyHuntersGuild_Bounty_(VeryEasy|Easy|Medium|Hard|VeryHard|Super)_") is { Success: true } b)
            return new Reward(guild, b.Groups[1].Value switch
                { "VeryEasy" => 50, "Easy" => 100, "Medium" => 150, "Hard" => 200, "VeryHard" => 250, _ => 300 }, null, true);
        int? company = companyRep ?? FromName(contract);
        int? rep = company switch
        {
            null => null,
            <= 100 => 100,
            <= 175 => 150,
            <= 400 => 200,
            _ => 250,
        };
        return new Reward(guild, rep, contract.Contains("Hockrow", StringComparison.OrdinalIgnoreCase) ? company : null, true);
    }

    static int? FromName(string contract)
    {
        if (Regex.IsMatch(contract, "_(VeryEasy|Easy|VE|E|Intro)(_|$)")) return 50;
        if (Regex.IsMatch(contract, "_(Medium|M|XL)(_|$)")) return 175;
        if (Regex.IsMatch(contract, "_(Hard|VeryHard|H|VH|Bulk)(_|$)")) return 400;
        return Regex.IsMatch(contract, "MissingPerson") ? 50 : null;
    }

    public record Step(int Runs, string Title, string Tab, int Guild, int Hockrow);

    /// <summary>Remaining runs on the guide's route, from the current values.</summary>
    public static (List<Step> Mercenary, List<Step> Transport) Plan(int mg, int hockrow, int itg)
    {
        var fight = new List<Step>();
        while (mg < 5050 || hockrow < 4800)
        {
            (string t, string tab, int g, int h) = mg < 1550 ? ("Stolen Item Recovery", "Regional", 150, 175)
                : mg < 3750 ? ("Retrieve Ransomed Goods", "Global", 200, 400)
                : ("Shadow Server Virus Upload", "Global", 400, 400);
            mg += g; hockrow += h;
            Add(fight, t, tab, g, h);
        }
        var haul = new List<Step>();
        while (itg < 5050)
        {
            (string t, string tab, int g) = itg < 50 ? ("Opportunity for Independent Cargo Hauler", "Nyx, 6 SCU", 50)
                : itg < 2600 ? ("Large Supply Delivery to Planet", "Intra-System, 380–465 SCU", 200)
                : ("Large Multi-Pickup Construction Run", "Global, 435 SCU", 250);
            itg += g;
            Add(haul, t, tab, g, 0);
        }
        return (fight, haul);

        static void Add(List<Step> list, string title, string tab, int guild, int hockrow)
        {
            if (list.Count > 0 && list[^1].Title == title) list[^1] = list[^1] with { Runs = list[^1].Runs + 1 };
            else list.Add(new Step(1, title, tab, guild, hockrow));
        }
    }
}
