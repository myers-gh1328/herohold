using System.Text.Json.Nodes;

namespace Herohold.Core;

/// <summary>The edition of a character's build, independent of the source of an individual spell or item.</summary>
public static class CharacterRulesEdition
{
    public const string Revised = "2024";
    public const string Original = "2014";

    public static string FromSource(string? source) => source?.Trim().ToUpperInvariant() switch
    {
        "2014" or "PHB" or "SRD5.1" or "SRD 5.1" => Original,
        "2024" or "XPHB" or "SRD5.2.1" or "SRD 5.2.1" => Revised,
        _ => throw new ArgumentException("The character's rules edition is not recognized.")
    };

    /// <summary>Read only character and class-level edition evidence. Individual options may come from other sources.</summary>
    public static string FromDocument(JsonObject document, string? requestedEdition = null)
    {
        var editions = new HashSet<string>();
        foreach (var key in new[] { "rules_edition", "rulesEdition", "rules_source" })
            if (document[key] is { } value) editions.Add(FromSource(Scalar(value)));
        if (document["folio_class_tracks"] is JsonArray tracks)
            foreach (var track in tracks.OfType<JsonObject>())
                if (track["rules_source"] is JsonValue source && source.TryGetValue<string>(out var text)
                    && text is "PHB" or "XPHB" or "2014" or "2024" or "SRD5.1" or "SRD5.2.1")
                    editions.Add(FromSource(text));
        if (requestedEdition is not null) editions.Add(FromSource(requestedEdition));
        if (editions.Count > 1)
            throw new ArgumentException("The character declares conflicting rules editions. Correct the edition before importing.");
        // Untagged Herohold exports predating the edition field used the 2024 rules.
        return editions.SingleOrDefault() ?? Revised;
    }

    private static string Scalar(JsonNode value) => value is JsonValue scalar && scalar.TryGetValue<string>(out var text)
        ? text : value.ToJsonString();

    public static string StorageSource(string edition) => FromSource(edition) == Original ? "PHB" : CharacterRecord.DefaultRulesSource;

    public static void RequireSupported(string edition)
    {
        if (FromSource(edition) != Revised)
            throw new CharacterWorkflowException("rules_edition_unavailable",
                "This character uses the 2014 rules. Herohold cannot calculate or adopt it until 2014 support is installed. Your original file is preserved.");
    }
}
