using Herohold.Rules;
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
        var ranger = catalog.Records.Single(cls => cls.Name == "Ranger");
        Assert.AreEqual(0, ranger.Progression[1].SpellSlots.Count);
        Assert.AreEqual(2, ranger.Progression[2].SpellSlots[1]);
        var wizard = catalog.Records.Single(cls => cls.Name == "Wizard");
        Assert.AreEqual(2, wizard.Subclasses[0].LevelFeatures.Keys.Min());
        Assert.AreEqual(6, wizard.Progression[1].KnownSpells);
        Assert.AreEqual(1, wizard.Progression[20].SpellSlots[9]);
    }
}
