using System;
using System.Collections.Generic;

public class Note
{
    public Guid Id { get; private set; }
    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public List<Card> Cards { get; set; } = new();

    public Note(string frontside, string backside)
    {
        Id = Guid.NewGuid();
        Frontside = frontside;
        Backside = backside;
    }

    public Note(Guid id, string frontside, string backside)
    {
        Id = id;
        Frontside = frontside;
        Backside = backside;
    }
}
