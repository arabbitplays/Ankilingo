using System;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events.Messages;
using NLog;

namespace Ankilingo.Models.Events;

/// <summary>Logs event messages published through the <see cref="EventMessageQueue" />.</summary>
public sealed class EventLogger
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public void Subscribe(EventMessageQueue eventQueue)
    {
        ArgumentNullException.ThrowIfNull(eventQueue);
        eventQueue.Subscribe(LogEvent);
    }

    private static void LogEvent(EventMessage message)
    {
        switch (message)
        {
            case StandardCardCompleted:
            case MatchingPairMatched:
            case HardModeCardCompleted:
                break;
            case StandardSessionFinished standardSession:
                Logger.Info(
                    "Learning session finished: {0} cards learned, {1} lapses.",
                    standardSession.LearnedCards,
                    standardSession.Lapses);
                break;
            case MatchingSessionFinished matchingSession:
                Logger.Info(
                    "Matching session finished: {0} cards matched, {1} mistakes, longest correct streak {2}.",
                    matchingSession.MatchedCards,
                    matchingSession.Mistakes,
                    matchingSession.LongestStreak);
                break;
            case HardModeSessionFinished hardModeSession:
                Logger.Info(
                    "Hard mode session finished: {0} cards completed, {1} false answers.",
                    hardModeSession.CompletedCards,
                    hardModeSession.FalseAnswers);
                break;
            case NoteCreated noteCreated:
                Logger.Info(
                    "Note created: {0} ({1} cards) in deck {2}.",
                    noteCreated.Note.Id,
                    noteCreated.Cards.Count,
                    noteCreated.DeckId);
                break;
            case NoteEdited noteEdited:
                Logger.Info(
                    "Note edited: {0} ({1} updated, {2} created, {3} removed cards).",
                    noteEdited.Result.Note.Id,
                    noteEdited.Result.UpdatedCards.Count,
                    noteEdited.Result.CreatedCards.Count,
                    noteEdited.Result.RemovedCardIds.Count);
                break;
            case NoteDeleted noteDeleted:
                Logger.Info(
                    "Note deleted: {0} ({1} cards).",
                    noteDeleted.NoteId,
                    noteDeleted.CardIds.Count);
                break;
            case NoteMoved noteMoved:
                Logger.Info(
                    "Note moved: {0} ({1} cards) from [{2}] to deck {3}.",
                    noteMoved.NoteId,
                    noteMoved.CardIds.Count,
                    string.Join(", ", noteMoved.SourceDeckIds),
                    noteMoved.TargetDeckId);
                break;
            case DeckCreated deckCreated:
                Logger.Info(
                    "Deck created: {0} ({1}).",
                    deckCreated.Deck.Name,
                    deckCreated.Deck.Id);
                break;
            case DeckRenamed deckRenamed:
                Logger.Info(
                    "Deck renamed: {0} -> {1} ({2} decks).",
                    deckRenamed.OldPath,
                    deckRenamed.NewPath,
                    deckRenamed.DeckIds.Count);
                break;
            case DeckDeleted deckDeleted:
                Logger.Info(
                    "Deck deleted: {0} ({1} cards, {2} notes removed).",
                    deckDeleted.DeckId,
                    deckDeleted.Result.RemovedCardIds.Count,
                    deckDeleted.Result.RemovedNoteIds.Count);
                break;
            case DeckUpdated deckUpdated:
                Logger.Info(
                    "Deck updated: {0} ({1}, state {2}, {3} cards).",
                    deckUpdated.Deck.Name,
                    deckUpdated.Deck.Id,
                    deckUpdated.Deck.State,
                    deckUpdated.Deck.Cards.Count);
                break;
            case CollectionImported imported:
                Logger.Info(
                    "Collection imported: {0} added cards, {1} updated cards, {2} removed cards, " +
                    "{3} removed notes, {4} decks.",
                    imported.AddedCards.Count,
                    imported.UpdatedCards.Count,
                    imported.RemovedCardIds.Count,
                    imported.RemovedNoteIds.Count,
                    imported.Decks.Count);
                break;
            default:
                Logger.Info("Event message: {0}", message);
                break;
        }
    }
}
