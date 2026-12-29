using System;
using System.Collections.Generic;
using Ankilingo.Models.events;

namespace Ankilingo.Models.quests;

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
    private static readonly Guid FlawlessHardModeId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000009");
    private static readonly Guid StandardCardsCompletedId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000010");
    private static readonly Guid MatchingPairsMatchedId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000011");
    private static readonly Guid HardModeCardsCompletedId = Guid.Parse("a1a6c9f0-0000-4000-8000-000000000012");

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
                "Finish 3 standard learning sessions this week.",
                new QuestReward(100),
                3,
                (message, progress) => message is StandardSessionFinished ? progress + 1 : progress,
                QuestCategory.StandardSession),
            new Quest(
                LearnCardsId,
                "Card Collector",
                "Learn 40 cards in standard learning sessions this week.",
                new QuestReward(150),
                40,
                (message, progress) => message is StandardSessionFinished standard ? progress + standard.LearnedCards : progress,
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
                "Match 25 pairs in matching sessions this week.",
                new QuestReward(120),
                25,
                (message, progress) => message is MatchingSessionFinished matching ? progress + matching.MatchedCards : progress,
                QuestCategory.MatchingSession),
            new Quest(
                MatchingSessionsId,
                "Matching Marathon",
                "Finish 2 matching sessions this week.",
                new QuestReward(80),
                2,
                (message, progress) => message is MatchingSessionFinished ? progress + 1 : progress,
                QuestCategory.MatchingSession),
            new Quest(
                PerfectMatchingId,
                "Flawless Matcher",
                "Finish a matching session without any mistakes.",
                new QuestReward(100),
                1,
                (message, progress) => message is MatchingSessionFinished matching
                                      && matching.MatchedCards > 0
                                      && matching.Mistakes == 0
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
                "Complete 15 hard mode cards this week.",
                new QuestReward(130),
                15,
                (message, progress) => message is HardModeSessionFinished hardMode ? progress + hardMode.CompletedCards : progress,
                QuestCategory.HardMode),
            new Quest(
                FlawlessHardModeId,
                "Perfect Recall",
                "Finish a hard mode session without any false answers.",
                new QuestReward(110),
                1,
                (message, progress) => message is HardModeSessionFinished hardMode
                                      && hardMode.CompletedCards > 0
                                      && hardMode.FalseAnswers == 0
                    ? progress + 1
                    : progress,
                QuestCategory.HardMode),
            new Quest(
                StandardCardsCompletedId,
                "Steady Study",
                "Complete 25 cards in standard learning sessions this week.",
                new QuestReward(100),
                25,
                (message, progress) => message is StandardCardCompleted ? progress + 1 : progress,
                QuestCategory.StandardSession),
            new Quest(
                MatchingPairsMatchedId,
                "Matchmaker",
                "Match 30 pairs this week.",
                new QuestReward(120),
                30,
                (message, progress) => message is MatchingPairMatched ? progress + 1 : progress,
                QuestCategory.MatchingSession),
            new Quest(
                HardModeCardsCompletedId,
                "Hard Mode Grinder",
                "Correctly complete 20 hard mode cards this week.",
                new QuestReward(140),
                20,
                (message, progress) => message is HardModeCardCompleted ? progress + 1 : progress,
                QuestCategory.HardMode),
        ];
    }
}
