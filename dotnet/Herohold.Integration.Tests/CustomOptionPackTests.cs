using Herohold.TestSupport;

using System.Text.Json.Nodes;
using Herohold.Rules;
using Herohold.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestCategory("RulesData")]
[TestClass]
public sealed class CustomOptionPackTests
{
    private const string Pack = """
        {
          "formatVersion": 1, "id": "table", "revision": 1,
          "spells": [{
            "id": "lantern-spark", "name": "Lantern Spark", "description": "Light a candle.",
            "level": 1, "classes": ["Wizard"], "school": "Evocation",
            "castingTime": "1 action", "range": "30 feet", "duration": "Instantaneous", "components": ["V"]
          }],
          "feats": [{
            "id": "trail-reader", "name": "Trail Reader", "description": "Learn to read tracks.",
            "abilityIncrease": "Wisdom", "skillProficiencies": ["Survival"]
          }]
        }
        """;

    [TestMethod]
    public void PackPreviewIsReadOnlyAndImportUpdatesExistingRulesAndSurvivesRestart()
    {
        var directory = Directory.CreateTempSubdirectory("herohold-custom-options-");
        try
        {
            var path = Path.Combine(directory.FullName, "packs.json");
            var root = new DirectoryInfo(Environment.CurrentDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "data/imported/5etools/classes.json")))
                root = root.Parent;
            using var provider = new ServiceCollection().AddHeroholdRules(root!.FullName, "unused.dll", path).BuildServiceProvider();
            var packs = provider.GetRequiredService<CustomOptionPacks>();
            var catalog = provider.GetRequiredService<RulesCatalogSnapshot>();
            var builder = provider.GetRequiredService<NativeCharacterBuilder>();
            var levelUp = provider.GetRequiredService<NativeLevelUpRules>();
            var wizard = builder.Recalculate(NativeCharacterBuilderTests.Wizard());

            const string spell = "Lantern Spark (Custom table v1)";
            const string featId = "custom:table:1:trail-reader";
            Assert.IsFalse(packs.Inspect(Pack).AlreadyInstalled);
            Assert.IsNull(catalog.Spell(spell));
            Assert.IsFalse(File.Exists(path));
            Assert.IsTrue(packs.Import(Pack));
            Assert.IsFalse(packs.Import(Pack));

            var wizardReview = levelUp.Start(wizard, 2);
            var book = wizardReview.PendingChoices.Single(choice => choice.Id == "wizard_2_spellbook_spells");
            Assert.IsTrue(book.Options.Any(option => option.Value.Text == spell));

            var fighter = builder.Recalculate(NativeCharacterBuilderTests.Fighter());
            fighter = levelUp.Commit(fighter, levelUp.Start(fighter, 2).Draft).Character;
            var third = levelUp.Start(fighter, 3);
            third = levelUp.Choose(fighter, third.Draft, third.PendingChoices.Single(c => c.Path.SequenceEqual(new[] { "subclass" })).Id, JsonValue.Create("Champion"));
            fighter = levelUp.Commit(fighter, third.Draft).Character;
            var fourth = levelUp.Start(fighter, 4);
            var improvement = fourth.PendingChoices.Single(choice => choice.Mode == BuildChoiceMode.AsiOrFeat);
            fourth = levelUp.Choose(fighter, fourth.Draft, improvement.Id, JsonNode.Parse("""{"mode":"feat","feat_id":"custom:table:1:trail-reader"}"""));
            fourth = levelUp.Choose(fighter, fourth.Draft, "fighter_4_weapon_mastery", new JsonArray("Dagger"));
            Assert.IsTrue(fourth.CanFinalize, string.Join("; ", fourth.Issues.Select(issue => issue.Message)));
            var advanced = levelUp.Commit(fighter, fourth.Draft).Character;
            Assert.IsTrue(advanced["general_feats"]!.ToJsonString().Contains(featId));
            static int Wisdom(JsonObject character) => character["ability_scores"]!.AsObject()
                .Single(pair => pair.Key.Equals("Wisdom", StringComparison.OrdinalIgnoreCase)).Value!.GetValue<int>();
            Assert.AreEqual(Wisdom(builder.Recalculate(fighter)) + 1, Wisdom(builder.Recalculate(advanced)));
            Assert.IsTrue(builder.Recalculate(advanced)["skill_proficiencies"]!.AsArray().Any(node => node!.GetValue<string>() == "Survival"));

            Assert.ThrowsExactly<InvalidDataException>(() => packs.Import(Pack.Replace("Light a candle.", "Changed.")));
            Assert.ThrowsExactly<InvalidDataException>(() => packs.Import(Pack.Replace("\"revision\": 1", "\"revision\": 2").Replace("\"Wizard\"", "\"Invented class\"")));
            Assert.IsTrue(packs.Import(Pack.Replace("\"revision\": 1", "\"revision\": 2").Replace("Light a candle.", "Changed.")));
            using var restarted = new ServiceCollection().AddHeroholdRules(root.FullName, "unused.dll", path).BuildServiceProvider();
            var reloaded = restarted.GetRequiredService<RulesCatalogSnapshot>();
            Assert.AreEqual("Light a candle.", reloaded.Spell(spell)?.Description);
            Assert.AreEqual("Changed.", reloaded.Spell("Lantern Spark (Custom table v2)")?.Description);
        }
        finally { directory.Delete(recursive: true); }
    }
}
