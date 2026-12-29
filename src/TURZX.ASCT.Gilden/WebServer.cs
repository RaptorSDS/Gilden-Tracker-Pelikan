using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace TURZX.ASCT.Gilden;

/// <summary>Small web page for this PC only (loopback).</summary>
public class WebServer(Tracker tracker, int port)
{
    readonly TcpListener listener = new(IPAddress.Loopback, port);
    readonly string html = ReadPage();

    static string ReadPage()
    {
        using Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html")!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    public void Start() => listener.Start();

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(ct); }
            catch (OperationCanceledException) { break; }
            catch (SocketException) { continue; }
            _ = Task.Run(() => AnswerAsync(client, ct), ct);
        }
        listener.Stop();
    }

    async Task AnswerAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                NetworkStream stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true);
                string[] request = (await reader.ReadLineAsync(timeout.Token) ?? "").Split(' ');
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 } line && headers.Count < 100)
                {
                    int i = line.IndexOf(':');
                    if (i > 0) headers[line[..i]] = line[(i + 1)..].Trim();
                }
                (int code, string type, string body) = (404, "text/plain", "not found");
                // Other web sites must not reach the page through a foreign host name or a blind POST.
                if (headers.GetValueOrDefault("Host") is not { } host || (host != $"localhost:{port}" && host != $"127.0.0.1:{port}"))
                    (code, body) = (403, "forbidden");
                else if (request is ["GET", "/", ..]) (code, type, body) = (200, "text/html", html);
                else if (request is ["GET", "/api/state", ..]) (code, type, body) = (200, "application/json", tracker.ToJson());
                else if (request is ["GET", "/api/export", ..]) (code, type, body) = (200, "application/json", tracker.Export());
                else if (request is ["POST", "/api/value" or "/api/reward" or "/api/import", ..])
                {
                    if (!headers.ContainsKey("X-ASCT") || !int.TryParse(headers.GetValueOrDefault("Content-Length"), out int length) || length is < 1 or > 16_000_000)
                        (code, body) = (403, "forbidden");
                    else
                    {
                        var chars = new char[length];   // the page sends ASCII only
                        await reader.ReadBlockAsync(chars, timeout.Token);
                        (code, body) = Change(request[1], new string(chars)) ? (200, "ok") : (400, "bad request");
                    }
                }
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} X\r\nContent-Type: {type}; charset=utf-8\r\n" +
                    $"Content-Length: {bytes.Length}\r\nCache-Control: no-store\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n"), timeout.Token);
                await stream.WriteAsync(bytes, timeout.Token);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or SocketException) { }
        }
    }

    bool Change(string path, string json)
    {
        if (path == "/api/import") return tracker.Import(json);
        try
        {
            using JsonDocument d = JsonDocument.Parse(json);
            JsonElement key = d.RootElement.GetProperty("key"), value = d.RootElement.GetProperty("value");
            int? number = value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();
            return path == "/api/value" ? tracker.SetValue(key.GetString()!, number) : tracker.SetReward(key.GetString()!, number);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return false; }
    }
}
