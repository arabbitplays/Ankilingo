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
        ];
    }
}
