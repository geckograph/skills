// GeckoGraph widget relay for ASP.NET Core. Copy into the app (any namespace) and point the widget at it:
// data-base-url="/api/geckograph" data-discovery-url="/api/geckograph".
//
// Needed when the app signs users in with an HttpOnly cookie: the browser never hands that cookie to a
// cross-origin script, so this controller, on the app's own origin, receives it and passes it to GeckoGraph
// when a conversation starts. GeckoGraph then calls the app's API with the signed-in user's own session.
//
//   /api/geckograph/api/agent/...  -> the GeckoGraph agent
//   /api/geckograph/api/...        -> the rest of GeckoGraph (the widget's bootstrap)
//
// Configuration (appsettings, user-secrets or environment, e.g. GeckoGraph__AgentUrl):
//   GeckoGraph:AgentUrl       default https://app.geckograph.com
//   GeckoGraph:DiscoveryUrl   default https://app.geckograph.com
//   GeckoGraph:TargetOrigin   optional: the origin the agent calls the app's API at, when it is not this one
//
// The relay never reads, fetches or adds a dev token. On the developer's own local page the widget gets its owner pass
// from `geckograph dev` itself and sends it; this controller passes the header and the body field on exactly as the
// browser sent them. Never log this route's request headers or body: they carry the visitor's session and that pass.
//
// Behind a proxy that terminates TLS, enable forwarded headers so Request.Scheme and Request.Host are the
// public origin; otherwise the same-origin check below refuses every POST.
// GeckoGraph's relearn never turns /api/geckograph/* into a tool, so it needs no geckograph.yml line.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

[ApiController]
[Route("api/geckograph")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class GeckoGraphRelayController : ControllerBase
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = Timeout.InfiniteTimeSpan, // the reply streams; the request's own abort ends it
    };

    /// <summary>The request headers the widget sends. Nothing else reaches GeckoGraph; the Cookie header never does.</summary>
    private static readonly string[] ForwardHeaders =
    {
        "Accept", "Origin", "Referer", "X-Agentify-Api-Key", "X-GeckoGraph-Dev-Token",
    };

    private static readonly HashSet<string> StripResponseHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Content-Encoding", "Content-Length", "Transfer-Encoding", "Connection", "Set-Cookie",
    };

    private readonly IConfiguration _configuration;

    public GeckoGraphRelayController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    [HttpGet("{**path}")]
    [HttpPost("{**path}")]
    [HttpDelete("{**path}")]
    public async Task Relay(string path, CancellationToken cancellationToken)
    {
        var self = $"{Request.Scheme}://{Request.Host.Value}";
        if (!HttpMethods.IsGet(Request.Method))
        {
            // Same origin removes CORS, not CSRF: a state-changing call must come from this app's own pages.
            var origin = Request.Headers.Origin.ToString();
            var site = Request.Headers["Sec-Fetch-Site"].ToString();
            var foreign = origin.Length > 0
                ? !string.Equals(origin, self, StringComparison.OrdinalIgnoreCase)
                : site is "cross-site" or "cross-origin";
            if (foreign)
            {
                await Refuse(403, "Cross-origin request rejected", cancellationToken);
                return;
            }
            // A browser names where a state-changing call comes from; a call that says neither is not from this app's pages.
            if (origin.Length == 0 && site.Length == 0)
            {
                await Refuse(403, "Request without Origin or Sec-Fetch-Site rejected", cancellationToken);
                return;
            }
        }

        var segments = (path ?? string.Empty).Split('/');
        if (segments.Length < 2 || segments[0] != "api"
            || segments.Any(s => s.Length == 0 || s is "." or ".." || s.Contains('\\')))
        {
            await Refuse(404, "Unknown GeckoGraph route", cancellationToken);
            return;
        }
        var isAgent = segments[1] == "agent";
        var upstreamBase = (isAgent
            ? _configuration["GeckoGraph:AgentUrl"]
            : _configuration["GeckoGraph:DiscoveryUrl"]) ?? "https://app.geckograph.com";
        var baseUri = new Uri(upstreamBase.TrimEnd('/') + "/");
        var url = new Uri(baseUri, string.Join('/', segments.Select(Uri.EscapeDataString)) + Request.QueryString.Value);
        if (!string.Equals(url.GetLeftPart(UriPartial.Authority), baseUri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
        {
            await Refuse(400, "Bad GeckoGraph route", cancellationToken);
            return;
        }

        using var upstream = new HttpRequestMessage(new HttpMethod(Request.Method), url);
        foreach (var name in ForwardHeaders)
        {
            var value = Request.Headers[name].ToString();
            if (value.Length > 0) upstream.Headers.TryAddWithoutValidation(name, value);
        }
        // A same-origin GET often carries no Origin; GeckoGraph checks the page's origin, so name it.
        if (!upstream.Headers.Contains("Origin")) upstream.Headers.TryAddWithoutValidation("Origin", self);
        // The MCP panel's calls carry its widget session as a bearer token. Forward that one kind only: the app's own
        // tokens never reach GeckoGraph.
        var panelAuth = Request.Headers.Authorization.ToString();
        if (panelAuth.StartsWith("Bearer ggws_", StringComparison.Ordinal)) upstream.Headers.TryAddWithoutValidation("Authorization", panelAuth);

        if (!HttpMethods.IsGet(Request.Method))
        {
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var body = await reader.ReadToEndAsync(cancellationToken);
            if (isAgent && string.Join('/', segments) == "api/agent/conversations/start")
            {
                JsonObject start;
                try
                {
                    start = JsonNode.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body) as JsonObject ?? new JsonObject();
                }
                catch (JsonException)
                {
                    await Refuse(400, "Conversation start is not JSON", cancellationToken);
                    return;
                }
                var cookie = Request.Headers.Cookie.ToString();
                if (cookie.Length > 0)
                {
                    // Passed as is, so a signed session cookie still verifies byte for byte.
                    var auth = start["auth"] as JsonObject ?? new JsonObject();
                    auth["cookies"] = cookie;
                    start["auth"] = auth;
                }
                var target = _configuration["GeckoGraph:TargetOrigin"];
                if (!string.IsNullOrWhiteSpace(target)) start["targetOrigin"] = new Uri(target).GetLeftPart(UriPartial.Authority);
                body = start.ToJsonString();
            }
            upstream.Content = new StringContent(body, Encoding.UTF8);
            upstream.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(
                string.IsNullOrEmpty(Request.ContentType) ? "application/json" : Request.ContentType);
        }

        HttpResponseMessage answer;
        try
        {
            answer = await Http.SendAsync(upstream, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (HttpRequestException)
        {
            await Refuse(502, "GeckoGraph unavailable", cancellationToken);
            return;
        }

        using (answer)
        {
            Response.StatusCode = (int)answer.StatusCode;
            foreach (var header in answer.Headers.Concat(answer.Content.Headers))
            {
                if (!StripResponseHeaders.Contains(header.Key)) Response.Headers[header.Key] = header.Value.ToArray();
            }
            if (answer.Content.Headers.ContentType?.MediaType == "text/event-stream")
            {
                // The reply streams: no proxy in front of the app may buffer it.
                Response.Headers.CacheControl = "no-cache, no-transform";
                Response.Headers["X-Accel-Buffering"] = "no";
            }
            await using var stream = await answer.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await Response.Body.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
    }

    private async Task Refuse(int status, string message, CancellationToken cancellationToken)
    {
        Response.StatusCode = status;
        await Response.WriteAsync(message, cancellationToken);
    }
}
