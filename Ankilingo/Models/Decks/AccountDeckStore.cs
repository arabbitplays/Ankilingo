using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;

namespace Ankilingo.Models.Decks;

/// <summary>
///     The account-scoped <see cref="IDeckStore" />: shared deck data combined with whether the
///     account in <see cref="AccountContext" /> has unlocked each deck.
/// </summary>
public sealed class AccountDeckStore : IDeckStore
{
    private readonly AccountContext _account;
    private readonly ISharedDeckStore _decks;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDeckUnlockStore _unlocks;

    public AccountDeckStore(
        ISharedDeckStore decks,
        IDeckUnlockStore unlocks,
        AccountContext account,
        IUnitOfWork unitOfWork)
    {
        _decks = decks ?? throw new ArgumentNullException(nameof(decks));
        _unlocks = unlocks ?? throw new ArgumentNullException(nameof(unlocks));
        _account = account ?? throw new ArgumentNullException(nameof(account));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public Deck? Read(Guid id) => _decks.Read(id) is { } deck ? WithState([deck])[0] : null;

    public Deck[] ReadAll() => WithState(_decks.ReadAll());

    public Deck[] ReadByCollection(Guid collectionId) => WithState(_decks.ReadByCollection(collectionId));

    public void Upsert(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        _unitOfWork.Run(() =>
        {
            _decks.Upsert(deck);
            _unlocks.SetUnlocked(_account.AccountId, deck.Id, deck.State == DeckState.UNLOCKED);
        });
    }

    public void SetState(Guid deckId, DeckState state) =>
        _unlocks.SetUnlocked(_account.AccountId, deckId, state == DeckState.UNLOCKED);

    public void Delete(Guid id) => _decks.Delete(id);

    public void Rename(Guid deckId, string name) => _decks.Rename(deckId, name);

    public void EnsureDeck(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        _unitOfWork.Run(() =>
        {
            bool isNew = _decks.Read(deck.Id) is null;
            _decks.EnsureDeck(deck);
            if (isNew && deck.State == DeckState.UNLOCKED)
                _unlocks.SetUnlocked(_account.AccountId, deck.Id, unlocked: true);
        });
    }

    public void AddNoteToDeck(Guid deckId, Guid noteId) => _decks.AddNoteToDeck(deckId, noteId);

    public void RemoveNoteFromDeck(Guid deckId, Guid noteId) => _decks.RemoveNoteFromDeck(deckId, noteId);

    public IReadOnlyList<Guid> ReadDeckIdsForNote(Guid noteId) => _decks.ReadDeckIdsForNote(noteId);

    public IReadOnlyList<Guid> ReadNoteIdsForDeck(Guid deckId) => _decks.ReadNoteIdsForDeck(deckId);

    private Deck[] WithState(Deck[] decks)
    {
        if (decks.Length == 0)
            return decks;

        IReadOnlySet<Guid> unlocked = _unlocks.ReadUnlockedDeckIds(_account.AccountId);
        foreach (Deck deck in decks.Where(deck => unlocked.Contains(deck.Id)))
            deck.Unlock();
        return decks;
    }
}
