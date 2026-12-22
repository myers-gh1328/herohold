using Herohold.Core;
using System.Text.Json.Nodes;
using Herohold.Rules;
using Herohold.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class EditionCatalogRegistrationTests
{
    [TestMethod]
    public async Task PublicHostLoadsBothEditionCatalogsIndependently()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "data")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var temporary = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            using var services = new ServiceCollection().AddHeroholdRules(Path.Combine(root.FullName, "starter"), "unused").AddHeroholdStorage(Path.Combine(temporary, "test.db")).BuildServiceProvider();
            var original = services.GetRequiredKeyedService<RulesCatalogSnapshot>(CharacterRulesEdition.Original);
            var revised = services.GetRequiredKeyedService<RulesCatalogSnapshot>(CharacterRulesEdition.Revised);
            Assert.AreSame(revised, services.GetRequiredService<RulesCatalogSnapshot>());
            Assert.AreNotSame(original, revised);
            Assert.AreEqual(319, original.SpellRecords.Count);
            Assert.AreEqual(339, revised.SpellRecords.Count);
            Assert.AreEqual("SRD5.1", original.Spell("Sleep")!.Source);
            Assert.AreEqual("SRD5.2.1", revised.Spell("Sleep")!.Source);
            var originalClasses = services.GetRequiredKeyedService<ClassProgressionCatalog>(CharacterRulesEdition.Original);
            var revisedClasses = services.GetRequiredKeyedService<ClassProgressionCatalog>(CharacterRulesEdition.Revised);
            Assert.AreEqual(1, originalClasses.Records.Single(cls => cls.Name == "Cleric").SubclassLevel);
            Assert.AreEqual(3, revisedClasses.Records.Single(cls => cls.Name == "Cleric").SubclassLevel);
            var originalWeapons = services.GetRequiredKeyedService<WeaponCapabilityCatalog>(CharacterRulesEdition.Original);
            var revisedWeapons = services.GetRequiredKeyedService<WeaponCapabilityCatalog>(CharacterRulesEdition.Revised);
            Assert.AreEqual("1d6", originalWeapons.Weapons.Single(weapon => weapon.Name == "Trident").Damage);
            Assert.AreEqual("1d8", revisedWeapons.Weapons.Single(weapon => weapon.Name == "Trident").Damage);
            Assert.IsTrue(services.GetRequiredKeyedService<IItemCatalog>(CharacterRulesEdition.Original).Official.All(item => item.Source == "SRD5.1"));
            var workflow = services.GetRequiredKeyedService<ICharacterRules>(CharacterRulesEdition.Original);
            var source = CanonicalCharacterRules.Create();
            source["rules_edition"] = "2014";
            source["name"] = "Original Fighter";
            source["class"] = "Fighter";
            source["species"] = "Human";
            source["background"] = "Acolyte";
            source["origin_languages"] = new JsonArray("Elvish", "Dwarvish", "Draconic");
            source["class_options"] = new JsonObject { ["class_skills"] = new JsonArray("Athletics", "Perception"), ["fighting_style"] = "Defense" };
            source["custom_equipment"] = new JsonArray("Chain Mail", "Longsword", "Shield");
            source["include_default_equipment"] = false;
            var review = workflow.ImportJson(source);
            Assert.IsTrue(review.Validation.Complete, string.Join("; ", review.Validation.Missing));
            var character = workflow.Adopt(review.Draft);
            Assert.AreEqual("2014", character.Build!.RulesEdition);
            Assert.IsTrue(character.AbilityScores.Values.All(score => score == 11));
            Assert.AreEqual(10, character.MaximumHp);
            Assert.AreEqual(1, character.Resources.Single(pool => pool.Id == "second-wind").Maximum);
            Assert.IsTrue(character.Features.Contains("Second Wind"));
            var exported = WorkspaceProjection.ExportDocument(character);
            Assert.AreEqual("2014", exported["rules_edition"]!.GetValue<string>());
            var store = services.GetRequiredService<IWorkspaceStore>();
            var saved = await store.SaveAsync(new WorkspaceSnapshot { Character = character }, 0);
            var reopened = await store.LoadAsync(saved.Character.Id);
            Assert.IsNotNull(reopened);
            Assert.AreEqual("2014", reopened.Character.Build!.RulesEdition);
            Assert.AreEqual(1, reopened.Character.Resources.Single(pool => pool.Id == "second-wind").Maximum);
            Assert.IsTrue(reopened.Character.Equipment.Any(item => item.CatalogItemId == "SRD5.1|Longsword"));
            var revisedWorkflow = services.GetRequiredService<ICharacterRules>();
            var revisedSource = NativeCharacterBuilderTests.Fighter();
            revisedSource["species"] = "Human";
            revisedSource["background"] = "Criminal";
            revisedSource["background_options"] = new JsonObject { ["primary_ability"] = "Dexterity", ["secondary_ability"] = "Constitution" };
            revisedSource["species_options"] = new JsonObject { ["skill_proficiencies"] = new JsonArray("Athletics"), ["origin_feats"] = new JsonArray("Savage Attacker") };
            var revisedReview = revisedWorkflow.ImportJson(revisedSource);
            Assert.IsTrue(revisedReview.Validation.Complete, string.Join("; ", revisedReview.Validation.Missing));
            var revisedCharacter = revisedWorkflow.Adopt(revisedReview.Draft);
            var revisedSaved = await store.SaveAsync(new WorkspaceSnapshot { Character = revisedCharacter }, 0);
            Assert.AreEqual("2024", revisedSaved.Character.Build!.RulesEdition);
            Assert.AreEqual(2, revisedSaved.Character.Resources.Single(pool => pool.Id == "second-wind").Maximum);
            Assert.AreEqual(2, (await store.ListAsync()).Count);
        }
        finally { Directory.Delete(temporary, true); }
    }
}
