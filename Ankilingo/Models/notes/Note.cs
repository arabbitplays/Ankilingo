using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;

namespace Ankilingo.Models.notes;

public enum NoteType
{
    Simple = 0,
    BothDirections = 1
}

public class Note
{
    public Note(
        Guid id,
        string frontside,
        string backside,
        NoteType type = NoteType.Simple,
        string notes = "")
    {
        Id = id;
        Frontside = frontside;
        Backside = backside;
        Type = type;
        Notes = notes ?? string.Empty;
    }

    public Guid Id { get; private set; }
    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public NoteType Type { get; private set; }
    public string Notes { get; private set; }
    public List<Card> Cards { get; set; } = new();

    public static Note Create(
        string frontside,
        string backside,
        NoteType type = NoteType.Simple,
        string notes = "")
    {
        return new Note(Guid.NewGuid(), frontside, backside, type, notes);
    }
}
