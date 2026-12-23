using System.Text.Json.Nodes;
using Herohold.Core;
using Herohold.Rules;
using Herohold.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class OriginalCharacterBuildTests
{
    [TestMethod]
    [DataRow("Barbarian", 1)][DataRow("Bard", 1)][DataRow("Cleric", 1)][DataRow("Druid", 1)]
    [DataRow("Fighter", 1)][DataRow("Monk", 1)][DataRow("Paladin", 1)][DataRow("Ranger", 1)]
    [DataRow("Rogue", 1)][DataRow("Sorcerer", 1)][DataRow("Warlock", 1)][DataRow("Wizard", 1)]
    [DataRow("Barbarian", 3)][DataRow("Bard", 3)][DataRow("Cleric", 3)][DataRow("Druid", 3)]
    [DataRow("Fighter", 3)][DataRow("Monk", 3)][DataRow("Paladin", 3)][DataRow("Ranger", 3)]
    [DataRow("Rogue", 3)][DataRow("Sorcerer", 3)][DataRow("Warlock", 3)][DataRow("Wizard", 3)]
    [DataRow("Barbarian", 5)][DataRow("Bard", 5)][DataRow("Cleric", 5)][DataRow("Druid", 5)]
    [DataRow("Fighter", 5)][DataRow("Monk", 5)][DataRow("Paladin", 5)][DataRow("Ranger", 5)]
    [DataRow("Rogue", 5)][DataRow("Sorcerer", 5)][DataRow("Warlock", 5)][DataRow("Wizard", 5)]
    public void OriginalCatalogCalculatesBasicCharacterDrafts(string className, int level)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "data"))) root = root.Parent;
        Assert.IsNotNull(root);
        using var provider = new ServiceCollection().AddHeroholdRules(Path.Combine(root.FullName, "starter"), "unused").BuildServiceProvider();
        var catalog = provider.GetRequiredKeyedService<ClassProgressionCatalog>(CharacterRulesEdition.Original);
        var workflow = provider.GetRequiredKeyedService<ICharacterRules>(CharacterRulesEdition.Original);
        var source = CanonicalCharacterRules.Create();
        source["rules_edition"] = "2014";
        source["name"] = "Original SRD character";
        source["class"] = className;
        source["species"] = "Human";
        source["background"] = "Acolyte";
        source["level"] = level;
        source["origin_languages"] = new JsonArray("Elvish", "Dwarvish", "Draconic");
        source["include_default_equipment"] = false;
        var review = workflow.ImportJson(source);
        for (var attempt = 0; attempt < 80 && !review.Validation.Complete; attempt++)
        {
            var choice = review.Choices.FirstOrDefault(c => c.Required && c.Status != "resolved" && c.Type is "single" or "multi" && c.Options.Count(o => !o.Disabled) >= c.Choose);
            if (choice is null) break;
            var options = choice.Options.Where(o => !o.Disabled).ToArray();
            var value = choice.Type == "multi" ? ChoiceValue.ListOf(options.Take(choice.Choose).Select(o => o.Value)) : options[0].Value;
            review = workflow.Edit(review.Draft, choice.Path, value);
        }
        Assert.IsTrue(review.Validation.Complete, className + ": " + string.Join("; ", review.Validation.Missing) + "\n" + string.Join("\n", review.Choices.Where(c => c.Status != "resolved").Select(c => $"{c.Id} {c.Status} {c.Type} {c.Choose} {c.Options.Count}")));
        var character = workflow.Adopt(review.Draft);
        Assert.AreEqual("2014", character.Build!.RulesEdition);
        Assert.AreEqual(className, character.ClassName);
        Assert.AreEqual(level, character.Level);
        Assert.IsTrue(character.MaximumHp > 0);
        var originalClass = catalog.Records.Single(cls => cls.Name == className);
        if (level >= originalClass.SubclassLevel) Assert.IsFalse(string.IsNullOrEmpty(character.Subclass));
        var profile = ClassProgressionRules.AtLevel(catalog, className, level);
        if (profile.Spellcasting is null) Assert.IsFalse(character.Resources.Any(pool => pool.Id.StartsWith("slot", StringComparison.Ordinal) || pool.Id == "pact"));
        else Assert.AreEqual(profile.Spellcasting.Ability, character.Play.SpellcastingAbility);
    }
}
