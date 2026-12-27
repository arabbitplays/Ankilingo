using System;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;

namespace Ankilingo.Models.notes;

public class NoteService
{
    private readonly ICardStore _cardStore;
    private readonly INoteStore _noteStore;

    public NoteService(INoteStore noteStore, ICardStore cardStore)
    {
        _noteStore = noteStore;
        _cardStore = cardStore;
    }

    public void GenerateCards(Note note)
    {
        var card = Card.Create(note, note.Frontside, note.Backside);
        note.Cards = [card];
    }

    public void SaveNote(Note note)
    {
        _noteStore.Upsert(note);
        foreach (var card in note.Cards) _cardStore.Upsert(card);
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