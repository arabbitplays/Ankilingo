using System;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;

namespace Ankilingo.Models.cards;

public class Card
{
    public Card(Guid id, Guid noteId, Progress progress, DateTimeOffset dueUtc, string frontside, string backside, int templateIdx = 0)
    {
        Id = id;
        NoteId = noteId;
        Progress = progress;
        DueUtc = dueUtc;
        Frontside = frontside;
        Backside = backside;
        TemplateIdx = templateIdx;
    }

    public Guid Id { get; }

    public Guid NoteId { get; }
    public Progress Progress { get; private set; }
    public DateTimeOffset DueUtc { get; private set; }

    public string Frontside { get; }
    public string Backside { get; }
    public int TemplateIdx { get; }

    public static Card Create(Note note, string frontside, string backside, int templateIdx = 0)
    {
        return new Card(Guid.NewGuid(), note.Id, Progress.Create(), DateTimeOffset.UtcNow, frontside, backside, templateIdx);
    }

    public Card WithProgress(Progress progress, DateTimeOffset dueUtc)
    {
        return new Card(Id, NoteId, progress, dueUtc, Frontside, Backside, TemplateIdx);
    }

    internal void PreserveProgressFrom(Card storedCard)
    {
        Progress = storedCard.Progress;
        DueUtc = storedCard.DueUtc;
    }
}
