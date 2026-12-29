using System.Diagnostics;
using System.Net.Sockets;

namespace TURZX.ASCT.Gilden;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        string? game = null;
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TURZX.ASCT.Gilden");
        int port = 8643;
        bool browser = true;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--game" && i + 1 < args.Length) game = args[++i];
            else if (args[i] == "--data" && i + 1 < args.Length) data = args[++i];
            else if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int p)) { port = p; i++; }
            else if (args[i] == "--no-browser") browser = false;
        }
        string url = $"http://localhost:{port}/";
        void OpenPage() { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        var tracker = new Tracker(data, game);
        var web = new WebServer(tracker, port);
        try { web.Start(); }
        catch (SocketException)   // already running: just show the page
        {
            if (browser) OpenPage();
            return;
        }
        using var stop = new CancellationTokenSource();
        Task work = Task.WhenAll(Task.Run(() => web.RunAsync(stop.Token)), Task.Run(() => tracker.RunAsync(stop.Token)));
        if (browser) OpenPage();
#if WINDOWS
        Tray.Run(tracker, OpenPage);
        stop.Cancel();
#else
        tracker.Notify += (title, text) => Console.WriteLine($"[{title}] {text}");
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.WriteLine(url);
#endif
        try { work.Wait(); } catch (AggregateException) { }
    }
}
