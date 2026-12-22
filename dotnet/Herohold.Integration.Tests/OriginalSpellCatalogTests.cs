using Herohold.Rules;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class OriginalSpellCatalogTests
{
    [TestMethod]
    public void AllOriginalSrdSpellsLoadWithTheirOwnEditionAndRituals()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "2014")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var directory = Path.Combine(root.FullName, "starter", "2014");
        var snapshot = RulesCatalogSnapshot.Parse("[]", "[]", "[]", "[]",
            File.ReadAllText(Path.Combine(directory, "spells.json")), "[]", "[]",
            File.ReadAllText(Path.Combine(directory, "spells-raw.json")));
        Assert.AreEqual(319, snapshot.SpellRecords.Count);
        Assert.AreEqual(319, snapshot.SpellRecords.Select(spell => spell.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.AreEqual(29, snapshot.SpellRecords.Count(spell => spell.Ritual));
        Assert.IsTrue(snapshot.SpellRecords.All(spell => spell.Source == "SRD5.1" && spell.ComponentsKnown && spell.Classes.Count > 0));
        var sleep = snapshot.Spell("Sleep")!;
        Assert.AreEqual(1, sleep.Level);
        Assert.AreEqual("1 action", sleep.CastingTime);
        Assert.AreEqual("1 minute", sleep.Duration);
        StringAssert.Contains(sleep.Description, "5d8");
        Assert.IsTrue(snapshot.Spell("Detect Magic")!.Ritual);
        Assert.IsNull(snapshot.Spell("Starry Wisp"));
    }
}
