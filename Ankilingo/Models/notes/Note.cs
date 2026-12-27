using System;
using System.Collections.Generic;
using Ankilingo.Models.cards;

namespace Ankilingo.Models.notes;

public class Note
{
    public Note(Guid id, string frontside, string backside)
    {
        Id = id;
        Frontside = frontside;
        Backside = backside;
    }

    public Guid Id { get; private set; }
    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public List<Card> Cards { get; set; } = new();

    public static Note Create(string frontside, string backside)
    {
        return new Note(Guid.NewGuid(), frontside, backside);
    }
}