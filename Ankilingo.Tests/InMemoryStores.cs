using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Helpers;
using Ankilingo.Models.Highscores;
using Ankilingo.Models.Modes.Standard;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Quests;

namespace Ankilingo.Tests;

internal sealed class InMemoryStores : ICardStore, INoteStore, IDeckStore, IAnkiIdStore, IAccountStore, IMutedHelperStore, IQuestStore, IHighscoreStore, ICollectionStore, ISelectedCollectionStore, IStandardSessionStore, IUnitOfWork
{
    public Dictionary<Guid, Card> Cards { get; } = new();
    public Dictionary<Guid, Note> Notes { get; } = new();
    public Dictionary<Guid, Deck> Decks { get; } = new();
    public Dictionary<Guid, Collection> Collections { get; } = new();
    public Dictionary<(Guid CollectionId, string AnkiId), Guid> AnkiIds { get; } = new();
    public Dictionary<Guid, Account> Accounts { get; } = new();
    public Dictionary<Guid, HashSet<string>> MutedHelpers { get; } = new();
    public Dictionary<(Guid AccountId, DateOnly WeekStart), List<StoredQuestInstance>> QuestInstances { get; } = new();
    public Dictionary<(Guid AccountId, Guid CollectionId, string GameId), int> Highscores { get; } = new();
    public Dictionary<(Guid AccountId, Guid CollectionId, DateOnly Date), StoredStandardSession> StandardSessions { get; } = new();
    public Dictionary<Guid, Guid> SelectedCollections { get; } = new();

    Card? ICardStore.Read(Guid id) => Cards.GetValueOrDefault(id);

    // Single-account store: every stored card carries the account's progress.
    bool ICardStore.HasProgress(Guid id) => Cards.ContainsKey(id);

    IReadOnlyList<Card> ICardStore.ReadMany(IReadOnlyCollection<Guid> ids) =>
        ids.Distinct().Select(id => Cards.GetValueOrDefault(id)).OfType<Card>().ToArray();

    IReadOnlyList<Card> ICardStore.ReadAllFromDeck(Guid deckId)
    {
        if (!Decks.TryGetValue(deckId, out Deck? deck))
            return Array.Empty<Card>();
        var noteIds = deck.Notes.Select(note => note.Id).ToHashSet();
        return Cards.Values.Where(card => noteIds.Contains(card.NoteId)).ToArray();
    }

    IReadOnlyList<Card> ICardStore.ReadAllFromNote(Guid noteId) =>
        Cards.Values.Where(card => card.NoteId == noteId).ToArray();

    void ICardStore.Upsert(Card card) => Cards[card.Id] = card;

    void ICardStore.Delete(Guid id)
    {
        if (Cards.Remove(id, out Card? card) && Notes.TryGetValue(card.NoteId, out Note? note))
            note.RemoveCard(id);
    }

    Note? INoteStore.Read(Guid id) => Notes.GetValueOrDefault(id);

    IReadOnlyList<Note> INoteStore.ReadAllFromDeck(Guid deckId) =>
        ReadNoteIdsForDeck(deckId)
            .Select(noteId => Notes.GetValueOrDefault(noteId))
            .OfType<Note>()
            .ToArray();

    void INoteStore.Upsert(Note note, Guid deckId)
    {
        Notes[note.Id] = note;
        MoveNote(note.Id, deckId);
    }

    void INoteStore.Update(Note note)
    {
        if (Notes.ContainsKey(note.Id))
            Notes[note.Id] = note;
    }

    void INoteStore.Delete(Guid id)
    {
        Notes.Remove(id);
        foreach (Deck deck in Decks.Values)
            deck.RemoveNote(id);
    }

    Deck? IDeckStore.Read(Guid id) => Decks.GetValueOrDefault(id);

    public Deck[] ReadAll() => Decks.Values.ToArray();

    public Deck[] ReadByCollection(Guid collectionId) =>
        Decks.Values.Where(deck => deck.CollectionId == collectionId).ToArray();

    public void Upsert(Deck deck) => Decks[deck.Id] = deck;

    public void SetState(Guid deckId, DeckState state)
    {
        if (!Decks.TryGetValue(deckId, out Deck? deck))
            return;
        if (state == DeckState.UNLOCKED)
            deck.Unlock();
        else
            deck.Lock();
    }

    /// <summary>Deletes the deck with its notes and their cards, like the database's cascade.</summary>
    public void Delete(Guid id)
    {
        if (!Decks.Remove(id, out Deck? deck))
            return;
        foreach (Guid noteId in deck.NoteIds)
        {
            Notes.Remove(noteId);
            foreach (Guid cardId in Cards.Values.Where(card => card.NoteId == noteId).Select(card => card.Id).ToArray())
                Cards.Remove(cardId);
        }
    }

    public void Rename(Guid deckId, string name)
    {
        if (Decks.TryGetValue(deckId, out Deck? deck))
            deck.SetName(name);
    }

    public void EnsureDeck(Deck deck) => Decks.TryAdd(deck.Id, deck);

    /// <summary>Seeds a note (created when missing) and its card, then links the note to the deck.</summary>
    public void AddCardToDeck(Deck deck, Card card)
    {
        if (!Notes.TryGetValue(card.NoteId, out Note? note))
        {
            note = NoteOf(card);
            Notes[note.Id] = note;
        }

        note.AddCard(card);
        Cards[card.Id] = card;
        deck.AddNote(note);
    }

    /// <summary>A note that generates <paramref name="card" />, for seeding cards built without one.</summary>
    private static Note NoteOf(Card card)
    {
        // A card shows its note's sides through its template, and the swap is its own inverse.
        (string frontside, string backside) = CardTemplate.Render(card.TemplateIdx, card.Frontside, card.Backside);
        NoteType type = card.TemplateIdx == CardTemplate.Reverse ? NoteType.BothDirections : NoteType.Simple;
        return new Note(card.NoteId, frontside, backside, type, card.Notes);
    }

    public void MoveNote(Guid noteId, Guid deckId)
    {
        if (!Decks.TryGetValue(deckId, out Deck? deck))
            return;
        if (!Notes.TryGetValue(noteId, out Note? note))
            return;
        foreach (Deck other in Decks.Values.Where(other => other.Id != deckId))
            other.RemoveNote(noteId);
        deck.AddNote(note);
    }

    public Guid? ReadDeckIdForNote(Guid noteId) =>
        Decks.Values.FirstOrDefault(deck => deck.HasNote(noteId))?.Id;

    public IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId) =>
        Decks.TryGetValue(deckId, out Deck? deck) ? deck.NoteIds : Array.Empty<Guid>();

    Dictionary<string, Guid> IAnkiIdStore.ReadAll(Guid collectionId) =>
        AnkiIds.Where(entry => entry.Key.CollectionId == collectionId)
            .ToDictionary(entry => entry.Key.AnkiId, entry => entry.Value);

    void IAnkiIdStore.Add(Guid collectionId, string ankiId, Guid guid) =>
        AnkiIds.TryAdd((collectionId, ankiId), guid);

    Account? IAccountStore.Read(Guid id) => Accounts.GetValueOrDefault(id);

    Account[] IAccountStore.ReadAll() => Accounts.Values.ToArray();

    void IAccountStore.Upsert(Account account) => Accounts[account.Id] = account;

    void IAccountStore.Delete(Guid id) => Accounts.Remove(id);

    IReadOnlySet<string> IMutedHelperStore.ReadMutedHelpers(Guid accountId) =>
        MutedHelpers.TryGetValue(accountId, out HashSet<string>? helpers)
            ? helpers
            : new HashSet<string>();

    bool IMutedHelperStore.IsMuted(Guid accountId, string helperId) =>
        MutedHelpers.TryGetValue(accountId, out HashSet<string>? helpers) && helpers.Contains(helperId);

    void IMutedHelperStore.AddMutedHelper(Guid accountId, string helperId)
    {
        if (!MutedHelpers.TryGetValue(accountId, out HashSet<string>? helpers))
        {
            helpers = new HashSet<string>();
            MutedHelpers[accountId] = helpers;
        }

        helpers.Add(helperId);
    }

    IReadOnlyList<StoredQuestInstance> IQuestStore.ReadWeek(Guid accountId, DateOnly weekStart) =>
        QuestInstances.TryGetValue((accountId, weekStart), out List<StoredQuestInstance>? instances)
            ? instances.ToArray()
            : Array.Empty<StoredQuestInstance>();

    void IQuestStore.SaveWeek(Guid accountId, DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances) =>
        QuestInstances[(accountId, weekStart)] = instances.ToList();

    Collection? ICollectionStore.Read(Guid id) => Collections.GetValueOrDefault(id);

    Collection[] ICollectionStore.ReadAll() => Collections.Values.ToArray();

    void ICollectionStore.Upsert(Collection collection) => Collections[collection.Id] = collection;

    void ICollectionStore.Delete(Guid id)
    {
        Collections.Remove(id);
        foreach (Guid deckId in ReadByCollection(id).Select(deck => deck.Id).ToArray())
            Delete(deckId);
        foreach (Guid accountId in SelectedCollections.Where(entry => entry.Value == id).Select(entry => entry.Key).ToArray())
            SelectedCollections.Remove(accountId);
    }

    Guid? ISelectedCollectionStore.Read(Guid accountId) =>
        SelectedCollections.TryGetValue(accountId, out Guid collectionId) ? collectionId : null;

    void ISelectedCollectionStore.Save(Guid accountId, Guid collectionId) => SelectedCollections[accountId] = collectionId;

    int IHighscoreStore.Read(Guid accountId, Guid collectionId, string gameId) =>
        Highscores.TryGetValue((accountId, collectionId, gameId), out int highscore) ? highscore : 0;

    void IHighscoreStore.Upsert(Guid accountId, Guid collectionId, string gameId, int highscore) =>
        Highscores[(accountId, collectionId, gameId)] = highscore;

    StoredStandardSession? IStandardSessionStore.Read(Guid accountId, Guid collectionId, DateOnly date) =>
        StandardSessions.GetValueOrDefault((accountId, collectionId, date));

    void IStandardSessionStore.Save(Guid accountId, StoredStandardSession session)
    {
        foreach (var key in StandardSessions.Keys.Where(key => key.AccountId == accountId && key.Date < session.Date).ToArray())
            StandardSessions.Remove(key);
        StandardSessions[(accountId, session.CollectionId, session.Date)] = session with
        {
            Cards = session.Cards.Where(card => Cards.ContainsKey(card.CardId)).ToArray()
        };
    }

    // In memory there is nothing to roll back: run the work directly.
    void IUnitOfWork.Run(Action work) => work();

    public AnkiImporter CreateImporter() => TestServiceConfig.CreateImporter(this);
}
