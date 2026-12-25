# Localization architecture

TradeDex uses native .NET resources for built-in English and Spanish text. It retains the application's existing language selection, `AppLocalization.Get(...)`, `AppLocalization.Format(...)`, Discord message icon customization, and `LanguageChanged` event, so callers do not need different localization systems for desktop, Discord, Twitch or console.

## Resource catalogs

Most source catalogs live in `SysBot.Pokemon/Localization/Resources`. The neutral `.resx` files are English and `.es.resx` files are Spanish. The SDK compiles the resource files, with Spanish in the `es` satellite assembly. The `ResourceManager` resolves the chosen language and falls back to English for a missing keyed translation. The existing key constants still work; there is no runtime need to open XML files or install a localization package.

- `Common`, `Desktop`, `Discord`, `Twitch`, `Logs`: semantic application-message keys, e.g. `Twitch.ConnectedChat`.
- `UserMessages`: static and formatted trade notifications, embeds, settings labels/descriptions, application logs and dialogs. The keys are declared in `UserMessageKeys`.
- `SysBot.Base/Localization/Resources/Messages`: connection/console messages using `BaseText` and `BaseMessageKeys`; the application language provider keeps these synchronized with the bot.
- `CommandSummaries`: original command summary text paired with Spanish translations (the exact case of the original summary matters).
- `Settings`: property-grid text, curated settings names and historical fallback rules, with the original ordering and override priority.
- `TradePortal`: semantic browser UI keys, with named formatting placeholders.
- `BotControlPanel`: historical case-sensitive English label to Spanish translation pairs.
- `LegacyRules`: historical log/message translation rules. These are intentionally retained as a compatibility adapter for older callers that emit an already-formatted sentence. The new direct-key path does not run them. New messages must use stable keys and format the localized template before inserting user data.

The indexed rule catalogs use matching resource IDs on both language files; do not rename one side without the other. The order encoded in the ID is significant for legacy prefix/fragment rules. If a new feature needs a translation, prefer a new semantic key in the appropriate message catalog instead of adding a fragment to the compatibility rules.

## Add or edit a message

1. Select the appropriate catalog and add the same stable key to its neutral and Spanish resource files. The key prefix determines the catalog (`Discord…`, `Twitch.…`, `Log…`, desktop UI prefixes, `User.` for `UserMessages`, otherwise `Common`).
2. Add a matching constant to `LocalizationKeys` (or `TwitchLocalizationKeys`, or `UserMessageKeys` for the `UserMessages` catalog). The constants remain a stable caller API. A unit test checks their exact membership in both languages.
3. For a static message, use `AppLocalization.Get(LocalizationKeys.SomeKey)`. For formatting, use `AppLocalization.Format(LocalizationKeys.SomeKey, value)`. The format method captures the selected language and culture together, and the translated sentence can reorder the arguments. Do not translate usernames, Pokémon nicknames, URLs, tokens, or private trade codes as part of a completed sentence.
4. Keep the same required format argument indexes in both translations, e.g. `{0}` and `{1}`. Translators may repeat or rearrange them when grammar requires it. Portal strings use named placeholders such as `{name}` instead; keep those names identical in both languages.
5. Run `dotnet test SysBot.Tests/SysBot.Tests.csproj`. The tests check declared keys, both resource sets, positional/named formatting, language selection and case-sensitive web/summary keys.

## Browser UI

Both bundled JavaScript templates have localization markers. `WebLocalization` serializes the resource-backed dictionaries to JSON; `BotServer` substitutes the dictionaries into the served scripts. Both languages are available together so the existing browser language selection still works. The server's asset hash now includes the actual rendered scripts (and the control-panel assets), so a translation-only change invalidates the cached bundle. Do not recreate separate JavaScript translation dictionaries. Static control-panel `t(...)` calls now use resource IDs. Legacy English labels in the HTML and regex-based translations for incoming server messages remain compatible.

## Compatibility and migration verification

This migration began from the Twitch integration review branch. We exported the baseline runtime tables before replacing their storage and compared all 26 original effective C# tables after migrating, including legacy rules in their original order, both language dictionaries, command summaries, and settings override priority. All 1,096 message keys per language matched; so did 180 command summaries, the 131 Trade Portal keys per language, and 180 case-sensitive control-panel translations. The two original case variants (`Nature`/`nature`, `Update complete!`/`Update Complete!`) use paired resource IDs so the resource compiler cannot silently ignore a case-insensitive duplicate name. Existing user-visible wording was not rewritten as part of the storage migration.

The second pass migrates direct built-in display messages into keyed resources, including formatting before user data is inserted. Pass a message already formatted using a resource to `LogLocalized`, `LogUtil.LogInfoLocalized` (or the equivalent severity), and `SendLocalizedNotification`; do not run the legacy runtime translation again. Use `ResourceDescriptionAttribute` and `ResourceDisplayNameAttribute` for settings metadata.

The compatibility path still serves third-party diagnostics, dynamically assembled messages, original command-registration metadata, and older UI text. Protocol/status identifiers, file paths, command syntax, Pokémon names and configuration keys must not be translated. Automated translation was used to seed previously missing resource translations; review wording in both languages during release testing, especially specialized Pokémon terminology. A keyed resource does not guarantee linguistic accuracy.

The project retains a single-file publish workflow; test both the application language switch and the published artifact when cutting a release.
