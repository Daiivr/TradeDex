# Publish the TradeDex Trade Portal with Cloudflare Tunnel

This guide exposes the TradeDex web trade portal to users without opening router ports or sharing the machine's IP address.

The local TradeDex pages are:

```text
Admin control panel: http://localhost:8080/
User trade portal:   http://localhost:8080/trade
```

For a public deployment, publish only the trade portal hostname and block the admin routes.

### Updating an existing portal

Keep the working tunnel. Build and restart TradeDex as described in section 1. If your WAF rule already blocks everything except portal routes, add these three alternatives **inside its `not (...)` group** alongside the existing CSS exception.

```text
or http.request.uri.path eq "/TradePortal.Regions.css"
or starts_with(http.request.uri.path, "/portal-scenes/")
or starts_with(http.request.uri.path, "/trade-icons/pkhex-25.12.21/")
```

These paths serve the regional layouts, fonts, scenery, portraits and PKHeX icons. Match the capitalization exactly. Review the full rule in section 5, especially if your old list includes `/`. Use your actual public hostname in place of `trade.example.com` throughout this guide.

## Choose a Setup

| Setup | Public URL | Recommended use |
| --- | --- | --- |
| Cloudflare Tunnel with a domain | `https://trade.example.com/trade` | Real users and Discord login |
| Quick Tunnel without a domain | Random `trycloudflare.com` URL | Short local testing only |

A stable public site requires a domain added to Cloudflare. A Quick Tunnel changes URL when restarted and is not suitable for a public bot portal with OAuth.

## Requirements

- TradeDex/FusionBot running on the Windows PC that will host the site.
- A Cloudflare account.
- For the recommended setup: a domain active in the same Cloudflare account.
- For Discord login: a Discord Developer Portal application.

## 1. Enable the TradeDex Web Server

Use `feat/desktop-game-themes` for both the [Windows themes](TradeDex-Desktop.md) and the [six web menus](Trade-Portal-Design.md). With the .NET 10 SDK on Windows, run this command from the repository root in PowerShell.

```powershell
dotnet publish SysBot.Pokemon.WinForms/SysBot.Pokemon.WinForms.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish-portal
```

Finish pending trades, back up the current installation and settings, then stop TradeDex. Deploy the complete contents of `publish-portal`, keep your configuration and start the new `TradeDex_<version>.exe`. The executable includes the web resources. Editing CSS on disk or restarting `cloudflared` alone leaves the old interface running.

In the TradeDex/FusionBot application, open **Web Server Settings** and configure:

```text
EnableWebServer = true
ControlPanelPort = 8080
AllowExternalConnections = false
```

Keep `AllowExternalConnections` disabled when `cloudflared` runs on the same computer as TradeDex. The tunnel connects to `localhost`; the app does not need to accept LAN or Internet connections.

Restart or apply the settings, then test locally on that same PC:

```text
http://localhost:8080/trade
```

Do not continue until the trade portal loads locally.

## 2. Recommended Setup: Tunnel with Your Domain

### 2.1 Add the domain to Cloudflare

1. Open the Cloudflare dashboard and go to **Websites**.
2. Add your domain, for example `example.com`.
3. At the registrar where you purchased the domain, replace its nameservers with the two nameservers assigned by Cloudflare.
4. Wait until the domain status in Cloudflare is **Active**.

If the domain does not appear as a choice when creating a public application route, it is not active in the same Cloudflare account yet.

### 2.2 Create the tunnel

In [Cloudflare’s tunnel dashboard](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/get-started/create-remote-tunnel/), open **Networking → Tunnels** and create a tunnel named `tradedex`. Choose Windows and run the installation command Cloudflare provides in an elevated PowerShell window on the TradeDex PC. Keep the connector token private. Wait for the connector to show **Healthy**.

### 2.3 Route the public hostname

**Before activating the public route**, deploy the redirect and security rules in sections 4 and 5. Otherwise the local administration panel can become publicly reachable.

Open **Networking → Tunnels → tradedex → Routes → Add route → Published application**. Enter your own hostname and local port.

```text
Subdomain:    trade
Domain:       example.com
Path:         (leave empty)
Service type: HTTP
Service URL:  localhost:8080
```

Visit `https://trade.example.com/trade`. Route the whole hostname to the loopback service. A path filter or origin URL ending in `/trade` drops requests for files and APIs at the site root. Keep the sample gallery on `127.0.0.1:4173` private. It simulates requests and cannot process trades.

### 2.4 Fix `Bad Request - Invalid Hostname` if it appears

If the tunnel is Healthy and the browser displays:

```text
Bad Request - Invalid Hostname
HTTP Error 400. The request hostname is invalid.
```

edit the published application route and open its origin/additional settings. Set:

```text
HTTP Host Header: localhost:8080
```

This makes the forwarded request match the local Windows HTTP listener expected by TradeDex.

## 3. Configure Discord Login

Once the public hostname works, set the callback URL in **both** locations below:

```text
https://trade.example.com/api/trade/auth/callback
```

In TradeDex/FusionBot **Web Server Settings**:

```text
DiscordOAuthClientId     = your Discord application client ID
DiscordOAuthClientSecret = your Discord application client secret
DiscordOAuthRedirectUri  = https://trade.example.com/api/trade/auth/callback
```

In the Discord Developer Portal:

```text
Your Application > OAuth2 > Redirects
```

Add the exact same callback URL:

```text
https://trade.example.com/api/trade/auth/callback
```

Do not append `/trade` to the OAuth callback URL.

## 4. Redirect only the public root

Create a [Single Redirect](https://developers.cloudflare.com/rules/url-forwarding/single-redirects/create-dashboard/) with a custom filter expression. Replace the hostname in both the filter and the target.

```text
(http.host eq "trade.example.com" and http.request.uri.path eq "/")
```

Use a static **302** redirect to `https://trade.example.com/trade`. Leave every other path unchanged, including the Discord callback. [Single Redirects run before WAF custom rules](https://developers.cloudflare.com/ruleset-engine/reference/phases-list/). Once the redirect is active, remove any `/` exception from the old WAF rule. If the redirect stops working, the rule below blocks access to the admin homepage.

## 5. Block non-portal routes on the public hostname

In your zone, open **Security rules → Create rule → Custom rules** or edit the existing [WAF custom rule](https://developers.cloudflare.com/waf/custom-rules/create-dashboard/). Select **Edit expression**, paste the entire expression below and replace `trade.example.com` with your hostname. Choose **Block** and deploy. Replace an outdated rule in place so it cannot keep blocking assets.

```text
(http.host eq "trade.example.com" and not (
    http.request.uri.path in {
        "/trade" "/trade/" "/trade/history"
        "/TradePortal.css" "/TradePortal.Regions.css" "/TradePortal.js" "/icon.ico"
        "/api/bot/localization"
        "/sv_mode_image.png" "/plza_mode_image.png" "/swsh_mode_image.png"
        "/bdsp_mode_image.png" "/pla_mode_image.png" "/lgpe_mode_image.png"
        "/NormalPokeball.svg" "/Pokeball1SVG.svg" "/Pokeball2SVG.svg"
        "/Pokeball3SVG.svg" "/Pokeball4SVG.svg" "/Pokeball5SVG.svg"
        "/Pokeball6SVG.svg" "/Pokeball7SVG.svg" "/Pokeball8SVG.svg" "/Pokeball9SVG.svg"
    }
    or starts_with(http.request.uri.path, "/portal-scenes/")
    or starts_with(http.request.uri.path, "/trade-icons/pkhex-25.12.21/")
    or starts_with(http.request.uri.path, "/api/trade/")
))
```

The exceptions apply only to this Block rule. Keep other WAF checks and TradeDex authentication enabled. Do not add a Skip rule. The `/api/trade/` prefix includes status, login, callback and queue endpoints. Only `/api/bot/localization` is public under `/api/bot/`. Keep `/api/bot/instances` and the control panel private. Use `http://localhost:8080/` for administration or a separate hostname protected by Cloudflare Access.

### 5.1 Keep pages and API replies fresh

Under **Caching → Cache Rules**, create a [Cache Rule](https://developers.cloudflare.com/cache/how-to/cache-rules/settings/) with **Cache eligibility → Bypass cache** for this expression. Place it after any broader rules that force caching. [The last conflicting setting wins](https://developers.cloudflare.com/cache/how-to/cache-rules/order/).

```text
(http.host eq "trade.example.com" and (
    http.request.uri.path in {"/" "/trade" "/trade/" "/trade/history" "/api/bot/localization"}
    or starts_with(http.request.uri.path, "/api/trade/")
))
```

Keep query strings in the cache key for static files. The portal versions CSS and JavaScript with `?v=` so a new build can load new files. Avoid rules that remove those parameters or rewrite other paths to `/trade`.

### 5.2 Verify the local and public portal

After the route is active, replace the hostname below and run these read-only checks in PowerShell on the TradeDex PC. They print the status, content type and URL without saving response bodies, sending session cookies or following redirects.

```powershell
$origins = @('http://localhost:8080', 'https://trade.example.com')
$paths = @(
    '/trade', '/trade/history', '/TradePortal.css', '/TradePortal.Regions.css',
    '/TradePortal.js', '/portal-scenes/body.woff2', '/portal-scenes/906.png',
    '/portal-scenes/sinnoh.jpg', '/trade-icons/pkhex-25.12.21/type-00.png',
    '/api/bot/localization', '/api/trade/status'
)
foreach ($origin in $origins) {
    foreach ($path in $paths) {
        curl.exe --silent --show-error --max-time 20 --output NUL --write-out "%{http_code} %{content_type} %{url_effective}\n" "$origin$path"
    }
}
```

Expect **200** from both origins. Compare the content type before any charset parameter.

| Resource | Expected type |
| --- | --- |
| Portal and history | `text/html` |
| Both stylesheets | `text/css` |
| Script | `text/javascript` |
| Font, portraits, icons and scenery | `font/woff2`, `image/png` or `image/jpeg` as appropriate |
| Localization and status | `application/json` |

In a private browser window, use the Network tab to verify that the **public** `/` returns **302** to `/trade` and that `/BotControlPanel.js` and `/api/bot/instances` return **403**. If either admin route loads, disable the public route and fix the Block rule before sharing the portal.

## 6. Setup Without a Domain: Temporary Quick Tunnel

Use this only for testing. A Quick Tunnel creates a random temporary public URL and does not provide a stable domain for users.

1. Download `cloudflared` on the PC running TradeDex.
2. Confirm the local portal loads:

   ```text
   http://localhost:8080/trade
   ```

3. Open PowerShell in the folder containing `cloudflared.exe` and run:

   ```powershell
   .\cloudflared.exe tunnel --url http://localhost:8080 --http-host-header localhost:8080
   ```

4. `cloudflared` prints a temporary URL similar to:

   ```text
   https://random-words.trycloudflare.com
   ```

5. Open:

   ```text
   https://random-words.trycloudflare.com/trade
   ```

Limitations:

- The URL changes when the tunnel is restarted.
- The admin root path can also be reachable because you do not control WAF/Redirect Rules for the temporary Cloudflare hostname.
- Discord OAuth requires changing the callback URL in TradeDex and Discord whenever the temporary URL changes.

For those reasons, do not use Quick Tunnels to provide the trade portal to real users.

## 7. Keep the Tunnel Online

For a domain-based tunnel installed using Cloudflare's Windows connector command, the connector normally runs as a Windows service.

From an elevated PowerShell prompt:

```powershell
sc.exe query cloudflared
Start-Service cloudflared
Restart-Service cloudflared
```

In the Cloudflare dashboard, the tunnel should show:

```text
Healthy
```

TradeDex itself must also remain open and its web server enabled. If the app stops, the tunnel may remain Healthy but visitors receive a gateway/origin error.

## Troubleshooting

### Cloudflare shows `Bad Gateway`

Cause: the tunnel is online but cannot reach the TradeDex web server.

Checks on the PC running `cloudflared`:

```powershell
Invoke-WebRequest -UseBasicParsing http://localhost:8080/trade
netstat -ano | Select-String ":8080"
```

Verify:

```text
EnableWebServer = true
ControlPanelPort = 8080
Service URL = localhost:8080
Service Type = HTTP
```

Do not configure the origin as `https://localhost:8080` unless you have separately set up HTTPS on the local app.

### Cloudflare shows `Bad Request - Invalid Hostname`

The tunnel reaches TradeDex, but Windows rejects the public Host header. Set this on the route:

```text
HTTP Host Header: localhost:8080
```

### The layout, fonts, artwork or controls are missing

Compare the local and public checks in section 5.2. In the browser’s Network tab, inspect the exact failing URL, including `?v=`.

| Result | Check |
| --- | --- |
| Local 404 | Confirm the path and case, installed build and running executable. Restart the updated TradeDex. |
| Local 200, public 403 | Look up the path in Cloudflare Security Events. Check the Block rule, including older rules still active. |
| Local 200, public 404 | Check the tunnel hostname, empty Path, service port and any URL rewrites. |
| Redirect or 200 with HTML for a script, stylesheet or image | Inspect the response for a sign-in page or challenge. Check that only `/` redirects. |
| Correct types but outdated files | Hard-refresh and compare the versioned URLs in both pages. Check the cache key and `CF-Cache-Status`. Only if Cloudflare still serves stale content, [purge the affected URL](https://developers.cloudflare.com/cache/how-to/purge-cache/purge-by-single-file/), including its actual query string. |

### The menu loads but the selected Pokémon or Discord avatar is missing

The gallery uses sample images. Live Pokémon sprites can come from `raw.githubusercontent.com/Secludedly/ZE-FusionBot-HOME-Images/`. Discord avatars and fallback icons can come from `cdn.discordapp.com`. If the browser console reports a Content Security Policy violation, check the exact blocked image URL against your `img-src` policy. These external requests do not go through the portal hostname. Adding them to its WAF rule will have no effect.

### Discord login fails after moving to the public URL

Verify the same exact URL appears in both TradeDex settings and the Discord Developer Portal:

```text
https://trade.example.com/api/trade/auth/callback
```

### The domain does not appear while adding a published application route

The domain must be added to the same Cloudflare account and show an active status under **Websites** before it can be selected in the tunnel's public route.

## Reference Links

- [Cloudflare Tunnel documentation](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/)
- [Create a tunnel in the dashboard](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/get-started/create-remote-tunnel/)
- [Published applications with Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/routing-to-tunnel/)
- [Cloudflare Quick Tunnels](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/trycloudflare/)
- [Cloudflare Redirect Rules](https://developers.cloudflare.com/rules/url-forwarding/single-redirects/)
- [Cloudflare WAF custom rules](https://developers.cloudflare.com/waf/custom-rules/)
- [Discord OAuth2 documentation](https://discord.com/developers/docs/topics/oauth2)


## Portal security and reliability

The server also checks admin authorization: a direct loopback request with no proxy headers can access the local control panel; network or forwarded requests must have a valid Discord session matching AdminID. Preserve Cloudflare forwarding headers and keep the WAF allowlist as defense in depth. Remote admin access should still have a separate protected hostname. Public OAuth requires the exact configured HTTPS callback; do not remove forwarding headers or forward the admin routes unconditionally.

The public status endpoint does not disclose process paths, bot instance IDs, or connection details. Trade submission checks the bot's banned IDs, Discord user blacklist, configured trade roles and channel-guild membership where these are restricted. When no trade roles or channels are configured to restrict access, verified Discord users can use the portal. Role checks fail closed if the Discord bot cannot verify membership.

The portal now uses account-scoped live trade status so re-login recovers a pending web request on the running bot. It does not persist a live console trade through a bot process restart. Pending web trades can be cancelled; a trade already dequeued for processing cannot safely be cancelled from the portal. Code deletion clears only the code. Profile writes use a per-file lock and atomic replacement. Existing JSON remains supported; back up your tradecodes.json before upgrading any build.


## Trade preview and history

The web portal validates a Showdown set or PKHeX file before queueing. The preview is account-scoped, expires after five minutes, and is checked again at submission. The new history view is at /trade/history. It retains 100 completed web-trade records and up to 25 received files per user, with prior received files still available. The Let's Go mode uses real game pictocodes instead of showing an unrelated numerical code. Wait times are estimates based on eligible bots and queue position, not guarantees.

## Guided Pokémon builder and extra trade types

Use the game’s PKHeX catalog to select a species and form, check base stats and choose up to four moves. Themed dropdowns accept English or Spanish labels and Showdown spellings. Use the arrow keys and Enter to choose an option, or Escape to close the list.

In **Training**, drag the IV sliders, type a value or hold an arrow to repeat. IVs range from 0 to 31. A blank field requests automatic generation, while the left endpoint sets zero. Press Delete or Backspace on a slider to restore automatic selection. Conventional EVs allow 0–252 per stat and 510 total. Hisui offers effort levels (0–10) and Kanto offers awakening values (0–200) directly in the same tab.

The Showdown editor and PKHeX file upload remain available. The server checks legality and trade restrictions before queueing. Review the generated Pokémon and its actual stats in the legality preview.

| Request | Supported games in the web portal |
| --- | --- |
| Specific Pokémon / visual builder | SWSH, BDSP, LA, SV, LGPE, PLZA |
| Mystery Pokémon | SWSH, BDSP, LA, SV, PLZA |
| Mystery Egg | SWSH, BDSP, SV |
| Clone | SWSH, BDSP, LA, SV, LGPE, PLZA |
| FixOT | SWSH, BDSP, LA, SV |
| Batch (Showdown sets separated by `---`) | SWSH, BDSP, LA, SV, PLZA |

Unsupported requests are excluded for the current game and rejected by the API. Clone, FixOT and batch require the corresponding configured Discord roles; regular and mystery requests use the trade role. Batch must be enabled in settings, with a web limit of 12 Pokémon or the configured maximum, whichever is lower. Mystery Pokémon are generated and checked by the existing mystery pipeline but hidden in preview and queue details. Batch previews are all-or-nothing; a request doesn't join the queue if any set fails. Actual completed batch results are saved from the bot's received-Pokémon tracker, including partial results when available.

The web catalog endpoint is `GET /api/trade/catalog`; it contains Pokémon game data only. The public status response lists supported trade types and their availability based on eligible routines. The preview and submission endpoints independently enforce the game's capabilities, configured roles, queue rules, and validation. These changes require real-console release testing for each supported mode, especially special, mystery and multi-Pokémon trades.

## Regional trading workstations

TradeDex reads the game from `/api/trade/status` and follows the bot’s language. Galar starts with a League Card and circular commands, Sinnoh with an app grid and Kanto with the partner menu. Choose a trade to open the editor in those three games. Paldea opens the link panel, Hisui a field journal and Lumiose the party menu.

The [six screenshots](../previews/all-regions.png) use sample data. The live portal follows the active game, eligible bots and Discord permissions. The catalog and HOME sprites can differ from the gallery. An unavailable sprite falls back to a Poké Ball.

| Game | Game-aware builder features |
| --- | --- |
| Scarlet/Violet | Tera type, size scale, conventional EVs/IVs |
| Sword/Shield | Gigantamax factor, Dynamax level (0–10), conventional EVs/IVs |
| Brilliant Diamond/Shining Pearl | Contest condition and sheen (0–255), conventional EVs/IVs |
| Legends: Arceus | Explicit Alpha or non-Alpha requests, effort levels (0–10), no conventional EVs |
| Let's Go Pikachu/Eevee | Awakening values (0–200), no conventional EVs, abilities or held items; pictocodes |
| Legends: Z-A | Explicit Alpha or non-Alpha requests, size scale, compatible held items including Mega Stones, conventional EVs/IVs |

All modes include game-specific capture Ball choices and optional friendship. Alpha is an encounter constraint, not a freely assigned flag. A Hisui Pokémon's minimum effort level depends on its generated IVs; incompatible lower effort levels are rejected. The builder emits explicit portal-friendly Showdown clauses for effort levels, awakening values, contest condition, scale, capture Ball and friendship. The server parses only those known, bounded game-specific attributes, applies them to the corresponding PKHeX entity, then runs the existing full legality and trade restrictions. Ordinary advanced Showdown and PKHeX file workflows remain available. Mega Evolution is a battle state, not a guaranteed tradeable form. The final preview shows actual generated values; unsupported combinations fail before queueing. Live console verification is still required before releasing.

### Shared Pokémon icon assets

The portal uses PKHeX's original standard type, Tera, gender, capture ball, shiny, Alpha and Gigantamax artwork, matching the bundled PKHeX 25.12.21 dependency. The PNGs are embedded and served by TradeDex itself, so the icons do not rely on external image hosts. Configured Discord emojis remain validated fallbacks where available (and remain unchanged in Discord itself); the Plus Move indicator uses its configured emoji or a text plus sign. Gender icons are larger in the builder, draft and verified preview. Localized text remains visible if an image cannot load. See [artwork sources](../SysBot.Pokemon/Resources/PortalIcons/README.md).
