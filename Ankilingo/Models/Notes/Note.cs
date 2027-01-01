using System;
using System.Collections.Generic;
using System.Linq;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Models.Notes;

public enum NoteType
{
    Simple = 0,
    BothDirections = 1
}

public class Note
{
    public Note(
        Guid id,
        string frontside,
        string backside,
        NoteType type = NoteType.Simple,
        string notes = "")
    {
        Id = id;
        Frontside = frontside;
        Backside = backside;
        Type = type;
        Notes = notes ?? string.Empty;
    }

    private readonly List<Card> _cards = new();

    public Guid Id { get; private set; }
    public string Frontside { get; private set; }
    public string Backside { get; private set; }
    public NoteType Type { get; private set; }
    public string Notes { get; private set; }
    public IReadOnlyList<Card> Cards => _cards;

    public void SetCards(IEnumerable<Card> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        _cards.Clear();
        _cards.AddRange(cards);
    }

    public void AddCard(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (_cards.All(existing => existing.Id != card.Id))
            _cards.Add(card);
    }

    public void RemoveCard(Guid cardId)
    {
        _cards.RemoveAll(card => card.Id == cardId);
    }

    public bool HasCard(Guid cardId) => _cards.Any(card => card.Id == cardId);

    public void Update(string frontside, string backside, string notes, NoteType? type = null)
    {
        Frontside = frontside ?? string.Empty;
        Backside = backside ?? string.Empty;
        Notes = notes ?? string.Empty;
        if (type.HasValue)
            Type = type.Value;
    }

    public void ChangeType(NoteType type)
    {
        Type = type;
    }

    /// <summary>Returns whether this note generates a card for the given template index.</summary>
    public bool SupportsTemplate(int templateIdx) =>
        templateIdx == 0 || (templateIdx == 1 && Type == NoteType.BothDirections);

    public string GetFrontside(int templateIdx = 0) =>
        templateIdx == 1 ? Backside : Frontside;

    public string GetBackside(int templateIdx = 0) =>
        templateIdx == 1 ? Frontside : Backside;

    /// <summary>Generates a card from this note using the note's template orientation.</summary>
    public Card GenerateCard(int templateIdx = 0) =>
        GenerateCard(Guid.NewGuid(), Progress.Create(), DateTimeOffset.UtcNow, templateIdx);

    public Card GenerateCard(
        Guid cardId,
        Progress progress,
        DateTimeOffset dueUtc,
        int templateIdx = 0,
        int lapses = 0)
    {
        if (!SupportsTemplate(templateIdx))
            throw new ArgumentOutOfRangeException(nameof(templateIdx), templateIdx,
                "This note does not support the requested card template.");

        return new Card(
            cardId,
            Id,
            progress,
            dueUtc,
            GetFrontside(templateIdx),
            GetBackside(templateIdx),
            templateIdx,
            lapses,
            Notes);
    }

    /// <summary>Propagates this note's content to one of its existing cards.</summary>
    public void ApplyTo(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (card.NoteId != Id)
            return;

        card.UpdateContent(GetFrontside(card.TemplateIdx), GetBackside(card.TemplateIdx), Notes);
    }

    public static Note Create(
        string frontside,
        string backside,
        NoteType type = NoteType.Simple,
        string notes = "")
    {
        return new Note(Guid.NewGuid(), frontside, backside, type, notes);
    }
}
