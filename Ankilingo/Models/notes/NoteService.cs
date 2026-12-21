using System;
using System.Collections.Generic;
using System.Diagnostics;
using Ankilingo.Models.backlog;

namespace Ankilingo.Models.notes;

public class NoteService
{
    private readonly INoteStore _noteStore;
    private readonly ICardStore _cardStore;

    public NoteService(INoteStore noteStore, ICardStore cardStore)
    {
        _noteStore = noteStore;
        _cardStore = cardStore;
    }

    public void GenerateCards(Note note)
    {
        Card card = Card.Create(note, note.Frontside, note.Backside);
        note.Cards = [card];
    }

    public void SaveNote(Note note)
    {
        _noteStore.Upsert(note);
        foreach (var card in note.Cards)
        {
            _cardStore.Upsert(card);
        }
    }

    public Note? GetNote(Guid id)
    {
        return _noteStore.Read(id);
    }

    public void DeleteNote(Guid id)
    {
        _noteStore.Delete(id);
    }
}
