<h1 align="center"><img src="docs/images/tradedex.png" alt="TradeDex — Nintendo Switch trade manager" width="100%"></h1>

<p align="center">
  <a href="#game-gallery"><b>Gallery</b></a> ·
  <a href="#getting-started"><b>Setup</b></a> ·
  <a href="#local-control-panel-and-trade-portal"><b>Web</b></a> ·
  <a href="#full-command-reference"><b>Commands</b></a> ·
  <a href="https://github.com/Daiivr/TradeDex/releases/latest"><b>Releases</b></a>
</p>

**TradeDex** manages Pokémon trade bots on Windows. Trainers can build a Pokémon in their browser or request a trade through Discord or Twitch. [Build this branch](#build-from-source) to get the designs below.

## Game gallery

Select a screenshot to enlarge it or **Mobile** for the phone layout. All previews use sample data.

| Windows app | Web Trade Portal |
| :---: | :---: |
| [<img src="previews/desktop/swsh.png" alt="Galar bot manager with Scorbunny in the stadium" width="430">](previews/desktop/swsh.png)<br>**Sword & Shield** · `SWSH` | [<img src="docs/images/swsh.webp" alt="Galar Y-Comm showing League Card next to six circular trade commands" width="430">](previews/swsh.png)<br>**Galar** · Y-Comm · [Mobile](previews/swsh-mobile.png) |
| [<img src="previews/desktop/sv.png" alt="Paldea bot manager with Sprigatito and the blue academy console list" width="430">](previews/desktop/sv.png)<br>**Scarlet & Violet** · `SV` | [<img src="docs/images/sv.webp" alt="Paldea Poké Portal showing trade list beside the Sprigatito builder" width="430">](previews/sv.png)<br>**Paldea** · Poké Portal · [Mobile](previews/sv-mobile.png) |
| [<img src="previews/desktop/bdsp.png" alt="Sinnoh bot manager with Piplup and crystal accents" width="430">](previews/desktop/bdsp.png)<br>**Brilliant Diamond & Shining Pearl** · `BDSP` | [<img src="docs/images/bdsp.webp" alt="Sinnoh Union Room showing eight apps over the Sinnoh map" width="430">](previews/bdsp.png)<br>**Sinnoh** · Union Room · [Mobile](previews/bdsp-mobile.png) |
| [<img src="previews/desktop/la.png" alt="Hisui bot manager with Rowlet and gold brushwork" width="430">](previews/desktop/la.png)<br>**Legends: Arceus** · `PLA` | [<img src="docs/images/la.webp" alt="Hisui Trading Post showing Rowlet in a field journal with ribbon tabs" width="430">](previews/la.png)<br>**Hisui** · Trading Post · [Mobile](previews/la-mobile.png) |
| [<img src="previews/desktop/lgpe.png" alt="Kanto bot manager with Eevee and mint controls" width="430">](previews/desktop/lgpe.png)<br>**Let’s Go, Pikachu! & Eevee!** · `LGPE` | [<img src="docs/images/lgpe.webp" alt="Kanto Communicate showing Eevee above the trade icons on the Kanto map" width="430">](previews/lgpe.png)<br>**Kanto** · Communicate · [Mobile](previews/lgpe-mobile.png) |
| [<img src="previews/desktop/plza.png" alt="Lumiose bot manager with Chikorita and the Lumiose skyline" width="430">](previews/desktop/plza.png)<br>**Legends: Z-A** · `PLZA` | [<img src="docs/images/plza.webp" alt="Lumiose Link Play showing street menu and party editor with Chikorita in the center" width="430">](previews/plza.png)<br>**Lumiose** · Link Play · [Mobile](previews/plza-mobile.png) |

<details>
<summary><strong>Inside the Windows app</strong> · Hub, activity log and all six cursor sets</summary>

| Hub settings | Activity log |
| :---: | :---: |
| [<img src="previews/desktop/hub.png" width="430" alt="Searchable Hub settings in the Lumiose theme">](previews/desktop/hub.png) | [<img src="previews/desktop/logs.png" width="430" alt="Lumiose activity log with search and match navigation">](previews/desktop/logs.png) |

Use **Ctrl+F** to find settings or log entries. The arrow and hover hand follow the game even when you keep a saved theme such as Mono.

[![Six game pointers and matching hands at full size on light and dark backgrounds](previews/desktop/cursors.png)](previews/desktop/cursors.png)

[Windows guide and Spanish installation notes](docs/TradeDex-Desktop.md)

</details>

<details>
<summary><strong>Inside the Trade Portal</strong> · Pokémon builder, training and move selection</summary>

Choose a species, paste a Showdown set or upload a supported PKM file. Drag the IV sliders or type exact values, then preview the Pokémon before joining the queue.

| Training | Move selection |
| :---: | :---: |
| [<img src="previews/iv-controls.png" width="430" alt="IV sliders, stat values and stepper controls">](previews/iv-controls.png) | [<img src="previews/dropdowns.png" width="430" alt="Game-specific dropdown menus for choosing moves">](previews/dropdowns.png) |

Explore the [Galar builder](previews/swsh-editor.png), [Sinnoh Pokétch](previews/bdsp-editor.png), [Kanto bag](previews/lgpe-editor.png) and [shiny checkboxes](previews/shiny-checkboxes.png).

To try the menus without connecting a bot, run `node tools/preview-portal.cjs` in the repository root and open the [local gallery](http://127.0.0.1:4173/previews/index.html). It uses sample data and cannot send trades.

</details>

## Getting started

> The [latest release](https://github.com/Daiivr/TradeDex/releases/latest) comes from `main` and may look different. The `feat/desktop-game-themes` branch includes both the desktop and portal designs.

1. **Install TradeDex.** [Build from source](#build-from-source) or use the published Windows x64 executable.
2. **Connect a console.** Open **Bots**, choose the game and routine, enter the Switch connection details and select **Add bot**.
3. **Choose how to accept trades.** Configure the [web portal](#local-control-panel-and-trade-portal), add a bot token and channel permissions in **Hub → Discord**, or set up [Twitch](#twitch-integration).
4. **Start the bot.** Select **Start** and check **Logs** for the connection. Test one request and follow its progress in the queue.

Set **Theme → Game** to match the desktop to **Bots → Game**. The portal follows the active game automatically. Changing games can stop running bots.

Use **EN** or **ES** in the title bar to switch between English and Spanish in the app and portal. See the [localization guide](docs/Localization.md) to contribute translations.

## Local control panel and Trade Portal

In **Hub → Web Server**, enable `EnableWebServer` and restart TradeDex. With the default port, you can open both pages on the host PC.

| Page | Local address | Who uses it |
| --- | --- | --- |
| Trade Portal | `http://localhost:8080/trade` | Trainers create requests, follow the queue and review trade history. |
| Control panel | `http://localhost:8080/` | Bot owners manage the service. Keep this page private. |

**Using Cloudflare Tunnel?** Follow the setup guide in [English](docs/Cloudflare-Tunnel-Trade-Portal.md) or [Spanish](docs/Cloudflare-Tunnel-Portal-de-Intercambios-ES.md). When upgrading, check the WAF exceptions for `/TradePortal.Regions.css` and the path prefixes `/portal-scenes/` and `/trade-icons/pkhex-25.12.21/`. Follow the guide’s full rule and asset checks. Keep the local preview server on port 4173 private.

[Game menus and controls](docs/Trade-Portal-Design.md) · [Windows setup](docs/TradeDex-Desktop.md) · [Phone layouts](previews/all-mobile.png)

## Build from source

On Windows x64, install Git and the .NET 10 SDK. For a fresh copy of this branch, run the following in PowerShell.

```powershell
git clone --branch feat/desktop-game-themes --single-branch https://github.com/Daiivr/TradeDex.git
Set-Location TradeDex
dotnet test SysBot.Tests/SysBot.Tests.csproj
dotnet publish SysBot.Pokemon.WinForms/SysBot.Pokemon.WinForms.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish/desktop
```

Open `publish/desktop` and run `TradeDex_<version>.exe`. Keep `PKHeX.Core.dll` and `PKHeX.Core.AutoMod.dll` beside it. The executable includes the web assets. When upgrading, back up your configuration, close TradeDex and replace the complete build.

## Discord commands

Start with `/trade` for a Showdown set or PKM file. Use `/queue status` to check your place and `/queue clear` to leave. The bot’s `/help` lists the commands available to your role.

For a guided build, choose the command for your game. TradeDex supports `/create-swsh`, `/create-sv`, `/create-bdsp`, `/create-pla`, `/create-lgpe` and `/create-plza`.

<details>
<summary><strong>Common Discord requests</strong></summary>

| Command | What it does |
| --- | --- |
| `/trade` | Queue a trade from a Showdown set or uploaded PKM file. |
| `/hidetrade` | Queue a trade without showing its details in the channel. |
| `/clone` | Clone the Pokémon you show during a Link Trade. |
| `/dump` | Read and send back the Pokémon you show during a Link Trade. |
| `/fixot` | Correct an advertised OT or nickname when possible. |
| `/egg` and `/itemtrade` | Request an egg or an item trade. |
| `/queue status` and `/queue clear` | Check your place or leave the queue. |
| `/batch trade` and `/batch zip` | Request multiple trades from sets or an archive. |
| `/wondercard list` and `/wondercard request` | Browse and request Wonder Card events. |
| `/events list` and `/events request` | Browse and request event files. |
| `/help` | See the complete command list, including owner-only tools. |

</details>

## Full command reference

Expand a category for slash commands, prefix aliases and examples. Some slash commands open a guided form. Available actions depend on the game, channel, queue and roles configured by the owner.

<details>
<summary><strong>Trades and Pokémon tools</strong></summary>

| Slash command | Prefix command / alias | Purpose |
| --- | --- | --- |
| `/trade` | `trade`, `t` | Trade from a Showdown set or PKM file. |
| `/hidetrade` | `hidetrade`, `ht` | Hide trade details from the public channel. |
| `/clone` | `clone`, `c` | Copy the Pokémon shown to the bot during a Link Trade. |
| `/dump` | `dump`, `d` | Send back the data of Pokémon shown during a Link Trade. |
| `/fixot` | `fixOT`, `fix`, `f` | Fix an advertised OT or nickname when possible. |
| `/egg` | `egg` | Trade an egg generated from a submitted set. |
| `/itemtrade` | `itemTrade`, `item`, `it` | Trade a Pokémon holding a requested item. |
| `/dittotrade` | `dittoTrade`, `ditto`, `dt` | Request a Ditto with chosen stats and other options. |
| `/mysteryegg` | `mysteryegg`, `me` | Request a random shiny egg. |
| `/mysterymon` | `mysterymon`, `mm` | Request a random Pokémon. |
| `/pokepaste` | `pokepaste`, `pp` | Generate a team from a PokéPaste URL. |
| `/convert` | `convert`, `showdown` | Convert a Showdown set to RegenTemplate format. |
| `/legalize` | `legalize`, `alm` | Attempt to legalize a PKM file. |
| `/validate`, `/verbose` | `validate`, `lc`, `verbose`, `lcv` | Check legality, with optional verbose output. |

</details>

<details>
<summary><strong>Batch, events, and file libraries</strong></summary>

| Slash command | Prefix command / alias | Purpose |
| --- | --- | --- |
| `/batch trade` | `batchTrade`, `bt` | Trade multiple Showdown sets separated by `---`. |
| `/batch zip` | `batchTradeZip`, `btz` | Trade files from a ZIP, RAR, or 7z archive. |
| `/batch mysterymon`, `/batch mysteryegg` | `batchTradeMysteryMon`, `batchTradeMysteryEgg` | Queue multiple mystery trades. |
| `/batch item` | `itemBatchTrade`, `ibt` | Repeat an item trade. |
| `/texttrade upload`, `/texttrade view`, `/texttrade trade` | `textTrade`, `textView` | Upload, inspect, and trade from a text-based set list. |
| `/wondercard list`, `/wondercard request`, `/wondercard download` | `specialRequest`, `sr`, `getEvent` | Browse, request, or download Wonder Card events. |
| `/events list`, `/events request` | `listEvents`, `eventRequest` | Browse and request event files. |
| `/battleready list`, `/battleready request` | `battleReadyList`, `battleReadyRequest` | Browse and request battle-ready files. |
| `/homeready list`, `/homeready request` | `homeReadylist`, `homeReadyRequest` | Browse and request HOME-ready files. |

</details>

<details>
<summary><strong>Queue, profile, and trade codes</strong></summary>

| Slash command | Prefix command / alias | Purpose |
| --- | --- | --- |
| `/queue status` | `queueStatus`, `qs` | Check your queue position. |
| `/queue clear` | `queueClear`, `qc` | Leave your current queue. |
| `/changetradecode` | `changeTradeCode`, `ctc` | Set a stored eight-digit Link Trade Code. |
| `/deletetradecode` | `deleteTradeCode`, `dtc` | Remove your stored code so the next trade can assign another. |
| `/myinfo` | `profile`, `tp` | View your trainer profile, trade count, and medals. |
| `/help`, `/info` | `help`, `info` | Show commands or bot information. |

</details>

<details>
<summary><strong>Owner and moderator prefix commands</strong></summary>

These management commands use the configured prefix. Check the owner, sudo, role and channel settings before using them.

| Area | Commands | Purpose |
| --- | --- | --- |
| Queue management | `queueClearAll`, `queueClearUser`, `queueToggle`, `queueList` | Clear, pause, or inspect queues. |
| Queue lists | `tradeList`, `fixOTList`, `cloneList`, `dumpList`, `seedList` | Inspect users waiting for each routine. |
| Bot lifecycle | `botStart`, `botStop`, `botIdle`, `botChange`, `botRestart`, `kill` | Start, stop, pause, change routine, restart, or shut down bots. |
| Bot information | `botStatus`, `status`, `ping` | Check bot state, environment, and responsiveness. |
| Access | `addSudo`, `removeSudo`, `blacklist`, `unblacklist`, `blacklistId`, `unBlacklistId` | Manage privileged users and Discord blocklists. |
| Server restrictions | `blacklistServer`, `unblacklistServer`, `listGuilds`, `leave`, `leaveGuild`, `leaveAll` | Restrict or leave Discord servers. |
| Trade restrictions | `banTrade`, `banID`, `unbanID`, `bannedIDComment`, `bannedIDSummary` | Manage trade bans and review their reasons. |
| Echo and logging | `announce`, `dm`, `addEmbedChannel`, `echoInfo`, `echoClear`, `echoClearAll`, `logHere`, `logClear`, `logClearAll`, `logInfo` | Send announcements and configure log/echo channels. |
| Switch controls | `click`, `setStick`, `setScreenOn`, `setScreenOff`, `peek`, `video` | Send controller input or capture the console screen. |
| Streaming and remote control | `startSysdvr`, `sysDvr`, `startController` | Launch or explain connected streaming/control tools. |

For example, `botChange <routine>` changes the bot's routine, `queueClearUser @user` removes a user, and `announce <message>` sends an owner announcement. Use the in-bot help and your configuration to confirm syntax before running a management command.

</details>

<details>
<summary><strong>All prefix commands, examples and permissions</strong></summary>

### Basic Commands

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `trade` | t | Trade a Pokémon from Showdown Set or PKM file. | `trade <Showdown Format>` or `<upload pkm>` | Everyone |
| `trade true` | t true | Trade a Pokémon from a PKM file, without AutoOT | `trade true <upload pkm>` | Everyone |
| `tradeUser` | tu, tradeOther | Trade the mentioned user the attached file. | `tradeuser @user` | Everyone |
| `hidetrade` | ht | Same as trade, but hides the embed. | `hidetrade <Showdown Format>` | Everyone |
| `clone` | c | Clone the Pokémon you show via Link Trade. | `clone` | Everyone |
| `dump` | d | Dump the Pokémon you show via Link Trade. | `dump` | Everyone |
| `egg` | Egg | Trade an egg via provided Pokémon set. | `egg <Showdown Format>` | Everyone |
| `seed` | checkMySeed, checkSeed, seedCheck, s, sc | Check a Pokémon seed. | `seedCheck` | Everyone |
| `itemTrade` | it, item | Trade a Pokémon holding a requested item. | `it <Leftovers>` | Everyone |
| `fixOT` | fix, f | Fix OT and Nickname of a Pokémon if an advert is detected. | `fixOT` | Everyone |
| `convert` | showdown | Convert a Showdown Set to RegenTemplate. | `convert <set>` | Everyone |
| `legalize` | alm | Attempt to legalize PKM data. | `legalize <pkm>` | Everyone |
| `validate` | lc, check, verify | Verify PKM legality. | `validate <pkm>` | Everyone |
| `verbose` | lcv | Verify PKM legality with verbose output. | `verbose <pkm>` | Everyone |
| `findFrame` | ff, GetFrameData | Prints next shiny frame from seed. | `findFrame <seed>` | Everyone |
| `deleteTradeCode` | dtc | Deletes the stored Link Trade Code for the user. | `dtc` | Everyone |
| `changeTradeCode` | ctc | Change your stored Link Trade Code. | `ctc 12345678` | Everyone |

### Advanced Trade Features

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `textTrade` | tt, text | Upload a .txt/.csv/.rtf/.pdf of Showdown sets for batch trading. | `tt <upload .txt/.csv file>` | Everyone |
| `textView` | tv | View a specific Pokémon from your pending TextTrade file. | `tv 2` | Everyone |
| `listEvents` | le | Lists available event files via DM. | `le <species> <page2>` | Everyone |
| `eventRequest` | er | Downloads event attachments and adds to trade queue. | `eventRequest <file>` | Everyone |
| `battleReadyList` | brl | Lists available battle-ready files via DM. | `brl <species> <page2>` | Everyone |
| `battleReadyRequest` | br, brr | Downloads battle-ready attachments and adds to trade queue. | `battleReadyRequest <file>` | Everyone |
| `pokepaste` | pp, Pokepaste, PP | Generates a team from a PokePaste URL. | `pp <URL>` | Everyone |
| `dittoTrade` | dt, ditto | Trade a Ditto with requested stats, language, and nature. | `dt <IVs> <Language> <Nature> <Shiny> <OT/TID/SID/OTGender> <OriginGame>` | Everyone |
| `mysteryegg` | me | Get a random shiny 6IV egg. | `mysteryegg` | Everyone |
| `mysterymon` | mm, mystery, surprise | Get a fully random Pokémon. | `mysterymon` | Everyone |
| `randomTeam` | rt, RandomTeam, Rt | Generates a random team. | `randomTeam` | Everyone |
| `homeReady` | hr | Displays instructions for HOME-ready trading. | `homeReady` | Everyone |
| `homeReadyRequest` | hrr | Downloads HOME-ready files and adds to trade queue. | `homeReadyRequest <number>` | Everyone |
| `homeReadylist` | hrl | Lists available HOME-ready files. | `homeReadylist` | Everyone |
| `specialRequest` | sr, srp | Lists Wondercard events or requests specific ones. | `srp <game> <page2>` | Everyone |
| `getEvent` | ge, gep | Downloads the requested event as a PKM file. | `getEvent <eventID>` | Everyone |

### Batch Trading

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `batchTrade` | bt | Trade multiple Pokémon (max 6) from a list. | `bt <Set1> --- <Set2>` | Everyone |
| `batchTradeZip` | btz | Trade multiple Pokémon from a ZIP/RAR/7z file. | `btz <file.7z>` | Everyone |
| `batchInfo` | bei | Get info about a batch property. | `batchInfo <prop>` | Everyone |
| `batchValidate` | bev | Validate a batch property. | `batchValidate <prop>` | Everyone |
| `batchTradeMysteryMon` | btmm | Trade multiple Mystery Pokémon. | `btmm <number>` | Everyone |
| `batchTradeMysteryEgg` | btme | Trade multiple Mystery eggs. | `btme <number>` | Everyone |
| `itemBatchTrade` | ibt | Trade a specific item multiple times. | `ibt <item name> <number>` | Everyone |

### Queue Management

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `queueMode` | qm | Change queue control (manual/threshold/interval). | `qm manual` | Everyone |
| `queueClearAll` | qca, tca | Clear all users from all queues. | `qca` | Sudo, Owner |
| `queueClear` | qc, tc | Remove yourself from the queue. | `qc` | Everyone |
| `queueClearUser` | qcu, tcu | Clear a specified user (sudo required). | `qcu @user` | Sudo, Owner |
| `queueStatus` | qs, ts | Check your position in the queue. | `qs` | Everyone |
| `queueToggle` | qt | Enable/disable queue joining. | `qt` | Sudo, Owner |
| `queueList` | ql | DM the full queue list. | `ql` | Sudo, Owner |
| `tradeList` | tl | Show users currently in trade queue. | `tl` | Sudo, Owner |
| `fixOTList` | fl, fq | Prints the users in the FixOT queue. | `fixOTList` | Sudo, Owner |
| `cloneList` | cl, cq | Prints the users in the Clone queue. | `cloneList` | Sudo, Owner |
| `dumplist` | dl, dq | Prints the users in the Dump queue. | `dumplist` | Sudo, Owner |
| `seedList` | sl, scq, seedCheckQueue, seedQueue, seedList | Show seed check queue users. | `seedList` | Sudo, Owner |

### Admin Tools

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `addSudo` | — | Add a user to global sudo. | `addSudo <ID>` | Owner |
| `removeSudo` | — | Remove a user from global sudo. | `removeSudo <ID>` | Owner |
| `blacklistServer` | bls | Adds a server ID to the server blacklist. | `blacklistServer <ID>` | Sudo, Owner |
| `unblacklistServer` | ubls | Removes a server ID from the server blacklist. | `unblacklistServer <ID>` | Sudo, Owner |
| `blacklist` | — | Blacklist a Discord user. | `blacklist @user` | Sudo, Owner |
| `unblacklist` | — | Remove a user from blacklist. | `unblacklist @user` | Sudo, Owner |
| `blacklistId` | — | Blacklist Discord user IDs. | `blacklistId <ID>` | Sudo, Owner |
| `unBlacklistId` | — | Unblacklist Discord user IDs. | `unBlacklistId <ID>` | Sudo, Owner |
| `blacklistComment` | — | Adds comment for blacklisted user. | `blacklistcomment <ID> <msg>` | Sudo, Owner |
| `banTrade` | bant | Ban a user from trading with reason. | `bant @user <reason>` | Sudo, Owner |
| `banID` | — | Ban an online user ID. | `banID <ID>` | Sudo, Owner |
| `unbanID` | — | Unban an online user ID. | `unbanID <ID>` | Sudo, Owner |
| `bannedIDComment` | — | Adds a comment for banned ID. | `bannedIDcomment <ID> <msg>` | Sudo, Owner |
| `bannedIDSummary` | printBannedID, bannedIDPrint | Show list of banned IDs. | `bannedIDSummary` | Sudo, Owner |
| `blacklistSummary` | printBlacklist, blacklistPrint | Show list of blacklisted users. | `blacklistSummary` | Sudo, Owner |

### Switch Control

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `click` | — | Click a button on the Switch. | `click <IP> <Button>` | Sudo, Owner |
| `setStick` | — | Move stick to coordinates. | `setStick <IP> <Coords>` | Sudo, Owner |
| `setScreenOn` | screenOn, scrOn | Turn on screen. | `setScreenOn` | Sudo, Owner |
| `setScreenOff` | screenOff, scrOff | Turn off screen. | `setScreenOff` | Sudo, Owner |
| `setScreenOnAll` | screenOnAll, scrOnAll | Turn on screen for all bots. | `setScreenOnAll` | Sudo, Owner |
| `setScreenOffAll` | screenOffAll, scrOffAll | Turn off screen for all bots. | `setScreenOffAll` | Sudo, Owner |
| `peek` | repeek | Take and send a screenshot. | `peek` | Sudo, Owner |
| `video` | Video | Record a GIF from the Switch. | `video` | Sudo, Owner |
| `startSysdvr` | dvrstart, startdvr, sysdvrstart, dvr, stream | Start SysDVR streaming. | `startSysdvr` | Owner |
| `sysDvr` | — | Show instructions for SysDVR. | `sysDvr` | Owner |
| `startController` | controllerstart, startcontrol, controlstart, startremote, remotestart, sbr, controller | Start Switch Remote controller. | `startController` | Owner |

### Bot Management

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `ping` | — | Ping the bot to check if it's running. | `ping` | Sudo, Owner |
| `help` | — | Show all commands. | `help` | Everyone |
| `info` | about, whoami, owner, bot | Show bot information. | `info` | Everyone |
| `botStatus` | — | Get bot status via logs. | `botStatus` | Sudo, Owner |
| `botStart` | — | Start the bot. | `botStart` | Sudo, Owner |
| `botStop` | — | Stop the bot. | `botStop` | Sudo, Owner |
| `botIdle` | botPause, idle | Pause the bot. | `botIdle` | Sudo, Owner |
| `botChange` | — | Change the bot routine. | `botChange <FlexTrade>` | Sudo, Owner |
| `botRestart` | — | Restart the bot(s). | `botRestart` | Sudo, Owner |
| `status` | stats | Get the bot environment status. | `status` | Sudo, Owner |
| `kill` | shutdown | Shutdown the bot. | `kill` | Owner |

### Echo & Logging

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `announce` | Announce | Send an announcement to Echo channels. | `announce <msg>` | Owner |
| `dm` | - | Send a DM to a user as the bot. | `dm @user <msg>` | Owner |
| `addEmbedChannel` | aec | Assign a channel for bot embeds. | `addEmbedChannel #channel` | Sudo, Owner |
| `echoInfo` | — | Dump echo message settings. | `echoInfo` | Sudo, Owner |
| `echoClear` | rec | Clear echo settings for current channel. | `echoClear` | Sudo, Owner |
| `echoClearAll` | raec | Clear echo settings from all channels. | `echoClearAll` | Sudo, Owner |
| `logHere` | — | Log to current channel. | `logHere` | Sudo, Owner |
| `logClearAll` | — | Clear all log settings. | `logClearAll` | Sudo, Owner |
| `logClear` | — | Clear log settings for current channel. | `logClear` | Sudo, Owner |
| `logInfo` | — | Dump logging settings. | `logInfo` | Sudo, Owner |

### Permissions & Guild

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `listGuilds` | lg, servers, listservers | List all guilds the bot is in. | `listGuilds` | Sudo, Owner |
| `leave` | bye | Leave current server. | `leave` | Sudo, Owner |
| `leaveGuild` | lg | Leave a guild by ID. | `leaveGuild <ID>` | Sudo, Owner |
| `leaveAll` | — | Leave all servers. | `leaveAll` | Sudo, Owner |

### Misc & Fun

| Command | Aliases | Summary | Example | Permission |
|---------|---------|---------|---------|------------|
| `joke` | lol, insult | Tell a random joke. | `joke` | Everyone |
| `hello` | hi, hey, yo | Say hello to the bot. | `hello` | Everyone |
| `profile` | tp | View your profile, badges, trades, trainer info, and Ping Pong stats. | `profile` | Everyone |

</details>

## How trading works

<details>
<summary><strong>Trainer details, link codes, medals and file handling</strong></summary>

### AutoOT and trainer details

When AutoOT is enabled, TradeDex can apply trainer information from the connected save during a trade. Requests can also carry explicit trainer information where the command and legality settings allow it. If you need to preserve the trainer details already inside an uploaded PKM file, use the trade option that disables AutoOT. The exact result depends on the Pokémon's legality and game-specific restrictions.

### Personal Link Trade Codes

TradeDex can remember a user's Link Trade Code between requests. Use `/changetradecode` to choose an eight-digit code or `/deletetradecode` to remove it. The prefix equivalents are `ctc 12345678` and `dtc`. Whether codes are stored is configurable by the bot owner.

### Queues, progress, and medals

Trade requests enter game-appropriate queues. Users can check their position or leave a queue, while moderators can manage queues and bot availability. Completed trades contribute to the user's profile, level, achievements, and milestone medals. The first medal is awarded after one trade, with additional trade-count milestones beginning at 50. Use `/myinfo` or the prefix `profile` command to see your progress.

### DM forwarding and trade files

Owners can set `UserDMsToBotForwarder` under Hub → Discord to forward non-command DMs sent to the bot, including attachments, to a chosen channel. Restart the bot after changing that setting, and consider the privacy expectations of your community before enabling it. Event, battle-ready, and HOME-ready file libraries are served from folders configured by the owner. A PKM filename ending in an eight-digit code, such as `Great Tusk-Tera(Steel)-03760382.pk9`, can provide a trade code for that request.

</details>

## Showdown and batch-command options

<details>
<summary><strong>Set fields, stat presets and characteristics</strong></summary>

TradeDex accepts Showdown sets and normalizes a number of batch-editor properties into readable set lines. These are useful when a request needs more than species, moves, and held item. Support varies by game and by what PKHeX can generate legally.

| Batch-editor input | Readable set field | Notes |
| --- | --- | --- |
| `.Scale=` | `Scale:` or `Size:` | Size keywords or a numeric value. |
| `.WeightScalar=` / `.HeightScalar=` | `Weight:` / `Height:` | Size keywords or numeric values. |
| `.OriginalTrainerFriendship=` / `.HandlingTrainerFriendship=` | `OT Friendship:` / `HT Friendship:` | Friendship values. |
| `.MetDate=` / `.MetLocation=` | `Met Date:` / `Met Location:` | Date and location, including supported numeric location IDs. |
| `.StatNature=` | `Stat Nature:` | Nature used for the Pokémon's effective stats. |
| `~=Version=` | `Game:` or `Version:` | Origin game name or abbreviation. |
| `.HyperTrainFlags=` / `.HT_[STAT]=` | `HyperTrain:` / `HT:` | Hyper Training flags by stat. |
| `.Moves=` / `.RelearnMoves=` | `Moves:` / `Relearn Moves:` | Move requests, including supported random/all options. |
| `.Ribbons=` / `.Ribbon[name]=True` | `Ribbons:` / `Ribbon:` | Ribbon requests. |
| `.RibbonMark[mark]=True` | `Mark:` | Mark name without spaces. |
| `.SetEVs=` / `.SetIVs=` / `.GV_[STAT]=` | `Set EVs:` / `Set IVs:` / `GVs:` | Stat presets or per-stat values where supported. |
| `.Marking[type]=` / `.Characteristic=` | `Markings:` / `Characteristic:` | Marking colors and characteristic text. |
| `.Nickname=` | `Nickname:` | Custom nickname or a supported suggestion. |
| `.MoveX_PP=` / `.MoveX_PPUps=` | `PPUps:` | PP-up settings for moves. |

These lines can accompany a normal Pokémon set.

```text
Set EVs: Suggest
Set IVs: 5IV
Scale: XL
Met Location: 30024
Game: PLA
Moves: Random
Relearn Moves: All
GVs: 7 HP / 7 Atk / 7 Def / 7 SpA / 7 SpD / 7 Spe
```

The [batch normalizer](SysBot.Pokemon/Helpers/BatchCommandNormalizer.cs) contains the exact parsing rules. For location IDs, the existing [game-location reference](https://pastebin.com/NBu14c6q) can help when a name is not recognized.

### Characteristic reference

A Pokémon’s characteristic depends on its IVs and other internal values. Use these names when constructing a set.

| Stat | Characteristic names |
| --- | --- |
| HP | Likes to eat · Takes plenty of siestas · Scatters things often · Likes to relax · Nods off a lot |
| Attack | Proud of its power · Likes to thrash about · A little quick tempered · Quick tempered · Likes to fight |
| Defense | Sturdy body · Capable of taking hits · Highly persistent · Good endurance · Good perseverance |
| Special Attack | Highly curious · Mischievous · Thoroughly cunning · Often lost in thought · Very finicky |
| Special Defense | Strong willed · Somewhat vain · Strongly defiant · Hates to lose · Somewhat stubborn |
| Speed | Likes to run · Alert to sounds · Impetuous and silly · Somewhat of a clown · Quick to flee |

</details>

## Twitch integration

Trainers can request one Pokémon at a time through Twitch chat. They send their eight-digit link code by private whisper. For Let’s Go pictocodes, use Discord or the Trade Portal.

<details>
<summary><strong>Twitch setup, chat commands and whisper delivery</strong></summary>

Configure **Hub → Twitch** with your bot account's `Username`, the target `Channel`, and a **user** OAuth access token with `user:read:chat`, `user:write:chat` and `user:manage:whispers` scopes. An old IRC-only token will need to be reauthorized. Do not share tokens or commit your configuration. You can leave the client secret blank. When you start TradeDex, check the log for chat and whisper connections. Twitch uses EventSub and the Helix APIs ([Twitch documentation](https://dev.twitch.tv/docs/chat/whispers/)).

- In chat, type `$trade <Showdown set>` (replace `$` if you chose a different prefix). The bot prepares a temporary request.
- Whisper your eight-digit link code directly to the bot within two minutes, for example `1234 5678`. Only a valid private code advances the request to the queue. Never post your code in public chat.
- `$queue` (`$ts`, `$cola`) checks status and estimated wait. `$cancel` (`$tc`, `$cancelar`) clears a pending or queued request. Whisper `$code` (`$código`) to retrieve your code. The private code handshake works even if optional whisper commands are disabled.
- All built-in Twitch chat/whisper responses, queue positions, and trade start/search/cancel/finish notifications use the application's current English or Spanish language. The language can change without reconnecting the bot. Custom tutorial/countdown text is sent as configured. Showdown sets use their standard English syntax.
- Subscribers, channel broadcasters, and configured sudo users receive favored queue priority without bypassing TradeDex's duplicate and capacity checks. Public requests receive a queue confirmation in chat. Requests started privately receive queue confirmation only by whisper. Later notifications follow the configured destinations, but the bot never posts a private link code in chat.
- Admin commands `$tca`, `$pr`, `$pc`, `$tt` and `$tcu` follow the upstream SysBot command model and are limited to the channel broadcaster or configured sudo users. An accepted replacement request replaces the user's previous *pending* request, never an already queued trade.
- Twitch numeric-code trades are not available in Let's Go (which uses pictocodes). Use the existing Discord or Trade Portal workflow for that game. If chat or whisper delivery is restricted by Twitch, check the token scopes, the bot's account verification and whisper settings. TradeDex does not fall back to posting a private message publicly.

The integration was reviewed against [upstream SysBot.NET](https://github.com/kwsch/SysBot.NET) at commit `0f2a11d`. TradeDex preserves the upstream trade/whisper handshake, command permissions, queue status/ETA, and distribution countdown, but uses the current Twitch APIs and does not automatically broadcast all application echo messages or bypass queue guards.

</details>

## Project roots and credits

TradeDex builds on the work of the Pokémon bot and legality-tool communities, including [SysBot.NET](https://github.com/kwsch/SysBot.NET), [PokeBot](https://github.com/hexbyt3/PokeBot), [PKHeX](https://github.com/kwsch/PKHeX), and Auto Legality Mod. Thank you to their authors and contributors.

This repository is distributed under the [GNU Affero General Public License v3.0](LICENSE). The Pokémon name and related game assets belong to their respective owners.

TradeDex is an independent fan project. Nintendo and The Pokémon Company have no affiliation with it. [Artwork sources](docs/Trade-Portal-Design.md#references-and-artwork-provenance) · [Release workflow](.github/workflows/release.yml) · [Back to gallery](#game-gallery)
