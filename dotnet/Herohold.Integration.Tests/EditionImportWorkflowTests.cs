using System.Text;
using System.Text.Json.Nodes;
using Herohold.Core;
using Herohold.Documents;
using Herohold.Rules;
using Herohold.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class EditionImportWorkflowTests
{
    private static JsonObject OriginalFighter()
    {
        var source = CanonicalCharacterRules.Create("2014");
        source["name"] = "Original Fighter";
        source["class"] = "Fighter";
        source["species"] = "Human";
        source["background"] = "Acolyte";
        source["origin_languages"] = new JsonArray("Elvish", "Dwarvish", "Draconic");
        source["class_options"] = new JsonObject { ["class_skills"] = new JsonArray("Athletics", "Perception"), ["fighting_style"] = "Defense" };
        source["custom_equipment"] = new JsonArray("Chain Mail", "Longsword", "Shield");
        source["include_default_equipment"] = false;
        return source;
    }

    private sealed class OriginalPdfInspection : IPdfService
    {
        public Task<PdfInspection> InspectAsync(byte[] bytes, CancellationToken cancellationToken = default) => Task.FromResult(Encoding.UTF8.GetString(bytes).Contains("raw", StringComparison.Ordinal) ? new PdfInspection
        {
            SourceKind = "compatible_form", Status = "review_required", TemplateMatch = "exact",
            ExtractedData = new() { ["identity"] = new JsonObject { ["name"] = "Original raw Fighter", ["class_name"] = "Fighter", ["level"] = 1, ["species"] = "Human", ["background"] = "Acolyte" },
                ["abilities"] = new JsonObject { ["Strength"] = 11, ["Dexterity"] = 11, ["Constitution"] = 11, ["Intelligence"] = 11, ["Wisdom"] = 11, ["Charisma"] = 11 },
                ["hit_points"] = new JsonObject { ["maximum"] = 10, ["current"] = 10, ["temporary"] = 0 } }
        } : new PdfInspection { SourceKind = "embedded_state", Status = "ready", EmbeddedCanonical = OriginalFighter() });
        public Task<byte[]> ExportAsync(CharacterState character, JsonObject canonical, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [TestMethod]
    public async Task EditionSelectionRoutesJsonAndEmbeddedPdfAndSurvivesSwitchingAndEditing()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "starter", "data"))) root = root.Parent;
        Assert.IsNotNull(root);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var provider = new ServiceCollection().AddHeroholdRules(Path.Combine(root.FullName, "starter"), "unused")
                .AddSingleton<IPdfService>(new OriginalPdfInspection()).AddHeroholdStorage(Path.Combine(directory, "test.db"))
                .AddScoped<WorkspaceSession>().BuildServiceProvider();
            using var scope = provider.CreateScope();
            var session = scope.ServiceProvider.GetRequiredService<WorkspaceSession>();
            await session.InitializeAsync();
            Assert.IsNull(session.Error, session.Error);
            var revisedId = session.Character!.Id;
            var original = OriginalFighter();
            original.Remove("rules_edition");
            await session.ReviewUploadAsync("original.json", Encoding.UTF8.GetBytes(original.ToJsonString()), "2014");
            Assert.IsNull(session.Error, session.Error);
            Assert.IsTrue(session.Workflow!.Validation.Complete);
            await session.AdoptImportAsync();
            Assert.IsNull(session.Error, session.Error);
            var originalId = session.Character!.Id;
            Assert.AreEqual("2014", session.Character.Build!.RulesEdition);
            Assert.AreEqual(1, session.Character.Resources.Single(pool => pool.Id == "second-wind").Maximum);
            await session.StartEditAsync();
            await session.EditDraftAsync(["name"], ChoiceValue.Of("Edited original Fighter"));
            await session.CommitWorkflowAsync();
            Assert.IsNull(session.Error, session.Error);
            Assert.AreEqual("Edited original Fighter", session.Character!.Name);
            await session.StartLevelUpAsync();
            Assert.IsNull(session.Error, session.Error);
            await session.CommitWorkflowAsync(new() { Mode = "fixed", AddGainedHp = true });
            Assert.IsNull(session.Error, session.Error);
            Assert.AreEqual(2, session.Character!.Level);
            Assert.AreEqual(16, session.Character.MaximumHp);
            await session.SwitchCharacterAsync(revisedId);
            Assert.AreEqual("2024", session.Character!.Build!.RulesEdition);
            await session.SwitchCharacterAsync(originalId);
            Assert.AreEqual("2014", session.Character!.Build!.RulesEdition);
            await session.ReviewUploadAsync("original.pdf", "%PDF-embedded"u8.ToArray());
            Assert.IsNull(session.Error, session.Error);
            Assert.IsTrue(session.Workflow!.Validation.Complete);
            await session.AdoptImportAsync();
            Assert.IsNull(session.Error, session.Error);
            Assert.AreEqual("2014", session.Character!.Build!.RulesEdition);
            var artifact = await session.ExportAsync("json");
            Assert.IsNotNull(artifact);
            Assert.AreEqual("2014", JsonNode.Parse(artifact.Bytes)!["rules_edition"]!.GetValue<string>());
            await session.ReviewUploadAsync("raw.pdf", "%PDF-raw"u8.ToArray());
            StringAssert.Contains(session.Error!, "Select 2014 or 2024");
            Assert.IsNull(session.Workflow);
            await session.ReviewUploadAsync("raw.pdf", "%PDF-raw"u8.ToArray(), "2014");
            Assert.IsNull(session.Error, session.Error);
            foreach (var (key, value) in new (string, ChoiceValue)[] { ("class_skills", ChoiceValue.ListOf([ChoiceValue.Of("Athletics"), ChoiceValue.Of("Perception")])), ("origin_languages", ChoiceValue.ListOf([ChoiceValue.Of("Elvish"), ChoiceValue.Of("Dwarvish"), ChoiceValue.Of("Draconic")])), ("ability_scores_confirmed", ChoiceValue.Of(true)) })
            {
                await session.EditDraftAsync(["import_selections", key], value);
                Assert.IsNull(session.Error, session.Error);
            }
            await session.EditDraftAsync(["import_selections", "class_options", "fighting_style"], ChoiceValue.Of("Defense"));
            Assert.IsNull(session.Error, session.Error);
            Assert.IsTrue(session.Workflow!.Validation.Complete, string.Join("; ", session.Workflow.Validation.Missing));
            await session.AdoptImportAsync();
            Assert.IsNull(session.Error, session.Error);
            Assert.AreEqual("Original raw Fighter", session.Character!.Name);
            Assert.AreEqual("2014", session.Character.Build!.RulesEdition);
        }
        finally { Directory.Delete(directory, true); }
    }
}
