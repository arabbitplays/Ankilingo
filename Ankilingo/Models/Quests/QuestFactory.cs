using System;
using System.Collections.Generic;
using Ankilingo.Models.Events.Messages;

namespace Ankilingo.Models.Quests;

/// <summary>Creates the repository with all available quest definitions.</summary>
public sealed class QuestFactory
{
    private static readonly Guid CompleteLearningSessionsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000001");
    private static readonly Guid LearnCardsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000002");
    private static readonly Guid CarefulSessionId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000003");
    private static readonly Guid MatchingPairsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000004");
    private static readonly Guid MatchingSessionsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000005");
    private static readonly Guid PerfectMatchingId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000006");
    private static readonly Guid HardModeSessionsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000007");
    private static readonly Guid HardModeCardsId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000008");
    private static readonly Guid MatchingStreakId = Guid.Parse("a1a6c9f0-0000-4000-8000-00000000000a");

    public QuestRepository CreateRepository(Random? random = null)
    {
        return new QuestRepository(CreateQuests(), random);
    }

    public IReadOnlyList<Quest> CreateQuests()
    {
        return
        [
            new Quest(
                CompleteLearningSessionsId,
                "Weekly Learner",
                "Finish 3 standard learning sessions.",
                new QuestReward(100),
                3,
                (message, progress) => message is StandardSessionFinished ? progress + 1 : progress,
                QuestCategory.StandardSession),
            new Quest(
                LearnCardsId,
                "Card Collector",
                "Learn 300 cards in standard learning sessions.",
                new QuestReward(150),
                300,
                (message, progress) => message is StandardCardCompleted ? progress + 1 : progress,
                QuestCategory.StandardSession),
            new Quest(
                CarefulSessionId,
                "Focused Mind",
                "Finish a standard learning session without any lapses.",
                new QuestReward(75),
                1,
                (message, progress) => message is StandardSessionFinished standard
                                      && standard.LearnedCards > 0
                                      && standard.Lapses == 0
                    ? progress + 1
                    : progress,
                QuestCategory.StandardSession),
            new Quest(
                MatchingPairsId,
                "Pair Master",
                "Match 250 pairs in matching sessions.",
                new QuestReward(120),
                250,
                (message, progress) => message is MatchingPairMatched ? progress + 1 : progress,
                QuestCategory.MatchingSession),
            new Quest(
                MatchingSessionsId,
                "Matching Marathon",
                "Finish 5 matching sessions.",
                new QuestReward(80),
                5,
                (message, progress) => message is MatchingSessionFinished ? progress + 1 : progress,
                QuestCategory.MatchingSession),
            new Quest(
                PerfectMatchingId,
                "Flawless Matcher",
                "Finish 2 matching session without any mistakes.",
                new QuestReward(100),
                2,
                (message, progress) => message is MatchingSessionFinished matching
                                      && matching.MatchedCards > 0
                                      && matching.Mistakes == 0
                    ? progress + 1
                    : progress,
                QuestCategory.MatchingSession),
            new Quest(
                MatchingStreakId,
                "Unbroken Chain",
                "Get a 30 card streak in a matching session.",
                new QuestReward(150),
                1,
                (message, progress) => message is MatchingSessionFinished matching
                                      && matching.LongestStreak >= 30
                    ? progress + 1
                    : progress,
                QuestCategory.MatchingSession),
            new Quest(
                HardModeSessionsId,
                "Hard Mode Habit",
                "Finish 2 hard mode sessions this week.",
                new QuestReward(90),
                2,
                (message, progress) => message is HardModeSessionFinished ? progress + 1 : progress,
                QuestCategory.HardMode),
            new Quest(
                HardModeCardsId,
                "Toughest Cards",
                "Complete 30 hard mode cards this week.",
                new QuestReward(130),
                30,
                (message, progress) => message is HardModeCardCompleted ? progress + 1 : progress,
                QuestCategory.HardMode),
        ];
    }
}
