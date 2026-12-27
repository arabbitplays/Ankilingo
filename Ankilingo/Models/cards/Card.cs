using System;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;

namespace Ankilingo.Models.cards;

public class Card
{
    public Card(Guid id, Guid noteId, Progress progress, DateTimeOffset dueUtc, string frontside, string backside)
    {
        Id = id;
        NoteId = noteId;
        Progress = progress;
        DueUtc = dueUtc;
        Frontside = frontside;
        Backside = backside;
    }

    public Guid Id { get; }

    public Guid NoteId { get; }
    public Progress Progress { get; private set; }
    public DateTimeOffset DueUtc { get; private set; }

    public string Frontside { get; }
    public string Backside { get; }

    public static Card Create(Note note, string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), note.Id, Progress.Create(), DateTimeOffset.UtcNow, frontside, backside);
    }

    public Card WithProgress(Progress progress, DateTimeOffset dueUtc)
    {
        return new Card(Id, NoteId, progress, dueUtc, Frontside, Backside);
    }
}