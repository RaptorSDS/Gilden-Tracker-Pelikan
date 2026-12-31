using System.Reflection;

namespace TURZX.ASCT.Gilden;

static class AppInfo
{
    public const string ReleasesUrl = "https://github.com/RaptorSDS/Gilden-Tracker-Pelikan/releases/latest";

    public static readonly string Version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";
}
