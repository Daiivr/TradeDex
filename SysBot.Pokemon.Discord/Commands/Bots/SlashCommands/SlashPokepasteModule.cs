using Discord;
using Discord.Interactions;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Discord.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord.Commands.Bots.SlashCommands;

/// <summary>
/// Slash equivalent of $pokepaste ($pp).
/// Fetching and parsing reuse "Pokepaste.GetPokePasteHtml" and "Pokepaste.ParseShowdownSets"
/// (widened from private), so the same URLs parse the same way. The prefix module is untouched.
/// One difference: the prefix version also renders a combined sprite image of the team with
/// System.Drawing. That is Windows-only (the existing code carries CA1416 suppressions for it) and is
/// the bulk of that command's complexity, so the slash version sends the ZIP of PKM files plus a text
/// summary and skips the image.
/// </summary>
public class SlashPokepasteModule<T> : InteractionModuleBase<SocketInteractionContext> where T : PKM, new()
{
    [SlashCommand("pokepaste", "Generate a team from a PokePaste URL and receive it by DM.")]
    [RequireCommandAccessInteraction]
    public async Task PokepasteAsync(
        [Summary("url", "The PokePaste URL, e.g. https://pokepast.es/xxxxxxxxxxxx")] string url)
    {
        await DeferAsync(ephemeral: true).ConfigureAwait(false);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ThatDoesnLookLikeValid_A37D7DED94), ephemeral: true).ConfigureAwait(false);
            return;
        }

        try
        {
            var html = await Pokepaste.GetPokePasteHtml(url).ConfigureAwait(false);
            var sets = Pokepaste.ParseShowdownSets(html);

            if (sets.Count == 0)
            {
                await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoValidShowdownSetsFound_A16853DE0C, new object?[] { url }), ephemeral: true).ConfigureAwait(false);
                return;
            }

            var namer = new DefaultPKMFileNamer();
            var generated = new List<(string Name, byte[] Data)>();
            var skipped = new List<string>();

            foreach (var set in sets)
            {
                var speciesName = GameInfo.Strings.Species[set.Species];
                try
                {
                    var template = AutoLegalityWrapper.GetTemplate(set);
                    var sav = AutoLegalityWrapper.GetTrainerInfo<T>();

                    PKM? pk;
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                    {
                        try
                        {
                            pk = await Task.Run(() => sav.GetLegal(template, out _), cts.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            skipped.Add($"{speciesName} (timed out)");
                            continue;
                        }
                    }

                    if (pk is not T typed || !new LegalityAnalysis(typed).Valid)
                    {
                        skipped.Add($"{speciesName} (could not be made legal)");
                        continue;
                    }

                    generated.Add(($"{namer.GetName(typed)}.{typed.Extension}", typed.Data.ToArray()));
                }
                catch (Exception ex)
                {
                    LogUtil.LogSafe(ex, nameof(SlashPokepasteModule<T>));
                    skipped.Add($"{speciesName} (error)");
                }
            }

            if (generated.Count == 0)
            {
                await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoneOfTheSetsIn_5CE5F20837), ephemeral: true).ConfigureAwait(false);
                return;
            }

            using var zipStream = new MemoryStream();
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, true))
            {
                foreach (var (name, data) in generated)
                {
                    var entry = archive.CreateEntry(name);
                    await using var entryStream = entry.Open();
                    await entryStream.WriteAsync(data).ConfigureAwait(false);
                }
            }
            zipStream.Position = 0;

            var summary = new EmbedBuilder()
                .WithTitle(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PokepasteTeam_FC9FAA25EF))
                .WithDescription(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OfSetGenerated_46C4F7DEC2, new object?[] { generated.Count, sets.Count }))
                .WithColor(Color.Blue);

            if (skipped.Count > 0)
                summary.AddField(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.Skipped_4E30A6AA51), string.Join("\n", skipped.Take(10)));

            try
            {
                var dm = await Context.User.CreateDMChannelAsync().ConfigureAwait(false);
                await dm.SendFileAsync(zipStream, "pokepasteteam.zip", embed: summary.Build()).ConfigureAwait(false);
                await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SentYouPokMonBy_5A330167B8, new object?[] { generated.Count }), ephemeral: true).ConfigureAwait(false);
            }
            catch (global::Discord.Net.HttpException)
            {
                await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldnDmYouTheTeam_B0F1389A6D), ephemeral: true).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogSafe(ex, nameof(SlashPokepasteModule<T>));
            await FollowupAsync(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotReadThatPokepaste_57FE0109B7, new object?[] { ex.Message }), ephemeral: true).ConfigureAwait(false);
        }
    }
}
