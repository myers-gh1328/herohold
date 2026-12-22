using System.Text.Json.Nodes;
using Herohold.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Rules.Tests;

[TestClass]
public sealed class CharacterRulesEditionTests
{
    [TestMethod]
    public void ExistingUntaggedCharactersAndRevisedExportsKeepThe2024Edition()
    {
        var old = new JsonObject { ["schema_version"] = 5, ["name"] = "Legacy" };
        var migrated = CanonicalCharacterRules.Migrate(old);
        Assert.AreEqual("2024", migrated["rules_edition"]!.GetValue<string>());
        Assert.AreEqual("2024", BuildFacts.FromCanonical(migrated).Copy().RulesEdition);
        Assert.IsFalse(old.ContainsKey("rules_edition"));
    }

    [TestMethod]
    [DataRow("{\"rules_edition\":2014}")]
    [DataRow("{\"rulesEdition\":\"2014\"}")]
    [DataRow("{\"rules_source\":\"PHB\"}")]
    [DataRow("{\"folio_class_tracks\":[{\"rules_source\":\"PHB\"}]}")]
    public void OriginalEditionIsDetectedBeforeRevisedRulesCanMigrateIt(string json)
    {
        var original = JsonNode.Parse(json)!.AsObject();
        Assert.AreEqual("2014", CharacterRulesEdition.FromDocument(original));
        var error = Assert.ThrowsExactly<CharacterWorkflowException>(() => CanonicalCharacterRules.Migrate(original));
        Assert.AreEqual("rules_edition_unavailable", error.Code);
    }

    [TestMethod]
    public void ConflictingEditionEvidenceIsRejected()
    {
        var source = JsonNode.Parse("""{"rules_edition":"2024","folio_class_tracks":[{"rules_source":"PHB"}]}""")!.AsObject();
        Assert.ThrowsExactly<ArgumentException>(() => CharacterRulesEdition.FromDocument(source));
    }

    [TestMethod]
    public void IndividualLegacySpellSourcesDoNotChangeACharactersEdition()
    {
        var source = JsonNode.Parse("""{"rules_edition":"2024","spells":{"prepared":["Cure Wounds"]},"spell_grant_details":[{"rules_source":"PHB"}]}""")!.AsObject();
        Assert.AreEqual("2024", CharacterRulesEdition.FromDocument(source));
    }
}
