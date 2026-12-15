using System.Text.RegularExpressions;
using Herohold.Core;

namespace Herohold.Web.Services;

public sealed record ResolvedAlly(AllyLink Link, string? Name, string Details, IReadOnlyList<JournalNote> Notes, string? SuggestedPlayerName);

public sealed partial class WorkspaceSession
{
    private static readonly Regex PlayerNameInNote = new(
        @"(?:^|[.\r\n])[ \t]*Player[ \t]*:[ \t]*([^\r\n.]{1,200})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public IReadOnlyList<ResolvedAlly> LinkedAllies
    {
        get
        {
            if (Character is not { } character || character.Build?.AllyLinks is not { Count: > 0 } links) return [];
            var entries = JournalRules.NamedEntries(character);
            return links.Select(link =>
            {
                var sheet = link.Source == AllySource.Character ? Library.FirstOrDefault(item => item.Id == link.Id) : null;
                var anchor = link.Source == AllySource.JournalNote ? entries.FirstOrDefault(entry => entry.Note.Id == link.Id) : null;
                var name = sheet?.Name ?? SubjectName(anchor);
                var notes = entries.Where(entry =>
                    (anchor is not null && (entry.Note.Id == anchor.Note.Id || entry.Topic?.Links.Contains(anchor.Note.Id) == true ||
                        anchor.Topic?.Links.Contains(entry.Note.Id) == true)) ||
                    (name is not null && name.Equals(SubjectName(entry), StringComparison.OrdinalIgnoreCase)))
                    .Select(entry => entry.Note).OrderByDescending(note => note.CreatedAt).ToArray();
                var details = link.Source == AllySource.JournalNote ? "Journal entry"
                    : sheet is null ? "Character sheet unavailable" : $"{sheet.ClassName} {sheet.Level} · Character sheet";
                var match = anchor is null ? null : PlayerNameInNote.Match(anchor.Note.Text);
                var suggestedPlayer = match is { Success: true } ? match.Groups[1].Value.Trim() : null;
                return new ResolvedAlly(link, name, details, notes, suggestedPlayer);
            }).ToArray();
        }
    }

    private static string? SubjectName(NamedJournalEntry? entry)
    {
        if (entry?.Topic is { Kind: JournalTopicKind.Person } topic) return topic.Name;
        return entry?.Category == nameof(JournalCategory.Friends) ? entry.Note.Title : null;
    }

    public Task SetAllyAsync(AllyLink link, string owner, bool remove = false) => Mutate(character =>
    {
        if (character.Id != owner) throw new WorkspaceConflictException("Reopen this character before changing its allies.");
        if (!remove && link.Source == AllySource.Character &&
            !Library.Any(item => item.Id == link.Id && item.Id != character.Id))
            throw new ArgumentException("Choose another saved character from the library.");
        if (!remove && link.Source == AllySource.JournalNote &&
            !JournalRules.NamedEntries(character).Any(entry => entry.Note.Id == link.Id && SubjectName(entry) is not null))
            throw new ArgumentException("Choose a Friends entry or a Person note from this character’s journal.");
        return AllyLinks.Set(character, link, remove);
    });
}
