using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Herohold.Core;
using Herohold.Rules;

namespace Herohold.Web.Services;

public sealed class CustomOptionPacks
{
    public const int MaximumUploadBytes = 256 * 1024;
    private const int MaximumPacks = 50;
    private static readonly Regex Identifier = new(@"\A[a-z0-9][a-z0-9-]{0,39}\z", RegexOptions.NonBacktracking);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 12,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private readonly object gate = new();
    private readonly RulesCatalogSnapshot catalog;
    private readonly string path;
    private readonly HashSet<string> builtInSpellNames;
    private readonly HashSet<string> builtInFeatNames;
    private Pack[] packs;

    public CustomOptionPacks(RulesCatalogSnapshot catalog, IReadOnlyList<CatalogFeat> extraFeats, string path)
    {
        this.catalog = catalog;
        this.path = path;
        builtInSpellNames = catalog.SpellRecords.Select(spell => WorkspaceProjection.NormalizeName(spell.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        builtInFeatNames = catalog.FeatRecords.Concat(extraFeats).Select(feat => feat.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        packs = ReadSaved();
        var options = Compile(packs);
        catalog.SetCustomOptions(options.Spells, options.Feats);
    }

    public Preview Inspect(string json)
    {
        var pack = Parse(json);
        lock (gate)
        {
            var next = WithPack(packs, pack);
            Compile(next);
            return new(pack.Id, pack.Revision, pack.Spells.Select(spell => spell.Name).ToArray(),
                pack.Feats.Select(feat => feat.Name).ToArray(), ReferenceEquals(next, packs));
        }
    }

    public bool Import(string json)
    {
        var pack = Parse(json);
        lock (gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var writeLock = File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var saved = ReadSaved();
            var next = WithPack(saved, pack);
            var options = Compile(next);
            var added = !ReferenceEquals(saved, next);
            if (added)
            {
                var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var file = File.Create(temporary))
                    {
                        JsonSerializer.Serialize(file, next, Json);
                        Require(file.Length <= MaximumPacks * MaximumUploadBytes, "The saved custom option library exceeds its size limit.");
                        file.Flush(flushToDisk: true);
                    }
                    File.Move(temporary, path, overwrite: true);
                }
                finally { File.Delete(temporary); }
            }
            catalog.SetCustomOptions(options.Spells, options.Feats);
            packs = next;
            return added;
        }
    }

    private Pack[] ReadSaved()
    {
        if (!File.Exists(path)) return [];
        using var input = File.OpenRead(path);
        if (input.Length > MaximumPacks * MaximumUploadBytes)
            throw new InvalidDataException("The saved custom option library exceeds its size limit.");
        return JsonSerializer.Deserialize<Pack[]>(input, Json)
            ?? throw new InvalidDataException("The saved custom option library is invalid.");
    }

    private static Pack Parse(string json) => JsonSerializer.Deserialize<Pack>(json, Json)
        ?? throw new InvalidDataException("Choose a JSON object containing a custom option pack.");

    private static Pack[] WithPack(Pack[] saved, Pack pack)
    {
        var existing = saved.FirstOrDefault(item => item.Id == pack.Id && item.Revision == pack.Revision);
        if (existing is null) return [..saved, pack];
        if (JsonSerializer.Serialize(existing, Json) != JsonSerializer.Serialize(pack, Json))
            throw new InvalidDataException("This pack revision is already installed with different content. Increase its revision number.");
        return saved;
    }

    private (List<CatalogSpell> Spells, List<CatalogFeat> Feats) Compile(Pack[] library)
    {
        if (library.Length > MaximumPacks) throw new InvalidDataException("The library supports up to 50 pack revisions.");
        var spellNames = new HashSet<string>(builtInSpellNames, StringComparer.OrdinalIgnoreCase);
        var featNames = new HashSet<string>(builtInFeatNames, StringComparer.OrdinalIgnoreCase);
        var classNames = catalog.ClassRecords.Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        var packKeys = new HashSet<(string, int)>();
        var spells = new List<CatalogSpell>();
        var feats = new List<CatalogFeat>();
        foreach (var pack in library)
        {
            Require(pack is { FormatVersion: 1, Revision: >= 1 and <= 9999 } && IsId(pack.Id),
                "Each pack needs formatVersion 1, a lowercase id, and a revision from 1 to 9999.");
            Require(packKeys.Add((pack.Id, pack.Revision)), "Pack revisions must be unique.");
            Require(pack.Spells is not null && pack.Feats is not null && pack.Spells.Length + pack.Feats.Length is >= 1 and <= 100,
                "Each pack must contain 1 to 100 spells and feats.");
            var spellIds = new HashSet<string>();
            var featIds = new HashSet<string>();
            var source = $"Custom {pack.Id} v{pack.Revision}";
            foreach (var spell in pack.Spells!)
            {
                Require(spell is not null && IsId(spell.Id) && spellIds.Add(spell.Id), "Spell IDs must be unique lowercase IDs within the pack.");
                Require(IsName(spell.Name) && IsText(spell.Description, 8000), $"Spell {spell.Id} needs a name and description.");
                Require(spell.Level is >= 0 and <= 9 && spell.Classes is { Length: > 0 }
                    && spell.Classes.All(name => name != null && classNames.Contains(name))
                    && spell.Classes.Distinct().Count() == spell.Classes.Length,
                    $"Spell {spell.Id} needs a level from 0 to 9 and a list of distinct existing classes.");
                Require(IsText(spell.CastingTime, 100) && IsText(spell.Range, 100) && IsText(spell.Duration, 100)
                    && spell.School is "Abjuration" or "Conjuration" or "Divination" or "Enchantment" or "Evocation" or "Illusion" or "Necromancy" or "Transmutation",
                    $"Spell {spell.Id} needs a standard school, casting time, range, and duration.");
                Require(spell.Components is { Length: >= 1 and <= 3 } && spell.Components.All(component => component is "V" or "S" or "M")
                    && spell.Components.Distinct().Count() == spell.Components.Length
                    && (!spell.Components.Contains("M") || IsText(spell.Material, 500))
                    && spell.MaterialCostCp is null or > 0
                    && (spell.Components.Contains("M") || (spell.Material is null && spell.MaterialCostCp is null && !spell.MaterialConsumed)),
                    $"Spell {spell.Id} needs distinct V, S, or M components. Material components need a description.");
                var name = $"{spell.Name} ({source})";
                Require(spellNames.Add(WorkspaceProjection.NormalizeName(name)), $"Duplicate spell name in {source}: {spell.Name}.");
                spells.Add(new()
                {
                    Name = name, Source = source, Description = spell.Description, Level = spell.Level,
                    School = spell.School, SchoolCode = spell.School switch { "Illusion" => "I", "Evocation" => "V", "Necromancy" => "N", "Transmutation" => "T", _ => spell.School[..1] },
                    Classes = Array.AsReadOnly(spell.Classes), CastingTime = spell.CastingTime, Range = spell.Range,
                    Duration = spell.Duration, Ritual = spell.Ritual, Components = Array.AsReadOnly(spell.Components), ComponentsKnown = true,
                    MaterialDescription = spell.Material ?? "", MaterialCostCp = spell.MaterialCostCp, MaterialConsumed = spell.MaterialConsumed
                });
            }
            foreach (var feat in pack.Feats!)
            {
                Require(feat is not null && IsId(feat.Id) && featIds.Add(feat.Id), "Feat IDs must be unique lowercase IDs within the pack.");
                Require(IsName(feat.Name) && IsText(feat.Description, 8000), $"Feat {feat.Id} needs a name and description.");
                Require(feat.AbilityIncrease is null || Enum.GetNames<Ability>().Contains(feat.AbilityIncrease),
                    $"Feat {feat.Id} must name a standard ability for its optional +1 increase.");
                Require(feat.SkillProficiencies is { Length: <= 3 }
                    && feat.SkillProficiencies.All(skill => skill is not null && StandingRules.IsSupportedSkill(skill))
                    && feat.SkillProficiencies.Distinct().Count() == feat.SkillProficiencies.Length,
                    $"Feat {feat.Id} can grant up to three distinct standard skill proficiencies.");
                var name = $"{feat.Name} ({source})";
                Require(featNames.Add(name), $"Duplicate feat name in {source}: {feat.Name}.");
                feats.Add(new()
                {
                    Id = $"custom:{pack.Id}:{pack.Revision}:{feat.Id}", Name = name, Source = source, Description = feat.Description,
                    Category = "general", GrantedSkills = Array.AsReadOnly(feat.SkillProficiencies), Prerequisites = new() { MinimumLevel = 4, Any = [new() { MinimumLevel = 4 }] },
                    AbilityIncrease = feat.AbilityIncrease is null ? null : new()
                    {
                        Mode = "fixed", Choose = 1, From = [feat.AbilityIncrease], Amount = 1, Maximum = 20
                    }
                });
            }
        }
        return (spells, feats);
    }

    private static bool IsId(string? value) => value is not null && Identifier.IsMatch(value);
    private static bool IsName(string? value) =>
        IsText(value, 80) && !value!.Contains('|') && !value.Any(char.IsControl);
    private static bool IsText(string? value, int maximum) => !string.IsNullOrWhiteSpace(value) && value.Length <= maximum && value == value.Trim();
    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }

    public sealed record Preview(string Id, int Revision, string[] Spells, string[] Feats, bool AlreadyInstalled);
    private sealed record Pack
    {
        public required int FormatVersion { get; init; }
        public required string Id { get; init; }
        public required int Revision { get; init; }
        public SpellRow[] Spells { get; init; } = [];
        public FeatRow[] Feats { get; init; } = [];
    }
    private sealed record SpellRow
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Description { get; init; }
        public required int Level { get; init; }
        public required string[] Classes { get; init; }
        public required string School { get; init; }
        public required string CastingTime { get; init; }
        public required string Range { get; init; }
        public required string Duration { get; init; }
        public required string[] Components { get; init; }
        public bool Ritual { get; init; }
        public string? Material { get; init; }
        public int? MaterialCostCp { get; init; }
        public bool MaterialConsumed { get; init; }
    }
    private sealed record FeatRow(string Id, string Name, string Description, string? AbilityIncrease)
    {
        public string[] SkillProficiencies { get; init; } = [];
    }
}
