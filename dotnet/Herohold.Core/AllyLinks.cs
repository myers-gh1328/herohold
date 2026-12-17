namespace Herohold.Core;

public enum AllySource { Character, JournalNote }
public enum AllyRole { Ally, PartyMember }

public sealed record AllyLink(AllySource Source, string Id, AllyRole Role)
{
    public string? PlayerName { get; init; }
    public bool IsNpc { get; init; }
    public bool IsDead { get; init; }
}

public static class AllyLinks
{
    public static CharacterState Set(CharacterState character, AllyLink link, bool remove = false)
    {
        link = link with { PlayerName = link.PlayerName?.Trim() };
        var build = character.Build ?? new();
        var links = (build.AllyLinks ?? []).ToList();
        var index = links.FindIndex(item => item.Source == link.Source && item.Id == link.Id);
        if (remove)
        {
            if (index >= 0) links.RemoveAt(index);
        }
        else if (index >= 0) links[index] = link;
        else links.Add(link);
        var updated = character with { Build = build with { AllyLinks = links.Count == 0 ? null : links } };
        WorkspaceRules.Validate(updated);
        return updated;
    }

    internal static void Validate(CharacterState character)
    {
        if (character.Build?.AllyLinks is not { } links) return;
        if (links.Count > 100) throw new ArgumentException("A character can link up to 100 allies.");
        var keys = new HashSet<(AllySource, string)>();
        var notes = character.Notes.Select(note => note.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var link in links)
        {
            if (link is null || !Enum.IsDefined(link.Source) || !Enum.IsDefined(link.Role))
                throw new ArgumentException("Choose a valid ally and relationship.");
            WorkspaceValidation.Id(link.Id);
            if (link.PlayerName is { } name && (name.Length > 200 || name != name.Trim() || name.Any(char.IsControl)))
                throw new ArgumentException("Enter a player name of up to 200 characters.");
            if (!keys.Add((link.Source, link.Id)) ||
                (link.Source == AllySource.Character ? link.Id == character.Id : !notes.Contains(link.Id)))
                throw new ArgumentException("An ally link must identify a different saved character or an existing journal note.");
        }
    }
}
