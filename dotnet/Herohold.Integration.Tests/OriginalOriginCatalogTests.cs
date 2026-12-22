using Herohold.Core;
using Herohold.Rules;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class OriginalOriginCatalogTests
{
    [TestMethod]
    public void OriginalRacesUseRacialAbilityIncreasesAndOriginalCapstones()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "2014")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var directory = Path.Combine(root.FullName, "starter", "2014");
        var snapshot = RulesCatalogSnapshot.Parse("[]", File.ReadAllText(Path.Combine(directory, "species.json")),
            File.ReadAllText(Path.Combine(directory, "backgrounds.json")), File.ReadAllText(Path.Combine(directory, "feats.json")), "[]", "[]", "[]", "{\"spell\":[]}");
        Assert.AreEqual(9, snapshot.SpeciesRecords.Count);
        Assert.AreEqual(1, snapshot.BackgroundRecords.Count);
        Assert.AreEqual(1, snapshot.FeatRecords.Count);
        Assert.AreEqual("Shelter of the Faithful", snapshot.Background("Acolyte")!.Feature);
        Assert.AreEqual(13, snapshot.FeatRecords[0].Prerequisites.Any![0].AbilityScores[0]["Strength"]);
        var human = snapshot.SpeciesNamed("Human")!;
        var original = new BuildFacts { RulesEdition = "2014" };
        var humanBonuses = OriginalOriginRules.AbilityIncreases(human, original, false, []);
        var humanScores = AbilityScoreRules.Calculate(new() { RulesEdition = "2014", Adjustments = humanBonuses });
        Assert.IsTrue(humanScores.Scores.Values.All(score => score == 11));
        var dwarf = snapshot.SpeciesNamed("Dwarf")!;
        Assert.Throws<ArgumentException>(() => OriginalOriginRules.AbilityIncreases(dwarf, original, false, []));
        var dwarfBuild = original with { SpeciesOptions = new() { ["subrace"] = ChoiceValue.Of("Hill Dwarf") } };
        var dwarfScores = AbilityScoreRules.Calculate(new() { RulesEdition = "2014", Adjustments = OriginalOriginRules.AbilityIncreases(dwarf, dwarfBuild, false, []) });
        Assert.AreEqual(12, dwarfScores.Scores[Ability.Constitution]);
        Assert.AreEqual(11, dwarfScores.Scores[Ability.Wisdom]);
        var halfElf = snapshot.SpeciesNamed("Half-Elf")!;
        var halfElfBuild = original with { SpeciesOptions = new() { ["ability_bonuses"] = ChoiceValue.ListOf([ChoiceValue.Of("Dexterity"), ChoiceValue.Of("Wisdom")]) } };
        var elfScores = AbilityScoreRules.Calculate(new() { RulesEdition = "2014", Adjustments = OriginalOriginRules.AbilityIncreases(halfElf, halfElfBuild, false, []) });
        Assert.AreEqual(12, elfScores.Scores[Ability.Charisma]);
        Assert.AreEqual(11, elfScores.Scores[Ability.Dexterity]);
        Assert.AreEqual(11, elfScores.Scores[Ability.Wisdom]);
        var barbarian = AbilityScoreRules.Calculate(new() { RulesEdition = "2014", ClassName = "Barbarian", Level = 20, BaseScores = new Dictionary<Ability, int> { [Ability.Strength] = 21 } });
        Assert.AreEqual(24, barbarian.Scores[Ability.Strength]);
        var monk = AbilityScoreRules.Calculate(new() { RulesEdition = "2014", ClassName = "Monk", Level = 20 });
        Assert.AreEqual(10, monk.Scores[Ability.Dexterity]);
    }
}
