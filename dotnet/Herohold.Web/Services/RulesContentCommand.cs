using Microsoft.Extensions.DependencyInjection;

namespace Herohold.Web.Services;

/// <summary>Installs a user-provided, normalized rules bundle without overwriting an existing catalog.</summary>
public static class RulesContentCommand
{
    internal static readonly string[] CatalogFiles =
    [
        .. new[] { "classes", "species", "backgrounds", "feats", "spells", "equipment", "weapons", "beasts", "rules" }
            .Select(name => $"data/imported/5etools/{name}.json"),
        .. new[] { "races", "feats", "items-base", "items", "spells/spells-xphb" }
            .Select(name => $"data/raw/5etools/{name}.json")
    ];

    internal static void Validate(string root)
    {
        new ServiceCollection().AddHeroholdRules(root, "unused");
    }

    public static int Run(string[] args, TextWriter output)
    {
        if (args is not ["validate-rules", _] and not ["import-rules", _, _])
        {
            output.WriteLine("Usage: validate-rules <content-root> | import-rules <source-root> <destination-root>");
            return 2;
        }

        string? staging = null;
        try
        {
            var source = Path.GetFullPath(args[1]);
            if (args[0] == "validate-rules")
            {
                Validate(source);
                output.WriteLine("Rules content validated.");
                return 0;
            }

            var destination = Path.GetFullPath(args[2]);
            var target = Path.Combine(destination, "data");
            if (Directory.Exists(target) || File.Exists(target))
                throw new IOException("Destination already contains data. Choose a new directory to preserve existing rules.");
            Directory.CreateDirectory(destination);
            staging = Path.Combine(destination, ".rules-import-" + Guid.NewGuid().ToString("N"));
            foreach (var file in CatalogFiles)
            {
                var input = Path.Combine(source, file);
                if (!File.Exists(input)) throw new FileNotFoundException("Missing rules file: " + file);
                var copy = Path.Combine(staging, file);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(input, copy);
            }

            Validate(staging);
            Directory.Move(Path.Combine(staging, "data"), target);
            output.WriteLine("Rules content imported.");
            return 0;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        {
            output.WriteLine("Rules content could not be installed. " + error.Message);
            return 1;
        }
        finally
        {
            if (staging is not null && Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }
}
