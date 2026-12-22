using Herohold.Core;

namespace Herohold.Rules;

public static class OriginalOriginRules
{
    /// <summary>Original racial ability increases, including the selected subrace and any racial ability choices.</summary>
    public static IReadOnlyList<ScoreAdjustment> AbilityIncreases(CatalogSpecies species, BuildFacts build, bool allowUnresolved, List<string> issues)
    {
        var result = new List<ScoreAdjustment>();
        if (species.AbilityBonuses.Count > 0)
            result.Add(new() { SourceId = "race:" + species.Name, SourceName = species.Name, Increases = species.AbilityBonuses });
        if (species.Subraces.Count > 0)
        {
            var selection = ChoiceReading.TextOf(build.SpeciesOptions.Get("subrace"));
            var subrace = species.Subraces.SingleOrDefault(option => option.Name == selection);
            if (subrace is null)
                Unresolved("Choose a valid subrace for " + species.Name + ".");
            else if (subrace.AbilityBonuses.Count > 0)
                result.Add(new() { SourceId = "subrace:" + subrace.Name, SourceName = subrace.Name, Increases = subrace.AbilityBonuses });
        }
        if (species.AbilityBonusChoices.Choose > 0)
        {
            var choices = build.SpeciesOptions.Get("ability_bonuses")?.Items;
            var selected = choices?.Select(choice => choice.Text ?? "").ToArray() ?? [];
            if (selected.Length != species.AbilityBonusChoices.Choose || selected.Distinct().Count() != selected.Length || selected.Any(name => !species.AbilityBonusChoices.From.Contains(name)))
                Unresolved("Choose the racial ability increases for " + species.Name + ".");
            else
                result.Add(new() { SourceId = "race-choices:" + species.Name, SourceName = species.Name,
                    Increases = selected.ToDictionary(name => Enum.Parse<Ability>(name), _ => species.AbilityChoiceBonus) });
        }
        return result;

        void Unresolved(string message)
        {
            if (!allowUnresolved) throw new ArgumentException(message);
            issues.Add(message);
        }
    }
}
