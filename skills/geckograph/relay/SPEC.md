# The GeckoGraph relay: what any stack's relay must do

A relay is needed only when the app's API knows the signed-in user from a session cookie the page can't read (HttpOnly),
or from a cookie as well as a token. The browser won't send that cookie to GeckoGraph's origin, so the app's own server
passes it on. An app whose API trusts a token the page holds needs no relay: see the skill's widget section.

The templates beside this file (`aspnetcore`, `aspnet-framework`, `nextjs`) meet this spec. For any other stack, write
a relay in the stack's own idiom that does exactly this, no more.

1. **Mount.** Serve `/api/geckograph/` on the app's own origin. Accept GET and POST, and DELETE where the stack routes
   it. The rest of the path must be `api/<segment>/…`, at least two segments. Refuse an empty segment, `.`, `..` or a
   backslash with 404.
   The widget loads a second file beside its own script, `api/embed/geckograph-embed-charts.min.js` (the chart
   drawing), the first time an answer carries a chart. A relay that forwards all of `api/…`, as this spec says, serves it
   with nothing more; a narrower proxy rule in front of the relay must let it through too, or charts show as tables.
2. **Upstreams.** `api/agent/…` goes to the Agent Service, every other `api/…` to Discovery. Read both addresses from
   settings, defaulting to `https://app.geckograph.com`. Append the original path and query to the base, and refuse a
   result whose origin is not the base's (400). Never follow redirects.
3. **Same origin only.** On every request but GET: when `Origin` is present it must equal the request's own
   `scheme://host`; when it is absent, refuse `Sec-Fetch-Site: cross-site` or `cross-origin`, and refuse a request that
   has neither `Origin` nor `Sec-Fetch-Site` (a browser always sends one of them; anything else is not the app's own
   page). Refuse with 403. Behind a proxy that terminates TLS, honour the forwarded headers first, or every POST fails
   this check.
4. **Request headers.** Forward only `Content-Type`, `Accept`, `Origin`, `Referer`, `X-Agentify-Api-Key` and
   `X-GeckoGraph-Dev-Token`. Set `Origin` to the relay's own origin when the request has none. Forward `Authorization`
   only when it starts with `Bearer ggws_` (the MCP panel's session). Never forward the `Cookie` header itself.
5. **The cookie, only when a chat starts.** On `POST api/agent/conversations/start` only, put the incoming `Cookie`
   header string, unchanged, into the JSON body as `auth.cookies`, merged into any `auth` object already there. A start
   body that isn't JSON gets 400.
6. **Response.** Copy every response header except `Content-Encoding`, `Content-Length`, `Transfer-Encoding`,
   `Connection` and `Set-Cookie`. Stream the body as it arrives. For `text/event-stream`, also set
   `Cache-Control: no-cache, no-transform` and `X-Accel-Buffering: no`.
7. **Errors.** An unreachable upstream is 502. Pass every upstream status through unchanged.
8. **Never a dev token of its own.** The relay never reads, fetches or adds a dev token or owner pass, on any machine.
   On the developer's own local page the widget gets its owner pass from `geckograph dev` itself and sends it in the
   `X-GeckoGraph-Dev-Token` header and the `devWidgetToken` body field; pass both on exactly as the browser sent them
   (steps 4 and 5). A relay that still attaches a token from its settings is refused by GeckoGraph by name: remove that
   code and its setting.
9. **Never log the request.** Don't log `X-GeckoGraph-Dev-Token`, `Authorization`, `Cookie` or a request body on the
   relay's route: they carry the user's session and the developer's owner pass. The templates log nothing of the
   request.
10. **Optional.** `targetOrigin` on the start, from a setting, only for a local Docker setup where the app's API answers
   on another host than the page.
