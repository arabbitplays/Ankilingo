using System;
using System.Collections.Generic;

public class Note
{
    public Guid Id { get; private set; }
    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public List<Card> Cards { get; set; } = new();

    public Note(Guid id, string frontside, string backside)
    {
        Id = id;
        Frontside = frontside;
        Backside = backside;
    }

    public static Note Create(string frontside, string backside)
    {
        return new Note(Guid.NewGuid(), frontside, backside);
    }
}
