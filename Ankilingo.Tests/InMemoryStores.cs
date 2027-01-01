using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.helper;
using Ankilingo.Models.highscores;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using Ankilingo.Models.quests;

namespace Ankilingo.Tests;

internal sealed class InMemoryStores : ICardStore, INoteStore, IDeckStore, IAnkiIdStore, IAccountStore, IMutedHelperStore, IQuestStore, IHighscoreStore
{
    public Dictionary<Guid, Card> Cards { get; } = new();
    public Dictionary<Guid, Note> Notes { get; } = new();
    public Dictionary<Guid, Deck> Decks { get; } = new();
    public Dictionary<string, Guid> AnkiIds { get; } = new();
    public Dictionary<Guid, Account> Accounts { get; } = new();
    public Dictionary<Guid, HashSet<string>> MutedHelpers { get; } = new();
    public Dictionary<DateOnly, List<StoredQuestInstance>> QuestInstances { get; } = new();
    public Dictionary<(Guid AccountId, string GameId), int> Highscores { get; } = new();

    Card? ICardStore.Read(Guid id) => Cards.GetValueOrDefault(id);

    IReadOnlyList<Card> ICardStore.ReadAllDueBefore(DateTimeOffset time) =>
        Cards.Values.Where(card => card.DueUtc <= time).ToArray();

    IReadOnlyList<Card> ICardStore.ReadAllFromDeck(Guid deckId) =>
        Decks.TryGetValue(deckId, out var deck) ? deck.Cards.ToArray() : Array.Empty<Card>();

    IReadOnlyList<Card> ICardStore.ReadAllFromNote(Guid noteId) =>
        Cards.Values.Where(card => card.NoteId == noteId).ToArray();

    void ICardStore.Upsert(Card card) => Cards[card.Id] = card;

    void ICardStore.Delete(Guid id)
    {
        Cards.Remove(id);
        foreach (var deck in Decks.Values)
        {
            deck.SetCards(deck.Cards.Where(card => card.Id != id));
        }
    }

    Note? INoteStore.Read(Guid id) => Notes.GetValueOrDefault(id);

    void INoteStore.Upsert(Note note) => Notes[note.Id] = note;

    void INoteStore.Delete(Guid id) => Notes.Remove(id);

    public Deck[] ReadAll() => Decks.Values.ToArray();

    public void Upsert(Deck deck) => Decks[deck.Id] = deck;

    public void Delete(Guid id) => Decks.Remove(id);

    public void Rename(Guid deckId, string name)
    {
        if (Decks.TryGetValue(deckId, out Deck? deck))
            deck.SetName(name);
    }

    public void EnsureDeck(Deck deck) => Decks.TryAdd(deck.Id, deck);

    public void AddCardToDeck(Guid deckId, Guid cardId)
    {
        if (!Decks.TryGetValue(deckId, out Deck? deck))
            return;
        if (!Cards.TryGetValue(cardId, out Card? card))
            return;
        if (!deck.Cards.Any(existing => existing.Id == cardId))
            deck.AddCard(card);
    }

    public void RemoveCardFromDeck(Guid deckId, Guid cardId)
    {
        if (!Decks.TryGetValue(deckId, out Deck? deck))
            return;
        deck.SetCards(deck.Cards.Where(card => card.Id != cardId));
    }

    public IReadOnlyList<Guid> ReadDeckIdsForCard(Guid cardId) =>
        Decks.Values
            .Where(deck => deck.Cards.Any(card => card.Id == cardId))
            .Select(deck => deck.Id)
            .ToArray();

    Dictionary<string, Guid> IAnkiIdStore.ReadAll() => new(AnkiIds);

    public void Add(string ankiId, Guid guid) => AnkiIds.TryAdd(ankiId, guid);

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

    IReadOnlyList<StoredQuestInstance> IQuestStore.ReadWeek(DateOnly weekStart) =>
        QuestInstances.TryGetValue(weekStart, out List<StoredQuestInstance>? instances)
            ? instances.ToArray()
            : Array.Empty<StoredQuestInstance>();

    void IQuestStore.SaveWeek(DateOnly weekStart, IReadOnlyList<StoredQuestInstance> instances) =>
        QuestInstances[weekStart] = instances.ToList();

    int IHighscoreStore.Read(Guid accountId, string gameId) =>
        Highscores.TryGetValue((accountId, gameId), out int highscore) ? highscore : 0;

    void IHighscoreStore.Upsert(Guid accountId, string gameId, int highscore) =>
        Highscores[(accountId, gameId)] = highscore;

    public AnkiImporter CreateImporter() => new(
        new ProgressService(),
        new AnkiIdMapper(this),
        this,
        this,
        this);
}
