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
    private readonly CollectionService _collectionService;
    private readonly IDeckStore _deckStore;
    private readonly EventMessageQueue _eventQueue;
    private readonly INoteStore _noteStore;
    private readonly IUnitOfWork _unitOfWork;

    public NoteService(
        INoteStore noteStore,
        ICardStore cardStore,
        IDeckStore deckStore,
        EventMessageQueue eventQueue,
        CollectionService collectionService,
        IUnitOfWork unitOfWork)
    {
        _noteStore = noteStore ?? throw new ArgumentNullException(nameof(noteStore));
        _cardStore = cardStore ?? throw new ArgumentNullException(nameof(cardStore));
        _deckStore = deckStore ?? throw new ArgumentNullException(nameof(deckStore));
        _eventQueue = eventQueue ?? throw new ArgumentNullException(nameof(eventQueue));
        _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public void GenerateCards(Note note)
    {
        var cards = new List<Card> { note.GenerateCard(0) };
        if (note.Type == NoteType.BothDirections)
            cards.Add(note.GenerateCard(1));

        note.SetCards(cards);
    }

    /// <summary>Saves the note with its cards into the given deck, which must exist.</summary>
    public void SaveNote(Note note, Guid deckId)
    {
        _unitOfWork.Run(() =>
        {
            _noteStore.Upsert(note, deckId);
            foreach (var card in note.Cards) _cardStore.Upsert(card);
        });
    }

    /// <summary>Creates and persists a new note in the given deck, generating all its cards.</summary>
    public Note CreateNote(Deck deck, string frontside, string backside, NoteType type, string notes)
    {
        ArgumentNullException.ThrowIfNull(deck);

        Note note = Note.Create(frontside, backside, type, notes);
        GenerateCards(note);
        _unitOfWork.Run(() =>
        {
            _deckStore.EnsureDeck(deck);
            SaveNote(note, deck.Id);
        });

        deck.AddNote(note);

        _eventQueue.Publish(new NoteCreated(note, note.Cards.ToArray(), deck.Id));
        return note;
    }

    public Note? GetNote(Guid id)
    {
        return _noteStore.Read(id);
    }

    /// <summary>Returns all decks that can own notes in the current collection.</summary>
    public IReadOnlyList<Deck> GetDecks() => _deckStore.ReadByCollection(_collectionService.CurrentCollectionId);

    /// <summary>
    ///     Moves a note (and with it every card of that note) to the target deck.
    ///     Card progress and identity are preserved.
    /// </summary>
    public void MoveNoteToDeck(Guid noteId, Deck targetDeck)
    {
        ArgumentNullException.ThrowIfNull(targetDeck);

        Guid[] sourceDeckIds = _deckStore.ReadDeckIdForNote(noteId) is { } sourceDeckId ? [sourceDeckId] : [];
        Guid[] cardIds = _cardStore.ReadAllFromNote(noteId).Select(card => card.Id).ToArray();
        _unitOfWork.Run(() =>
        {
            _deckStore.EnsureDeck(targetDeck);
            _deckStore.MoveNote(noteId, targetDeck.Id);
        });

        _eventQueue.Publish(new NoteMoved(noteId, cardIds, sourceDeckIds, targetDeck.Id));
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

        NoteUpdateResult result = _unitOfWork.Run(() => UpdateNoteAndCards(
            sourceCard, frontside, backside, notes, type, deck, removeUnsupportedCards));
        _eventQueue.Publish(new NoteEdited(result));
        return result;
    }

    private NoteUpdateResult UpdateNoteAndCards(
        Card sourceCard,
        string frontside,
        string backside,
        string notes,
        NoteType? type,
        Deck? deck,
        bool removeUnsupportedCards)
    {
        if (deck is not null)
            _deckStore.EnsureDeck(deck);

        Note? storedNote = _noteStore.Read(sourceCard.NoteId);
        Note note = storedNote ?? CreateNoteFromCard(sourceCard);
        note.Update(frontside, backside, notes, type);
        if (storedNote is not null)
            _noteStore.Update(note);
        else if (deck is not null)
            _noteStore.Upsert(note, deck.Id);
        else
            throw new InvalidOperationException(
                $"Note {note.Id} is not stored and no deck was given to put it in.");

        List<Card> cards = new(_cardStore.ReadAllFromNote(note.Id));
        if (!cards.Exists(card => card.Id == sourceCard.Id))
            cards.Add(sourceCard);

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
                    _cardStore.Delete(card.Id);
                    removedCardIds.Add(card.Id);
                }
                continue;
            }

            note.ApplyTo(card);
            _cardStore.Upsert(card);
            if (!createdCardIds.Contains(card.Id))
                updatedCards.Add(card);
        }

        return new NoteUpdateResult(note, createdCards, removedCardIds)
        {
            UpdatedCards = updatedCards.ToArray()
        };
    }

    /// <summary>Deletes cards whose template is no longer supported by the note type.</summary>
    public void RemoveUnsupportedCards(Card sourceCard, NoteType type, Deck? deck = null)
    {
        ArgumentNullException.ThrowIfNull(sourceCard);

        Note? note = _noteStore.Read(sourceCard.NoteId);
        if (note is null)
            return;

        bool typeChanged = note.Type != type;
        var removedCardIds = new List<Guid>();
        _unitOfWork.Run(() =>
        {
            if (typeChanged)
            {
                note.ChangeType(type);
                _noteStore.Update(note);
            }

            foreach (Card card in _cardStore.ReadAllFromNote(note.Id))
            {
                if (!note.SupportsTemplate(card.TemplateIdx))
                {
                    note.RemoveCard(card.Id);
                    _cardStore.Delete(card.Id);
                    removedCardIds.Add(card.Id);
                }
            }
        });

        if (typeChanged || removedCardIds.Count > 0)
        {
            _eventQueue.Publish(new NoteEdited(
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
        if (_deckStore.ReadDeckIdForNote(noteId) is not { } deckId)
            return null;

        Deck? deck = _deckStore.Read(deckId);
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

        _unitOfWork.Run(() =>
        {
            foreach (Guid cardId in cardIds)
                _cardStore.Delete(cardId);
            _noteStore.Delete(id);
        });
        _eventQueue.Publish(new NoteDeleted(id, cardIds));
    }

    private void HydrateDeck(Deck deck) => DeckContentLoader.Load(deck, _noteStore, _cardStore);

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

    private static Note CreateNoteFromCard(Card card)
    {
        bool reversed = card.TemplateIdx == 1;
        string front = reversed ? card.Backside : card.Frontside;
        string back = reversed ? card.Frontside : card.Backside;
        return new Note(card.NoteId, front, back, NoteType.Simple, card.Notes);
    }
}
