using System.Globalization;
using System.Text.RegularExpressions;

namespace TURZX.ASCT.Gilden;

public class Mission
{
    public string Title { get; set; } = "";
    public string Contract { get; set; } = "";
    /// <summary>Company reputation from a "[175 Ruf]" suffix that some community text files add to the title.</summary>
    public int? TitleRep { get; set; }
    public DateTime? CompletedUtc { get; set; }
}

/// <summary>Joins the three log lines of a contract (accepted, objective marker, ended) by mission id.</summary>
public partial class LogParser(Action<string, Mission> completed, Func<string, Mission?> remembered)
{
    /// <summary>Contracts that are open in the log read last.</summary>
    public Dictionary<string, Mission> Open { get; } = [];

    // The text is localized; the id and contract name are not.
    [GeneratedRegex("""^<([^>]+)>.*Added notification "(?:Auftrag angenommen|Contract Accepted):\s*(.*?): " \[\d+\].*MissionId: \[([0-9a-fA-F-]{36})\]""")]
    private static partial Regex Accepted();
    [GeneratedRegex(@"missionId \[([0-9a-fA-F-]{36})\], generator name \[[^\]]*\], contract \[([^\]]*)\]")]
    private static partial Regex Marker();
    [GeneratedRegex(@"^<([^>]+)>.*<EndMission>.*MissionId\[([0-9a-fA-F-]{36})\].*CompletionType\[(\w+)\]")]
    private static partial Regex Ended();
    [GeneratedRegex(@"\[(\d+) (?:Ruf|Rep)\]")]
    private static partial Regex TitleRep();
    [GeneratedRegex(@"\s*<EM\d>.*?</EM\d>|\s*\[[\d/.,]+ (?:Ruf|Rep)\].*$")]
    private static partial Regex Markup();

    public void Line(string line)
    {
        Match m;
        if (line.Contains("Added notification") && (m = Accepted().Match(line)).Success)
        {
            Mission x = Get(m.Groups[3].Value);
            string title = m.Groups[2].Value;
            Match rep = TitleRep().Match(title);
            if (rep.Success) x.TitleRep = int.Parse(rep.Groups[1].Value, CultureInfo.InvariantCulture);
            x.Title = Markup().Replace(title, "").Trim();
        }
        else if (line.Contains("CreateMarker") && (m = Marker().Match(line)).Success)
            Get(m.Groups[1].Value).Contract = m.Groups[2].Value;
        else if (line.Contains("<EndMission>") && (m = Ended().Match(line)).Success)
        {
            string id = m.Groups[2].Value;
            Mission x = Get(id);
            Open.Remove(id);
            if (m.Groups[3].Value != "Complete") return;
            x.CompletedUtc = DateTime.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime t) ? t : DateTime.UtcNow;
            completed(id, x);
        }
    }

    /// <summary>Contracts from an older log are only filled in when this log names them.</summary>
    Mission Get(string id)
    {
        if (!Open.TryGetValue(id, out Mission? m)) Open[id] = m = remembered(id) ?? new Mission();
        return m;
    }
}
