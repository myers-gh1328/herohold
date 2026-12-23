using Herohold.Rules;
using Herohold.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class OriginalClassCatalogTests
{
    [TestMethod]
    public void AllOriginalClassesHaveTwentyLevelsAndTheirSrdSubclass()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "2014")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var catalog = ClassProgressionCatalog.Parse(File.ReadAllText(Path.Combine(root.FullName, "starter", "2014", "classes.json")));
        Assert.AreEqual(12, catalog.Records.Count);
        foreach (var cls in catalog.Records)
        {
            Assert.AreEqual("SRD5.1", cls.Source);
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 20).ToArray(), cls.Progression.Keys.ToArray());
            Assert.AreEqual(1, cls.Subclasses.Count);
            Assert.IsTrue(cls.Subclasses[0].LevelFeatures.Count > 0);
            Assert.IsTrue(cls.SkillChoices.Choose > 0);
            Assert.AreEqual(1, cls.Progression.Values.SelectMany(level => level.Features).Count(feature => feature.Type == "subclass_choice"));
        }
        var fighter = catalog.Records.Single(cls => cls.Name == "Fighter");
        CollectionAssert.AreEquivalent(new[] { "Fighting Style", "Second Wind" }, fighter.Level1Features.ToArray());
        Assert.AreEqual(1, fighter.Progression[1].Resources.Count("second_wind"));
        Assert.AreEqual(3, fighter.Subclasses[0].LevelFeatures.Keys.Min());
        Assert.AreEqual(2, fighter.Progression[17].Resources.Count("action_surge"));
        StringAssert.Contains(fighter.FeatureDescriptions["Second Wind"], "short or long rest");
        var monk = catalog.Records.Single(cls => cls.Name == "Monk");
        Assert.AreEqual("1d4", monk.Progression[1].Resources.Dice["martial_arts_die"]);
        Assert.AreEqual(2, monk.Progression[2].Resources.Count("ki_points"));
        var cleric = catalog.Records.Single(cls => cls.Name == "Cleric");
        Assert.AreEqual(1, cleric.Progression[2].Resources.Count("channel_divinity"));
        Assert.AreEqual(1, cleric.Subclasses[0].LevelFeatures.Keys.Min());
        Assert.AreEqual(1, cleric.SubclassLevel);
        Assert.IsTrue(ClassProgressionRules.AtLevel(catalog, "Cleric", 1, "Life Domain").SubclassFeaturesUpToLevel.Contains("Disciple of Life"));
        var ranger = catalog.Records.Single(cls => cls.Name == "Ranger");
        Assert.AreEqual(0, ranger.Progression[1].SpellSlots.Count);
        Assert.AreEqual(2, ranger.Progression[2].SpellSlots[1]);
        Assert.IsNull(ClassProgressionRules.AtLevel(catalog, "Ranger", 1).Spellcasting);
        Assert.IsNull(ClassProgressionRules.AtLevel(catalog, "Paladin", 1).Spellcasting);
        Assert.AreEqual(2, ClassProgressionRules.AtLevel(catalog, "Ranger", 2).Spellcasting!.KnownLimit);
        Assert.AreEqual(4, ClassProgressionRules.AtLevel(catalog, "Paladin", 5, abilityModifiers: new Dictionary<Ability, int> { [Ability.Charisma] = 2 }).Spellcasting!.PreparedLimit);
        Assert.AreEqual(6, ClassProgressionRules.AtLevel(catalog, "Cleric", 3, abilityModifiers: new Dictionary<Ability, int> { [Ability.Wisdom] = 3 }).Spellcasting!.PreparedLimit);
        var wizard = catalog.Records.Single(cls => cls.Name == "Wizard");
        Assert.AreEqual(2, wizard.Subclasses[0].LevelFeatures.Keys.Min());
        Assert.AreEqual(2, wizard.SubclassLevel);
        Assert.AreEqual(0, ClassProgressionRules.AtLevel(catalog, "Wizard", 1, "School of Evocation").SubclassFeaturesUpToLevel.Count);
        Assert.IsTrue(ClassProgressionRules.AtLevel(catalog, "Wizard", 2, "School of Evocation").SubclassFeaturesUpToLevel.Contains("Sculpt Spells"));
        Assert.AreEqual(6, wizard.Progression[1].KnownSpells);
        Assert.AreEqual(1, wizard.Progression[20].SpellSlots[9]);
        var directory = Path.Combine(root.FullName, "starter", "2014");
        var snapshot = RulesCatalogSnapshot.Parse(File.ReadAllText(Path.Combine(directory, "classes.json")), "[]", "[]", "[]",
            File.ReadAllText(Path.Combine(directory, "spells.json")), "[]", "[]", File.ReadAllText(Path.Combine(directory, "spells-raw.json")));
        var choices = new ClassChoiceRules(catalog, snapshot, BeastChoiceCatalog.Parse("[]"), SpellCapabilityCatalog.Parse(File.ReadAllText(Path.Combine(directory, "spells-raw.json"))));
        var champion = new ClassChoiceContext { ClassName = "Fighter", SubclassName = "Champion", Level = 10 };
        var style = choices.Describe(champion, 1).Definitions.Single(definition => definition.Key == "fighting_style");
        Assert.AreEqual(6, style.ValidExistingOptions.Count);
        Assert.IsFalse(style.ValidExistingOptions.Contains("Blind Fighting"));
        Assert.IsFalse(choices.Describe(champion, 7).Definitions.Any(definition => definition.Key == "champion_additional_fighting_styles"));
        Assert.IsTrue(choices.Describe(champion, 10).Definitions.Any(definition => definition.Key == "champion_additional_fighting_styles"));
        var clericChoices = choices.Describe(new() { ClassName = "Cleric", Level = 1 }, 1);
        Assert.IsFalse(clericChoices.Definitions.Any(definition => definition.Key == "divine_order"));
        var resourceRules = new ClassResourceRules(catalog);
        var standing = new StandingSummary { Modifiers = Enum.GetValues<Ability>().ToDictionary(ability => ability, _ => new Calculation(2, [])) };
        ClassResourceSummary Resources(string name, int level) => resourceRules.Derive(new BuildFacts { ClassName = name, RulesEdition = "2014", Level = level }, new NativeBuildSummary { ClassName = name, Standing = standing }, new ActiveFeatureSummary());
        Assert.AreEqual("long_rest", Resources("Barbarian", 3).Metadata.Single(pool => pool.Id == "rage").Recovery);
        Assert.IsNull(Resources("Cleric", 6).Metadata.Single(pool => pool.Id == "channel-divinity").ShortRestRecoveryAmount);
        Assert.AreEqual(5, Resources("Monk", 5).Metadata.Single(pool => pool.Id == "ki").Maximum);
        Assert.AreEqual(2, Resources("Druid", 4).Metadata.Single(pool => pool.Id == "wild-shape").Maximum);
    }
}
