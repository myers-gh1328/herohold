using Herohold.Core;
using Herohold.Rules;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class OriginalEquipmentCatalogTests
{
    [TestMethod]
    public void OriginalEquipmentUsesOriginalWeaponAndItemRules()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "2014")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var directory = Path.Combine(root.FullName, "starter", "2014");
        var raw = File.ReadAllText(Path.Combine(directory, "items-base.json"));
        var snapshot = RulesCatalogSnapshot.Parse("[]", "[]", "[]", "[]", "[]",
            File.ReadAllText(Path.Combine(directory, "equipment.json")), File.ReadAllText(Path.Combine(directory, "weapons.json")), "{\"spell\":[]}");
        Assert.AreEqual(37, snapshot.WeaponRecords.Count);
        var weapons = WeaponCapabilityCatalog.Parse(raw, snapshot, "2014");
        var trident = weapons.Weapons.Single(weapon => weapon.Name == "Trident");
        Assert.AreEqual("1d6", trident.Damage);
        Assert.AreEqual("1d8", trident.VersatileDamage);
        Assert.IsFalse(trident.Mastery);
        Assert.IsTrue(weapons.Weapons.Any(weapon => weapon.Name == "Net"));
        Assert.IsTrue(weapons.Weapons.All(weapon => !weapon.Mastery));
        var items = OfficialItemCatalog.Parse(raw, "{\"item\":[]}", new Dictionary<string, int>(), "2014");
        Assert.AreEqual(184, items.Official.Count);
        Assert.IsTrue(items.Official.All(item => item.Source == "SRD5.1"));
        Assert.AreEqual(ItemUseAction.Action, items.Match("Potion of Healing")!.Item.Definition.UseAction);
        var tools = ToolCatalog.Parse(raw, rulesEdition: "2014");
        Assert.AreEqual(17, tools.ArtisanTools.Count);
        Assert.AreEqual(10, tools.MusicalInstruments.Count);
    }
}
