# Portal artwork

Original PKHeX artwork, from [PKHeX 25.12.21](https://github.com/kwsch/PKHeX/tree/31edf20c87a12484024756ef330c34bc2de4eff5) (Kaphotics and contributors, GPL-3.0; see PKHeX-LICENSE.txt). Pokémon artwork and trademarks belong to their respective owners.

- Standard and Stellar types: `PKHeX.Drawing.Misc/Resources/img/types/square/type_icon_*.png`.
- Tera types: `PKHeX.Drawing.Misc/Resources/img/types/gem/gem_*.png`.
- Gender: `PKHeX.WinForms/Resources/img/Accents/gender_*.png`.
- Capture balls, shiny/square shiny, Alpha, Gigantamax: original PNG resource bytes from the repository's pinned `SysBot.Pokemon.WinForms/deps/PKHeX.Drawing.PokeSprite.dll` (resources `_ball1`–`_ball37`, `rare_icon`, `rare_icon_2`, `alpha`, `dyna`).

The JSON pack contains the unchanged PNG bytes encoded as base64. It is embedded in the bot and served as same-origin, versioned PNG URLs; no downloads or bitmap decoding are needed at runtime. For an updated PKHeX dependency, regenerate with `python tools/generate-portal-icons.py /path/to/matching/PKHeX/checkout`, update the resource version, and run the tests. Do not substitute unverified icon IDs.
