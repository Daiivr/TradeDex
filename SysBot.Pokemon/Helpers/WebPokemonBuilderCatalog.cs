using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using PKHeX.Core;

namespace SysBot.Pokemon.Helpers;

public sealed record BuilderChoice(string Value, string Label);
public sealed record BuilderPokemon(string Value, string Label, ushort Species, byte Form);
public sealed record BuilderCatalog(ProgramMode GameMode, IReadOnlyList<BuilderPokemon> Pokemon,
    IReadOnlyList<BuilderChoice> Natures, IReadOnlyList<BuilderChoice> Abilities, IReadOnlyList<BuilderChoice> Items, IReadOnlyList<BuilderChoice> Moves);

public static class WebPokemonBuilderCatalog
{
    private static readonly ConcurrentDictionary<(ProgramMode, string), BuilderCatalog> Cache = new();
    public static BuilderCatalog Get(ProgramMode mode, bool spanish) =>
        Cache.GetOrAdd((mode, spanish ? "es" : "en"), key => Build(key.Item1, key.Item2));

    private static BuilderCatalog Build(ProgramMode mode, string language)
    {
        var english = GameInfo.GetStrings("en");
        var local = GameInfo.GetStrings(language);
        var (table, context, generation) = mode switch
        {
            ProgramMode.SWSH => ((IPersonalTable)PersonalTable.SWSH, EntityContext.Gen8, 8),
            ProgramMode.BDSP => ((IPersonalTable)PersonalTable.BDSP, EntityContext.Gen8b, 8),
            ProgramMode.LA => ((IPersonalTable)PersonalTable.LA, EntityContext.Gen8a, 8),
            ProgramMode.SV => ((IPersonalTable)PersonalTable.SV, EntityContext.Gen9, 9),
            ProgramMode.LGPE => ((IPersonalTable)PersonalTable.GG, EntityContext.Gen7b, 7),
            ProgramMode.PLZA => ((IPersonalTable)PersonalTable.ZA, EntityContext.Gen9a, 9),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        var pokemon = new List<BuilderPokemon>();
        for (ushort species = 1; species <= table.MaxSpeciesID && species < english.specieslist.Length; species++)
        {
            if (!table.IsSpeciesInGame(species)) continue;
            var count = Math.Max(1, (int)table.GetFormEntry(species, 0).FormCount);
            for (byte form = 0; form < count; form++)
            {
                if (!table.IsPresentInGame(species, form) || FormInfo.IsFusedForm(species, form, (byte)generation)) continue;
                string enForm = ShowdownParsing.GetStringFromForm(form, english, species, context);
                string localForm = ShowdownParsing.GetStringFromForm(form, local, species, context);
                var value = english.specieslist[species] + (string.IsNullOrWhiteSpace(enForm) ? "" : "-" + enForm.Replace(' ', '-'));
                var label = local.specieslist[species] + (string.IsNullOrWhiteSpace(localForm) ? "" : " (" + localForm + ")");
                // Keep only names that can round-trip into the real Showdown parser for the selected form.
                var parsed = new ShowdownSet(value);
                if (parsed.Species != species || parsed.Form != form) continue;
                pokemon.Add(new BuilderPokemon(value, label, species, form));
            }
        }

        static BuilderChoice[] Choices(string[] en, string[] translated, Func<int, bool>? filter = null, int start = 1) =>
            en.Select((value, index) => (value, index))
                .Where(x => x.index >= start && !string.IsNullOrWhiteSpace(x.value) && !x.value.Contains("???", StringComparison.Ordinal) &&
                    !x.value.StartsWith('(') && (filter?.Invoke(x.index) ?? true))
                .Select(x => new BuilderChoice(x.value, x.index < translated.Length ? translated[x.index] : x.value))
                .DistinctBy(x => x.Value).OrderBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase).ToArray();

        return new BuilderCatalog(mode, pokemon.OrderBy(p => p.Label, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            Choices(english.natures, local.natures, start: 0),
            mode is ProgramMode.LGPE or ProgramMode.LA or ProgramMode.PLZA ? [] : Choices(english.abilitylist, local.abilitylist),
            mode is ProgramMode.LGPE or ProgramMode.LA ? [] : Choices(english.itemlist, local.itemlist, i => ItemRestrictions.IsHeldItemAllowed((ushort)i, context)),
            Choices(english.movelist, local.movelist));
    }
}
