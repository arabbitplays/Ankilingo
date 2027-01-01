using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Events.Messages;

namespace Ankilingo.Models.Notes;

public class NoteService
{
    private readonly ICardStore _cardStore;
    private readonly CollectionService? _collectionService;
    private readonly EventMessageQueue? _eventQueue;
    private readonly INoteStore _noteStore;
    private readonly IDeckStore? _deckStore;

    public NoteService(
        INoteStore noteStore,
        ICardStore cardStore,
        IDeckStore? deckStore = null,
        EventMessageQueue? eventQueue = null,
        CollectionService? collectionService = null)
    {
        _noteStore = noteStore;
        _cardStore = cardStore;
        _deckStore = deckStore ?? noteStore as IDeckStore ?? cardStore as IDeckStore;
        _eventQueue = eventQueue;
        _collectionService = collectionService;
    }

    public void GenerateCards(Note note)
    {
        var cards = new List<Card> { note.GenerateCard(0) };
        if (note.Type == NoteType.BothDirections)
            cards.Add(note.GenerateCard(1));

        note.SetCards(cards);
    }

    public void SaveNote(Note note)
    {
        _noteStore.Upsert(note);
        foreach (var card in note.Cards) _cardStore.Upsert(card);
    }

    /// <summary>Creates and persists a new note in the given deck, generating all its cards.</summary>
    public Note CreateNote(Deck deck, string frontside, string backside, NoteType type, string notes)
    {
        ArgumentNullException.ThrowIfNull(deck);

        Note note = Note.Create(frontside, backside, type, notes);
        GenerateCards(note);
        SaveNote(note);

        if (_deckStore is not null)
        {
            // Create the deck row if needed, then link the note (and thereby all its cards).
            _deckStore.EnsureDeck(deck);
            _deckStore.AddNoteToDeck(deck.Id, note.Id);
        }

        deck.AddNote(note);

        _eventQueue?.Publish(new NoteCreated(note, note.Cards.ToArray(), deck.Id));
        return note;
    }

    public Note? GetNote(Guid id)
    {
        return _noteStore.Read(id);
    }

    /// <summary>Returns all decks that can own notes in the current collection.</summary>
    public IReadOnlyList<Deck> GetDecks()
    {
        if (_deckStore is null)
            return Array.Empty<Deck>();
        return _collectionService is null
            ? _deckStore.ReadAll()
            : _deckStore.ReadByCollection(_collectionService.CurrentCollectionId);
    }

    /// <summary>
    ///     Moves a note (and with it every card of that note) to the target deck.
    ///     Card progress and identity are preserved.
    /// </summary>
    public void MoveNoteToDeck(Guid noteId, Deck targetDeck)
    {
        ArgumentNullException.ThrowIfNull(targetDeck);
        if (_deckStore is null)
            return;

        _deckStore.EnsureDeck(targetDeck);
        Guid[] sourceDeckIds = _deckStore.ReadDeckIdsForNote(noteId).ToArray();
        Guid[] cardIds = _cardStore.ReadAllFromNote(noteId).Select(card => card.Id).ToArray();
        _deckStore.AddNoteToDeck(targetDeck.Id, noteId);

        _eventQueue?.Publish(new NoteMoved(noteId, cardIds, sourceDeckIds, targetDeck.Id));
    }

    /// <summary>
    ///     Updates a note and propagates its front, back and notes to every card that belongs to it.
    /// </summary>
    public Note UpdateNote(
        Card sourceCard,
        string frontside,
        string backside,
        string notes,
        NoteType? type = null,
        Deck? deck = null,
        bool removeUnsupportedCards = true)
    {
        return ApplyNoteUpdate(
            sourceCard,
            frontside,
            backside,
            notes,
            type,
            deck,
            removeUnsupportedCards).Note;
    }

    /// <summary>
    ///     Updates a note and reconciles its cards in one operation: creates missing cards for the
    ///     note type, updates supported cards, and (optionally) removes unsupported cards.
    /// </summary>
    public NoteUpdateResult ApplyNoteUpdate(
        Card sourceCard,
        string frontside,
        string backside,
        string notes,
        NoteType? type = null,
        Deck? deck = null,
        bool removeUnsupportedCards = true)
    {
        ArgumentNullException.ThrowIfNull(sourceCard);

        Note note = _noteStore.Read(sourceCard.NoteId) ?? CreateNoteFromCard(sourceCard);
        note.Update(frontside, backside, notes, type);
        _noteStore.Upsert(note);

        if (deck is not null)
            _deckStore?.EnsureDeck(deck);

        List<Card> cards = new(_cardStore.ReadAllFromNote(note.Id));
        if (!cards.Exists(card => card.Id == sourceCard.Id))
            cards.Add(sourceCard);

        EnsureNoteInDeck(note.Id, deck);
        List<Card> createdCards = EnsureCardsForType(note, cards);
        var createdCardIds = new HashSet<Guid>(createdCards.Select(card => card.Id));
        cards.AddRange(createdCards);

        var removedCardIds = new List<Guid>();
        var updatedCards = new List<Card>();
        foreach (Card card in cards)
        {
            if (!note.SupportsTemplate(card.TemplateIdx))
            {
                if (removeUnsupportedCards)
                {
                    note.RemoveCard(card.Id);
                    RemoveCardEverywhere(card.Id);
                    removedCardIds.Add(card.Id);
                }
                continue;
            }

            note.ApplyTo(card);
            _cardStore.Upsert(card);
            if (!createdCardIds.Contains(card.Id))
                updatedCards.Add(card);
        }

        var result = new NoteUpdateResult(note, createdCards, removedCardIds)
        {
            UpdatedCards = updatedCards.ToArray()
        };
        _eventQueue?.Publish(new NoteEdited(result));
        return result;
    }

    /// <summary>Deletes cards whose template is no longer supported by the note type.</summary>
    public void RemoveUnsupportedCards(Card sourceCard, NoteType type, Deck? deck = null)
    {
        ArgumentNullException.ThrowIfNull(sourceCard);

        Note? note = _noteStore.Read(sourceCard.NoteId);
        if (note is null)
            return;

        bool typeChanged = note.Type != type;
        if (typeChanged)
        {
            note.ChangeType(type);
            _noteStore.Upsert(note);
        }

        var removedCardIds = new List<Guid>();
        foreach (Card card in _cardStore.ReadAllFromNote(note.Id))
        {
            if (!note.SupportsTemplate(card.TemplateIdx))
            {
                note.RemoveCard(card.Id);
                RemoveCardEverywhere(card.Id);
                removedCardIds.Add(card.Id);
            }
        }

        if (typeChanged || removedCardIds.Count > 0)
        {
            _eventQueue?.Publish(new NoteEdited(
                new NoteUpdateResult(note, Array.Empty<Card>(), removedCardIds)));
        }
    }

    public Deck? FindDeckForCard(Guid cardId)
    {
        Card? card = _cardStore.Read(cardId);
        return card is null ? null : FindDeckForNote(card.NoteId);
    }

    public Deck? FindDeckForNote(Guid noteId)
    {
        if (_deckStore is null)
            return null;

        IReadOnlyList<Guid> deckIds = _deckStore.ReadDeckIdsForNote(noteId);
        if (deckIds.Count == 0)
            return null;

        Deck? deck = _deckStore.ReadAll().FirstOrDefault(candidate => candidate.Id == deckIds[0]);
        if (deck is null)
            return null;

        HydrateDeck(deck);
        return deck;
    }

    public void DeleteNote(Guid id)
    {
        Guid[] cardIds = _cardStore.ReadAllFromNote(id).Select(card => card.Id).ToArray();
        bool noteExists = _noteStore.Read(id) is not null;
        if (!noteExists && cardIds.Length == 0)
            return;

        foreach (Guid cardId in cardIds)
            _cardStore.Delete(cardId);
        _noteStore.Delete(id);
        _eventQueue?.Publish(new NoteDeleted(id, cardIds));
    }

    private void HydrateDeck(Deck deck)
    {
        if (_deckStore is null)
            return;

        var notes = new List<Note>();
        foreach (Guid noteId in _deckStore.ReadNoteIdsForDeck(deck.Id))
        {
            Note? note = _noteStore.Read(noteId);
            if (note is null)
                continue;

            note.SetCards(_cardStore.ReadAllFromNote(noteId));
            notes.Add(note);
        }

        deck.SetNotes(notes);
    }

    private List<Card> EnsureCardsForType(Note note, IReadOnlyList<Card> existingCards)
    {
        var created = new List<Card>();
        for (int templateIdx = 0; templateIdx <= 1; templateIdx++)
        {
            if (!note.SupportsTemplate(templateIdx))
                continue;
            if (existingCards.Any(card => card.TemplateIdx == templateIdx) ||
                created.Any(card => card.TemplateIdx == templateIdx))
                continue;

            Card card = note.GenerateCard(templateIdx);
            _cardStore.Upsert(card);
            note.AddCard(card);
            created.Add(card);
        }

        return created;
    }

    private void EnsureNoteInDeck(Guid noteId, Deck? fallbackDeck)
    {
        if (_deckStore is null)
            return;

        if (_deckStore.ReadDeckIdsForNote(noteId).Count == 0 && fallbackDeck is not null)
        {
            _deckStore.EnsureDeck(fallbackDeck);
            _deckStore.AddNoteToDeck(fallbackDeck.Id, noteId);
        }
    }

    private void RemoveCardEverywhere(Guid cardId)
    {
        _cardStore.Delete(cardId);
    }

    private static Note CreateNoteFromCard(Card card)
    {
        bool reversed = card.TemplateIdx == 1;
        string front = reversed ? card.Backside : card.Frontside;
        string back = reversed ? card.Frontside : card.Backside;
        return new Note(card.NoteId, front, back, NoteType.Simple, card.Notes);
    }
}
