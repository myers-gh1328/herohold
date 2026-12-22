using System.Text.Json.Nodes;
using Herohold.Core;
using Herohold.Rules;
using Herohold.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class StarterCatalogTests
{
    [TestMethod]
    public async Task StarterBuildsAndReloadsAPlayableFighterWithoutPrivateContent()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "data")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            using var services = new ServiceCollection()
                .AddHeroholdRules(Path.Combine(root.FullName, "starter"), "unused")
                .AddHeroholdStorage(Path.Combine(folder, "herohold.db"))
                .AddScoped<WorkspaceSession>()
                .BuildServiceProvider();
            var workflow = services.GetRequiredService<ICharacterRules>();
            var source = NativeCharacterBuilderTests.Fighter();
            source["species"] = "Human";
            source["background"] = "Criminal";
            source["background_options"] = new JsonObject { ["primary_ability"] = "Dexterity", ["secondary_ability"] = "Constitution" };
            source["species_options"] = new JsonObject { ["skill_proficiencies"] = new JsonArray("Athletics"), ["origin_feats"] = new JsonArray("Savage Attacker") };
            var review = workflow.ImportJson(source);
            Assert.IsTrue(review.Validation.Complete, string.Join("; ", review.Validation.Missing));
            var character = workflow.Adopt(review.Draft);
            Assert.AreEqual("Fighter", character.ClassName);
            Assert.IsTrue(character.Features.Contains("Second Wind"));
            Assert.IsTrue(character.MaximumHp > 0);
            var session = services.GetRequiredService<WorkspaceSession>();
            await session.InitializeAsync();
            Assert.IsNull(session.Error, session.Error);
            Assert.AreEqual("starter-fighter", session.Character!.Id);
            await session.AdjustHpAsync(-1);
            Assert.IsNull(session.Error, session.Error);
            using var scope = services.CreateScope();
            var reopened = scope.ServiceProvider.GetRequiredService<WorkspaceSession>();
            await reopened.InitializeAsync();
            Assert.IsNull(reopened.Error);
            Assert.AreEqual(session.Character.Id, reopened.Character!.Id);
            Assert.AreEqual(session.Character.CurrentHp, reopened.Character.CurrentHp);
            Assert.AreEqual("2024", reopened.Character.Build!.RulesEdition);
            var exported = WorkspaceProjection.ToCanonical(reopened.Character);
            Assert.AreEqual("2024", exported["rules_edition"]!.GetValue<string>());

            exported["rules_edition"] = "2014";
            await reopened.ReviewUploadAsync("older-character.json", System.Text.Encoding.UTF8.GetBytes(exported.ToJsonString()));
            StringAssert.Contains(reopened.Error!, "2014");
            Assert.AreEqual(session.Character.Id, reopened.Character.Id);
            Assert.IsNull(reopened.Workflow);
            await reopened.ReviewUploadAsync("ambiguous.pdf", "%PDF-placeholder"u8.ToArray(), "2014");
            StringAssert.Contains(reopened.Error!, "2014");
            Assert.AreEqual(session.Character.Id, reopened.Character.Id);
        }
        finally { Directory.Delete(folder, true); }
    }
    [TestMethod]
    [DataRow("Barbarian", "Human", "Criminal", 1)][DataRow("Bard", "Human", "Criminal", 1)]
    [DataRow("Cleric", "Human", "Criminal", 1)][DataRow("Druid", "Human", "Criminal", 1)]
    [DataRow("Fighter", "Human", "Criminal", 1)][DataRow("Monk", "Human", "Criminal", 1)]
    [DataRow("Paladin", "Human", "Criminal", 1)][DataRow("Ranger", "Human", "Criminal", 1)]
    [DataRow("Rogue", "Human", "Criminal", 1)][DataRow("Sorcerer", "Human", "Criminal", 1)]
    [DataRow("Warlock", "Human", "Criminal", 1)][DataRow("Wizard", "Human", "Criminal", 1)]
    [DataRow("Fighter", "Dwarf", "Criminal", 1)][DataRow("Fighter", "Dragonborn", "Criminal", 1)]
    [DataRow("Fighter", "Elf", "Criminal", 1)][DataRow("Fighter", "Gnome", "Criminal", 1)]
    [DataRow("Fighter", "Goliath", "Criminal", 1)][DataRow("Fighter", "Halfling", "Criminal", 1)]
    [DataRow("Fighter", "Orc", "Criminal", 1)][DataRow("Fighter", "Tiefling", "Criminal", 1)]
    [DataRow("Fighter", "Human", "Acolyte", 1)][DataRow("Fighter", "Human", "Sage", 1)]
    [DataRow("Fighter", "Human", "Soldier", 1)]
    [DataRow("Barbarian", "Human", "Criminal", 3)][DataRow("Bard", "Human", "Criminal", 3)]
    [DataRow("Cleric", "Human", "Criminal", 3)][DataRow("Druid", "Human", "Criminal", 3)]
    [DataRow("Fighter", "Human", "Criminal", 3)][DataRow("Monk", "Human", "Criminal", 3)]
    [DataRow("Paladin", "Human", "Criminal", 3)][DataRow("Ranger", "Human", "Criminal", 3)]
    [DataRow("Rogue", "Human", "Criminal", 3)][DataRow("Sorcerer", "Human", "Criminal", 3)]
    [DataRow("Warlock", "Human", "Criminal", 3)][DataRow("Wizard", "Human", "Criminal", 3)]
    [DataRow("Barbarian", "Human", "Criminal", 5)][DataRow("Bard", "Human", "Criminal", 5)]
    [DataRow("Cleric", "Human", "Criminal", 5)][DataRow("Druid", "Human", "Criminal", 5)]
    [DataRow("Fighter", "Human", "Criminal", 5)][DataRow("Monk", "Human", "Criminal", 5)]
    [DataRow("Paladin", "Human", "Criminal", 5)][DataRow("Ranger", "Human", "Criminal", 5)]
    [DataRow("Rogue", "Human", "Criminal", 5)][DataRow("Sorcerer", "Human", "Criminal", 5)]
    [DataRow("Warlock", "Human", "Criminal", 5)][DataRow("Wizard", "Human", "Criminal", 5)]
    public void EverySrdClassAndOriginCanCreateACharacter(string className, string species, string background, int level)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "data")))
            root = root.Parent;
        Assert.IsNotNull(root);
        using var services = new ServiceCollection()
            .AddHeroholdRules(Path.Combine(root.FullName, "starter"), "unused")
            .BuildServiceProvider();
        var catalog = services.GetRequiredService<RulesCatalogSnapshot>();
        Assert.AreEqual(12, catalog.ClassRecords.Count);
        Assert.AreEqual(9, catalog.SpeciesRecords.Count);
        Assert.AreEqual(4, catalog.BackgroundRecords.Count);
        Assert.AreEqual(339, catalog.SpellRecords.Count);
        Assert.AreEqual(19, catalog.FeatRecords.Count);
        Assert.AreEqual(648, catalog.Equipment.Count);
        var progression = services.GetRequiredService<ClassProgressionCatalog>();
        for (var n = 1; n <= 20; n++)
        {
            var profile = ClassProgressionRules.AtLevel(progression, className, n);
            Assert.IsTrue(profile.HitDie > 0);
            if (className is "Bard" or "Cleric" or "Druid" or "Paladin" or "Ranger" or "Sorcerer" or "Warlock" or "Wizard")
                Assert.IsTrue(profile.Spellcasting?.Slots.Count > 0, $"{className} level {n} spell slots");
        }
        var workflow = services.GetRequiredService<ICharacterRules>();
        var source = CanonicalCharacterRules.Create();
        source["name"] = "SRD character";
        source["class"] = className;
        source["species"] = species;
        source["background"] = background;
        source["level"] = level;
        source["origin_languages"] = new JsonArray("Elvish", "Dwarvish");
        if (background == "Criminal") source["background_options"] = new JsonObject { ["primary_ability"] = "Dexterity", ["secondary_ability"] = "Constitution" };
        if (species == "Human") source["species_options"] = new JsonObject { ["origin_feats"] = new JsonArray("Savage Attacker") };
        var review = workflow.ImportJson(source);
        for (var attempt = 0; attempt < 80 && !review.Validation.Complete; attempt++)
        {
            var choice = review.Choices.FirstOrDefault(c => c.Required && c.Status != "resolved" &&
                c.Type is "single" or "multi" && c.Options.Count(o => !o.Disabled) >= c.Choose);
            if (choice is null) break;
            var options = choice.Options.Where(o => !o.Disabled).ToArray();
            var count = choice.Id == "spells_spellbook" ? choice.Choose - choice.Options.Count(o => o.Disabled) : choice.Choose;
            var value = choice.Type == "multi" ? ChoiceValue.ListOf(options.Take(count).Select(o => o.Value)) : options[0].Value;
            review = workflow.Edit(review.Draft, choice.Path, value);
        }
        Assert.IsTrue(review.Validation.Complete, className + ": " + string.Join("; ", review.Validation.Missing) + "\n" + string.Join("\n", review.Choices.Where(c => c.Status != "resolved").Select(c => $"{c.Id} {c.Status} {c.Type} {c.Choose} {c.Options.Count} {c.Value}")));
        var character = workflow.Adopt(review.Draft);
        Assert.AreEqual(className, character.ClassName);
        Assert.IsTrue(character.MaximumHp > 0);
        Assert.AreEqual(level, character.Level);
        if (level >= 3) Assert.IsFalse(string.IsNullOrEmpty(character.Subclass));
        if (className is "Bard" or "Cleric" or "Druid" or "Paladin" or "Ranger" or "Sorcerer" or "Warlock" or "Wizard")
            Assert.IsTrue(character.Play.Spells.Count > 0);
    }
}
