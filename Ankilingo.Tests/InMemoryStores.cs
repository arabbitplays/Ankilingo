using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Import;
using Ankilingo.Models.accounts;
using Ankilingo.Models.backlog;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;

namespace Ankilingo.Tests;

internal sealed class InMemoryStores : ICardStore, INoteStore, IDeckStore, IAnkiIdStore, IAccountStore
{
    public Dictionary<Guid, Card> Cards { get; } = new();
    public Dictionary<Guid, Note> Notes { get; } = new();
    public Dictionary<Guid, Deck> Decks { get; } = new();
    public Dictionary<string, Guid> AnkiIds { get; } = new();
    public Dictionary<Guid, Account> Accounts { get; } = new();

    Card? ICardStore.Read(Guid id) => Cards.GetValueOrDefault(id);

    IReadOnlyList<Card> ICardStore.ReadAllDueBefore(DateTimeOffset time) =>
        Cards.Values.Where(card => card.DueUtc <= time).ToArray();

    IReadOnlyList<Card> ICardStore.ReadAllFromDeck(Guid deckId) =>
        Decks.TryGetValue(deckId, out var deck) ? deck.Cards.ToArray() : Array.Empty<Card>();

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

    Dictionary<string, Guid> IAnkiIdStore.ReadAll() => new(AnkiIds);

    public void Add(string ankiId, Guid guid) => AnkiIds.TryAdd(ankiId, guid);

    Account? IAccountStore.Read(Guid id) => Accounts.GetValueOrDefault(id);

    Account[] IAccountStore.ReadAll() => Accounts.Values.ToArray();

    void IAccountStore.Upsert(Account account) => Accounts[account.Id] = account;

    void IAccountStore.Delete(Guid id) => Accounts.Remove(id);

    public AnkiImporter CreateImporter() => new(
        new ProgressService(),
        new AnkiIdMapper(this),
        this,
        this,
        this);
}
