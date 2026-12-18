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
        }
        finally { Directory.Delete(folder, true); }
    }
}
