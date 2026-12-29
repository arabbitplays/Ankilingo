using System;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;

namespace Ankilingo.Models.cards;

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
        Progress = progress;
        DueUtc = dueUtc;
        Frontside = frontside;
        Backside = backside;
        TemplateIdx = templateIdx;
        Lapses = lapses;
        Notes = notes ?? string.Empty;
    }

    public Guid Id { get; }

    public Guid NoteId { get; }
    public Progress Progress { get; private set; }
    public DateTimeOffset DueUtc { get; private set; }

    public string Frontside { get; }
    public string Backside { get; }
    public string Notes { get; }
    public int TemplateIdx { get; }

    /// <summary>Number of lapses recorded while studying the card in standard mode.</summary>
    public int Lapses { get; private set; }

    public static Card Create(Note note, string frontside, string backside, int templateIdx = 0)
    {
        return new Card(
            Guid.NewGuid(),
            note.Id,
            Progress.Create(),
            DateTimeOffset.UtcNow,
            frontside,
            backside,
            templateIdx,
            notes: note.Notes);
    }

    public Card WithProgress(Progress progress, DateTimeOffset dueUtc)
    {
        return new Card(Id, NoteId, progress, dueUtc, Frontside, Backside, TemplateIdx, Lapses, Notes);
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
