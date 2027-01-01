using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Accounts;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Cards;

/// <summary>
///     The account-scoped <see cref="ICardStore" />: joins shared card content with the learning
///     progress of the account in <see cref="AccountContext" />. Cards the account has never
///     studied come back untouched and due.
/// </summary>
public sealed class AccountCardStore : ICardStore
{
    private readonly AccountContext _account;
    private readonly ICardContentStore _contentStore;
    private readonly ICardProgressStore _progressStore;
    private readonly IUnitOfWork _unitOfWork;

    public AccountCardStore(
        ICardContentStore contentStore,
        ICardProgressStore progressStore,
        AccountContext account,
        IUnitOfWork unitOfWork)
    {
        _contentStore = contentStore ?? throw new ArgumentNullException(nameof(contentStore));
        _progressStore = progressStore ?? throw new ArgumentNullException(nameof(progressStore));
        _account = account ?? throw new ArgumentNullException(nameof(account));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public Card? Read(Guid id)
    {
        CardContent? content = _contentStore.Read(id);
        return content is null
            ? null
            : Card.Create(content, _progressStore.Read(id, _account.AccountId) ?? NewProgress(id));
    }

    public bool HasProgress(Guid id) => _progressStore.Read(id, _account.AccountId) is not null;

    public IReadOnlyList<Card> ReadAllDueBefore(DateTimeOffset time) =>
        WithProgress(_contentStore.ReadAll(), _progressStore.ReadAll(_account.AccountId))
            .Where(card => card.DueUtc <= time)
            .ToArray();

    public IReadOnlyList<Card> ReadAllFromDeck(Guid deckId) => WithProgress(_contentStore.ReadAllFromDeck(deckId));

    public IReadOnlyList<Card> ReadAllFromNote(Guid noteId) => WithProgress(_contentStore.ReadAllFromNote(noteId));

    public void Upsert(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _unitOfWork.Run(() =>
        {
            _contentStore.Upsert(CardContent.FromCard(card));
            _progressStore.Upsert(CardProgress.FromCard(card, _account.AccountId));
        });
    }

    /// <summary>Deletes the card for every account; other accounts' progress goes with it.</summary>
    public void Delete(Guid id)
    {
        _unitOfWork.Run(() =>
        {
            _progressStore.Delete(id, _account.AccountId);
            _contentStore.Delete(id);
        });
    }

    private IReadOnlyList<Card> WithProgress(IReadOnlyList<CardContent> contents) =>
        contents.Count == 0
            ? []
            : WithProgress(contents, _progressStore.ReadMany(_account.AccountId, contents.Select(card => card.Id).ToArray()));

    private IReadOnlyList<Card> WithProgress(IReadOnlyList<CardContent> contents, IReadOnlyList<CardProgress> progress)
    {
        var progressByCardId = progress.ToDictionary(entry => entry.CardId);
        return contents
            .Select(content => Card.Create(content, progressByCardId.GetValueOrDefault(content.Id) ?? NewProgress(content.Id)))
            .ToArray();
    }

    private CardProgress NewProgress(Guid cardId) => CardProgress.NotStudied(cardId, _account.AccountId);
}
