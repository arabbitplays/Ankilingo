using System;

public class Card
{
    public Guid Id { get; private set; }

    public Guid NoteId { get; private set; }
    public Progress Progress { get; private set; }
    public DateTimeOffset DueUtc { get; private set; }

    public string Frontside { get; private set; }
    public string Backside { get; private set; }

    public static Card Create(Note note, string frontside, string backside)
    {
        return new Card(Guid.NewGuid(), note.Id, Progress.Create(), DateTimeOffset.UtcNow, frontside, backside);
    }

    public Card(Guid id, Guid noteId, Progress progress, DateTimeOffset dueUtc, string frontside, string backside)
    {
        Id = id;
        NoteId = noteId;
        Progress = progress;
        DueUtc = dueUtc;
        Frontside = frontside;
        Backside = backside;
    }

    public Card WithProgress(Progress progress, DateTimeOffset dueUtc)
    {
        return new Card(Id, NoteId, progress, dueUtc, Frontside, Backside);
    }
}
