using System;
using System.Linq;
using Ankilingo.Models.cards;
using Ankilingo.Models.collection;
using Ankilingo.Models.notes;
using Ankilingo.Models.progress;
using NUnit.Framework;

namespace Ankilingo.Tests;

public class NoteServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Note_OwnsCardGenerationAndOrientation()
    {
        var note = new Note(Guid.NewGuid(), "Front", "Back", NoteType.BothDirections, "Notes");

        Card forward = note.GenerateCard(0);
        Card reverse = note.GenerateCard(1);

        Assert.That(forward.NoteId, Is.EqualTo(note.Id));
        Assert.That(forward.Frontside, Is.EqualTo("Front"));
        Assert.That(forward.Backside, Is.EqualTo("Back"));
        Assert.That(forward.Notes, Is.EqualTo("Notes"));
        Assert.That(forward.TemplateIdx, Is.Zero);

        Assert.That(reverse.NoteId, Is.EqualTo(note.Id));
        Assert.That(reverse.Frontside, Is.EqualTo("Back"));
        Assert.That(reverse.Backside, Is.EqualTo("Front"));
        Assert.That(reverse.Notes, Is.EqualTo("Notes"));
        Assert.That(reverse.TemplateIdx, Is.EqualTo(1));

        var simple = new Note(Guid.NewGuid(), "Only front", "Only back", NoteType.Simple, "Simple notes");
        Assert.That(simple.SupportsTemplate(0), Is.True);
        Assert.That(simple.SupportsTemplate(1), Is.False);
        Assert.Throws<ArgumentOutOfRangeException>(() => simple.GenerateCard(1));
    }

    [Test]
    public void NoteService_GenerateCards_UsesNoteTemplatesForBothDirections()
    {
        var stores = new InMemoryStores();
        var service = new NoteService(stores, stores);
        var note = Note.Create("Front", "Back", NoteType.BothDirections, "Notes");

        service.GenerateCards(note);

        Assert.That(note.Cards, Has.Count.EqualTo(2));
        Assert.That(note.Cards[0].Frontside, Is.EqualTo("Front"));
        Assert.That(note.Cards[0].Backside, Is.EqualTo("Back"));
        Assert.That(note.Cards[0].Notes, Is.EqualTo("Notes"));
        Assert.That(note.Cards[1].Frontside, Is.EqualTo("Back"));
        Assert.That(note.Cards[1].Backside, Is.EqualTo("Front"));
        Assert.That(note.Cards[1].Notes, Is.EqualTo("Notes"));
        Assert.That(note.Cards[1].TemplateIdx, Is.EqualTo(1));
    }

    [Test]
    public void NoteService_UpdateNote_PropagatesToAllCardsAndPreservesProgress()
    {
        var stores = new InMemoryStores();
        var note = new Note(Guid.NewGuid(), "Old front", "Old back", NoteType.BothDirections, "Old notes");
        stores.Notes[note.Id] = note;
        Card forward = new(
            Guid.NewGuid(), note.Id, new Progress(ProgressState.BACKLOG, 3), Now.AddDays(2),
            "Old front", "Old back", 0, 4, "Old notes");
        Card reverse = new(
            Guid.NewGuid(), note.Id, new Progress(ProgressState.NEW, 1), Now.AddDays(1),
            "Old back", "Old front", 1, 2, "Old notes");
        stores.Cards[forward.Id] = forward;
        stores.Cards[reverse.Id] = reverse;
        var service = new NoteService(stores, stores);

        Note saved = service.UpdateNote(forward, "New front", "New back", "New notes");

        Assert.That(saved.Id, Is.EqualTo(note.Id));
        Assert.That(saved.Frontside, Is.EqualTo("New front"));
        Assert.That(saved.Backside, Is.EqualTo("New back"));
        Assert.That(saved.Notes, Is.EqualTo("New notes"));
        Assert.That(saved.Type, Is.EqualTo(NoteType.BothDirections));
        Assert.That(stores.Notes[note.Id].Frontside, Is.EqualTo("New front"));
        Assert.That(stores.Notes[note.Id].Notes, Is.EqualTo("New notes"));

        Assert.That(forward.Frontside, Is.EqualTo("New front"));
        Assert.That(forward.Backside, Is.EqualTo("New back"));
        Assert.That(forward.Notes, Is.EqualTo("New notes"));
        Assert.That(forward.Progress, Is.EqualTo(new Progress(ProgressState.BACKLOG, 3)));
        Assert.That(forward.DueUtc, Is.EqualTo(Now.AddDays(2)));
        Assert.That(forward.Lapses, Is.EqualTo(4));

        Assert.That(reverse.Frontside, Is.EqualTo("New back"));
        Assert.That(reverse.Backside, Is.EqualTo("New front"));
        Assert.That(reverse.Notes, Is.EqualTo("New notes"));
        Assert.That(reverse.Progress, Is.EqualTo(new Progress(ProgressState.NEW, 1)));
        Assert.That(reverse.DueUtc, Is.EqualTo(Now.AddDays(1)));
        Assert.That(reverse.Lapses, Is.EqualTo(2));
    }

    [Test]
    public void NoteService_DeleteNote_DeletesNoteAndAllItsCards()
    {
        var stores = new InMemoryStores();
        var deck = Deck.Create("Deck");
        var note = new Note(Guid.NewGuid(), "Front", "Back");
        stores.Notes[note.Id] = note;
        Card first = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Front", "Back");
        Card second = new(Guid.NewGuid(), note.Id, Progress.Create(), Now, "Back", "Front", 1);
        Card other = new(Guid.NewGuid(), Guid.NewGuid(), Progress.Create(), Now, "Other", "Card");
        stores.Cards[first.Id] = first;
        stores.Cards[second.Id] = second;
        stores.Cards[other.Id] = other;
        deck.AddCard(first);
        deck.AddCard(second);
        deck.AddCard(other);
        stores.Decks[deck.Id] = deck;
        var service = new NoteService(stores, stores);

        service.DeleteNote(note.Id);

        Assert.That(stores.Notes.ContainsKey(note.Id), Is.False);
        Assert.That(stores.Cards.ContainsKey(first.Id), Is.False);
        Assert.That(stores.Cards.ContainsKey(second.Id), Is.False);
        Assert.That(stores.Cards.ContainsKey(other.Id), Is.True);
        Assert.That(deck.Cards.Select(card => card.Id), Is.EqualTo(new[] { other.Id }));
    }

}
