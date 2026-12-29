using System;
using System.Collections.Generic;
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
        var cards = new List<Card> { note.GenerateCard(0) };
        if (note.Type == NoteType.BothDirections)
            cards.Add(note.GenerateCard(1));

        note.Cards = cards;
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

    /// <summary>
    ///     Updates a note and propagates its front, back and notes to every card that belongs to it.
    /// </summary>
    public Note UpdateNote(Card sourceCard, string frontside, string backside, string notes)
    {
        ArgumentNullException.ThrowIfNull(sourceCard);

        Note note = _noteStore.Read(sourceCard.NoteId) ?? CreateNoteFromCard(sourceCard);
        note.Update(frontside, backside, notes);
        _noteStore.Upsert(note);

        List<Card> cards = new(_cardStore.ReadAllFromNote(note.Id));
        if (!cards.Exists(card => card.Id == sourceCard.Id))
            cards.Add(sourceCard);

        foreach (Card card in cards)
        {
            note.ApplyTo(card);
            _cardStore.Upsert(card);
        }

        return note;
    }

    public void DeleteNote(Guid id)
    {
        foreach (Card card in _cardStore.ReadAllFromNote(id))
            _cardStore.Delete(card.Id);
        _noteStore.Delete(id);
    }

    private static Note CreateNoteFromCard(Card card)
    {
        bool reversed = card.TemplateIdx == 1;
        string front = reversed ? card.Backside : card.Frontside;
        string back = reversed ? card.Frontside : card.Backside;
        return new Note(card.NoteId, front, back, NoteType.Simple, card.Notes);
    }
}