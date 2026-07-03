using System.Net;
using System.Text;
using BlipMe.Shared;

namespace BlipMe.Bridge.Mac;

/// <summary>
/// Tiny localhost HTTP server that Claude's hooks curl into:
///   GET /status?state=busy|waiting|done&amp;project=NAME
/// Bound to 127.0.0.1 only — never exposed to the network.
/// </summary>
public sealed class HookListener
{
    private readonly HttpListener _http = new();
    private readonly Action<ClaudeState, string?> _onEvent;

    public HookListener(int port, Action<ClaudeState, string?> onEvent)
    {
        _onEvent = onEvent;
        _http.Prefixes.Add($"http://127.0.0.1:{port}/");
    }

    public void Start()
    {
        _http.Start();
        _ = Task.Run(LoopAsync);
    }

    public void Stop()
    {
        try { _http.Stop(); } catch { /* ignore */ }
    }

    private async Task LoopAsync()
    {
        while (_http.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _http.GetContextAsync(); }
            catch { break; }

            try
            {
                var q = ctx.Request.QueryString;
                if (StatusEvent.TryParseState(q["state"], out var state))
                    _onEvent(state, q["project"]);

                ctx.Response.StatusCode = 200;
                var body = Encoding.UTF8.GetBytes("ok");
                ctx.Response.OutputStream.Write(body, 0, body.Length);
            }
            catch { /* ignore malformed requests */ }
            finally { try { ctx.Response.Close(); } catch { /* ignore */ } }
        }
    }
}
