using System;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Cards;

public class Card
{
    public Card(
        Guid id,
        Guid noteId,
        Progress progress,
        DateTimeOffset dueUtc,
        string frontside,
        string backside,
        int templateIdx = 0,
        int lapses = 0,
        string notes = "")
    {
        if (lapses < 0)
            throw new ArgumentOutOfRangeException(nameof(lapses), lapses, "Lapses cannot be negative.");

        Id = id;
        NoteId = noteId;
        Progress = progress ?? Progress.Create();
        DueUtc = dueUtc;
        Frontside = frontside;
        Backside = backside;
        TemplateIdx = templateIdx;
        Lapses = lapses;
        Notes = notes ?? string.Empty;
    }

    public Guid Id { get; }

    public Guid NoteId { get; }

    /// <summary>
    ///     Learning progress of the account this card was loaded for. It is persisted per account
    ///     as <see cref="CardProgress" />; card content is shared between accounts.
    /// </summary>
    public Progress Progress { get; private set; }

    public DateTimeOffset DueUtc { get; private set; }

    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public string Notes { get; private set; }
    public int TemplateIdx { get; }

    /// <summary>Number of lapses recorded while studying the card in standard mode.</summary>
    public int Lapses { get; private set; }

    /// <summary>Updates generated content while preserving progress and identity.</summary>
    internal void UpdateContent(string frontside, string backside, string notes)
    {
        Frontside = frontside ?? string.Empty;
        Backside = backside ?? string.Empty;
        Notes = notes ?? string.Empty;
    }

    public Card WithProgress(Progress progress, DateTimeOffset dueUtc)
    {
        return new Card(Id, NoteId, progress, dueUtc, Frontside, Backside, TemplateIdx, Lapses, Notes);
    }

    /// <summary>Combines shared card content with one account's progress on it.</summary>
    public static Card Create(CardContent content, CardProgress cardProgress)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(cardProgress);
        if (cardProgress.CardId != content.Id)
            throw new ArgumentException("Progress belongs to a different card.", nameof(cardProgress));

        return new Card(
            content.Id,
            content.NoteId,
            cardProgress.Progress,
            cardProgress.DueUtc,
            content.Frontside,
            content.Backside,
            content.TemplateIdx,
            cardProgress.Lapses,
            content.Notes);
    }

    public Card WithLapses(int lapses)
    {
        return new Card(Id, NoteId, Progress, DueUtc, Frontside, Backside, TemplateIdx, lapses, Notes);
    }

    internal void PreserveProgressFrom(Card storedCard)
    {
        Progress = storedCard.Progress;
        DueUtc = storedCard.DueUtc;
        Lapses = storedCard.Lapses;
    }
}
