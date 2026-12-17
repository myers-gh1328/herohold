using Herohold.Web.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Herohold.Integration.Tests;

[TestClass]
public sealed class RulesContentTests
{
    [TestMethod]
    public void MissingBundleDoesNotCreateAnInstalledCatalog()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var target = Path.Combine(root, "target");
        try
        {
            using var output = new StringWriter();
            Assert.AreEqual(1, RulesContentCommand.Run(["import-rules", Path.Combine(root, "missing"), target], output));
            StringAssert.Contains(output.ToString(), "Missing rules file");
            Assert.IsFalse(Directory.Exists(Path.Combine(target, "data")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void ExistingCatalogIsPreserved()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var data = Path.Combine(root, "data");
        Directory.CreateDirectory(data);
        var marker = Path.Combine(data, "keep.json");
        File.WriteAllText(marker, "{}");
        try
        {
            using var output = new StringWriter();
            Assert.AreEqual(1, RulesContentCommand.Run(["import-rules", "missing", root], output));
            Assert.AreEqual("{}", File.ReadAllText(marker));
            StringAssert.Contains(output.ToString(), "already contains data");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
