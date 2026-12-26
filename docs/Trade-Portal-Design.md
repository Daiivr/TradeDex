# TradeDex game menus

The trade portal reads the game from the bot status API. Players choose trade types within that game. Selecting a game in the local gallery changes only the sample data.

[Compare the six web menus with their Windows themes](../README.md#game-gallery) · [Mobile previews](../previews/all-mobile.png)

## Six ways to start a trade

- **Scarlet and Violet** opens the [Poké Portal](https://twinfinite.net/guides/how-trade-with-friends-pokemon-scarlet-violet/). Pick a command on the left to update the link panel. On phones, swipe the command strip.
- **Sword and Shield** puts the [circular command grid](https://archives.bulbagarden.net/wiki/File%3ASwSh_Menu.png) beside a [League Card](https://swordshield.pokemon.com/en-us/gameplay/league-card/). The jersey number shows the trainer’s trade count. The editor has a vertical category menu and a stadium backdrop.
- **Brilliant Diamond and Shining Pearl** places [eight apps](https://diamondpearl.pokemon.com/en-us/shop/shaymin/) over the Sinnoh map. The Union Room opens a Pokétch display, with the selected Pokémon on its LCD. Two extra apps open history and help.
- **Legends Arceus** opens a [field journal](https://www.nintendo.com/au/news-and-articles/prepare-for-your-pokemon-legends-arceus-adventure-with-these-newcomer-tips/). Select the trade above the book. Use the ribbon tabs to change the notes on the right page. On phones, the binding runs horizontally.
- **Let’s Go** puts [the partner above the commands](https://archives.bulbagarden.net/wiki/File%3ALet%27s_Go_Pikachu_Menu.png). Choosing a trade opens a bag beside the partner.
- **Legends Z-A** shows the [street menu and party list](https://gamewave.fr/pokemon-legends-z-a/pokemon-legends-z-a-cadeau-mystere-liste-et-comment-en-obtenir/) together with the Pokémon in the middle.

Use arrow keys to move between trade icons and Enter to choose one. In Galar, Sinnoh and Kanto the Menu button returns to the launcher. Escape also works when focus is outside a text or selection field. Returning to the same trade keeps the draft.

## Choice menus

[Preview the dropdowns](http://127.0.0.1:4173/previews/training.html?mode=SWSH&view=moves&lang=es) with the local server. Searchable fields accept localized display names and the matching Showdown spelling. Arrow keys move the highlight, Enter confirms it, and Escape dismisses the menu. The list adds more items as you scroll. Existing game restrictions, automatic defaults and trade validation still use the original control values.

## Training controls

Drag an IV thumb, type a number or press the arrows. Holding an arrow repeats the change. A hollow thumb marks an automatic value. The left endpoint sets an explicit zero. Delete or Backspace on a slider restores automatic selection. The Base column always shows the species' original stats. The last column follows the current game, including effort levels in Hisui and awakening values in Kanto.

[Try the controls](http://127.0.0.1:4173/previews/training.html?mode=PLZA) with the local preview server. The selector in this preview belongs to the gallery. The live app still follows the connected bot. Short menu and tab transitions follow the device’s reduced-motion preference.

## Following a trade

After joining the queue, players can check progress, copy the link code and cancel from the same panel. Let's Go displays pictocodes. The Poké Portal prompt appears only for Scarlet and Violet. When the trade ends, select **Request another trade** to return to the editor.

## Local preview

From the extracted project directory run `node tools/preview-portal.cjs` and open [the gallery](http://127.0.0.1:4173/previews/index.html). The server binds to localhost and simulates a trainer and a one-species catalog for each game. No Discord or bot connection is made. Trade submissions return a preview-only message.

Open `previews/index.html` directly for offline screenshots. Links with an arrow require the preview server. To repeat the browser checks, install Playwright or set `PLAYWRIGHT_MODULE` and `CHROMIUM_PATH` to local installations. Start the preview server, then run `node tools/check-portal-design.cjs`. Set `PORTAL_SCREENSHOTS` to a separate folder to keep the gallery screenshots unchanged. If port 4173 is busy, set `PORTAL_PREVIEW_PORT` to the same available port for both commands.

## Implementation

The game templates in `TradePortal.html` move the existing controls into different positions. `TradePortal.js` handles mode changes and navigation. `TradePortal.Regions.css` defines the menus above the existing base styles. `BotServer.cs` serves embedded resources, including the local fonts and art.

## Publishing with Cloudflare Tunnel

Build the WinForms project from `feat/desktop-game-themes` and restart TradeDex with the updated executable. Route the public hostname to the local TradeDex service (by default `http://localhost:8080`). Leave the tunnel path empty and keep the gallery on port 4173 private.

The portal’s WAF Block rule needs exceptions for `/TradePortal.Regions.css`, `/portal-scenes/` and `/trade-icons/pkhex-25.12.21/`. The latter two are path prefixes. Follow the [English guide](Cloudflare-Tunnel-Trade-Portal.md) or [Spanish guide](Cloudflare-Tunnel-Portal-de-Intercambios-ES.md) to protect admin routes and verify each resource.

Compare the [desktop](../previews/all-regions.png) and [mobile](../previews/all-mobile.png) samples with the live game reported by `/api/trade/status`. Bot language, available routines and Discord permissions determine which actions players see. The live catalog and HOME sprites may differ from the sample data.

## References and artwork provenance

The game screenshots and maps are existing Pokémon/Nintendo artwork. They are included as visual context for this fan-made portal, not as original TradeDex artwork. The existing disclaimer remains in the interface.

| Region | Research and visual reference | Included scene |
| --- | --- | --- |
| Paldea | [Official Scarlet/Violet site](https://scarletviolet.pokemon.com/en-us/), [official Pokédex imagery](https://www.pokemon.co.jp/ex/sv/ja/features/220803_01/) | [Mesagoza landscape](https://scarletviolet.pokemon.com/_images/home/world-evolved-background.jpg) |
| Galar | [Official Galar region](https://swordshield.pokemon.com/en-us/story/the-galar-region/), [League Card design](https://swordshield.pokemon.com/en-us/gameplay/league-card/) | [Galar screenshot](https://swordshield.pokemon.com/assets/img/screenshots/6_05_people_1_2x.jpg) |
| Sinnoh | [Official Brilliant Diamond/Shining Pearl story](https://diamondpearl.pokemon.com/en-us/story/) | [Sinnoh map](https://diamondpearl.pokemon.com/assets/story/map.jpg) |
| Hisui | [Official Arceus story](https://legends.arceus.pokemon.com/en-gb/story/), [official Japanese landscape reference](https://www.pokemon.co.jp/ex/legends_arceus/ja/story/210818_01/) | [Hisui landscape](https://www.pokemon.co.jp/ex/legends_arceus/assets/img/pages/story/210818_01/img_02.jpg) |
| Kanto | [Nintendo Let's Go page](https://www.nintendo.com/au/games/nintendo-switch/pokemon-lets-go-pikachu/) | [Nintendo Kanto map](https://assets.nintendo.eu/image/upload/f_auto/q_auto/v1625797990/NAL/Software%20Nintendo%20Switch/Pok%C3%A9mon%3A%20Let%27s%20Go%20Pikachu%21%20%2B%20Eevee%21/CI_NSwitch_PokemonLetsGoPikachuPokemonLetsGoEevee_01_Map.jpg) |
| Lumiose | [Official Lumiose City](https://legends.pokemon.com/en-us/story-world/lumiose-city) | [Lumiose street](https://legends.pokemon.com/images/pages/story-map/map-story-img-1-2x.jpg) |

Game wordmarks were already supplied in the branch. The six menu illustrations and sample portraits come from [PokeAPI's official-artwork sprite collection](https://github.com/PokeAPI/sprites/tree/master/sprites/pokemon/other/official-artwork). The selected Pokémon uses the live catalog. The six illustrations are also bundled in the app for menus, login and empty drafts. The Paldea and Galar photographs from earlier design work remain in the resources. The menus use custom globe and stadium graphics.

Outfit, Fraunces and Barlow Condensed are served locally as WOFF2. Their SIL Open Font License files are in `docs/font-licenses/`. Sources are the [Google Fonts repository](https://github.com/google/fonts).

## Verification

- WinForms .NET 10 build succeeds (existing project warnings remain).
- 20 existing JavaScript portal tests pass.
- 75 portal and resource-localization .NET tests pass.
- Chromium checks cover all six games in English and Spanish at widths from 320 to 1440 px. They exercise the builder, alternate trades, signed-out screens, popovers, history search, queue updates and cancellation.
- The motion check pauses tab changes at 65 and 155 ms to verify both slanted Galar edges, then switches tabs rapidly. The other layout checks run with reduced motion.
- Browser checks use sample data. Live Discord login and Switch trading were not tested.
