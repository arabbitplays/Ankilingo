using System;
using System.IO;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.progression;

namespace Ankilingo.Tests;

public class LevelProgressionTests
{
    [TestCase(100, 180L)]
    [TestCase(20, 36L)]
    [TestCase(1, 2L)]
    [TestCase(2, 4L)]
    [TestCase(3, 5L)]
    [TestCase(4, 7L)]
    [TestCase(5, 9L)]
    [TestCase(0, 0L)]
    [TestCase(-10, 0L)]
    public void XpFromCoins_RoundsAwayFromZeroAndClampsNonPositive(int coins, long expectedXp)
    {
        Assert.That(LevelProgression.XpFromCoins(coins), Is.EqualTo(expectedXp));
    }

    [TestCase(1, 120L)]
    [TestCase(2, 240L)]
    [TestCase(3, 360L)]
    [TestCase(4, 480L)]
    [TestCase(10, 1200L)]
    public void NeedForLevel_Follows100Times1Point2TimesLevel(int level, long expectedNeed)
    {
        Assert.That(LevelProgression.NeedForLevel(level), Is.EqualTo(expectedNeed));
    }

    [TestCase(1, 0L)]
    [TestCase(2, 120L)]
    [TestCase(3, 360L)]
    [TestCase(4, 720L)]
    [TestCase(5, 1200L)]
    [TestCase(11, 6600L)]
    public void TotalXpForLevel_MatchesCumulativeSum(int level, long expectedTotal)
    {
        Assert.That(LevelProgression.TotalXpForLevel(level), Is.EqualTo(expectedTotal));
    }

    [TestCase(0L, 1)]
    [TestCase(119L, 1)]
    [TestCase(120L, 2)]
    [TestCase(180L, 2)]
    [TestCase(359L, 2)]
    [TestCase(360L, 3)]
    [TestCase(719L, 3)]
    [TestCase(720L, 4)]
    public void GetLevel_HandlesExactBoundaries(long xp, int expectedLevel)
    {
        Assert.That(LevelProgression.GetLevel(xp), Is.EqualTo(expectedLevel));
    }

    [Test]
    public void GetProgress_ReturnsExpectedFractionsAtBaseMidAndNearThreshold()
    {
        LevelProgress atBase = LevelProgression.GetProgress(120);
        Assert.That(atBase.Level, Is.EqualTo(2));
        Assert.That(atBase.XpIntoLevel, Is.EqualTo(0));
        Assert.That(atBase.XpForNextLevel, Is.EqualTo(240));
        Assert.That(atBase.Fraction, Is.EqualTo(0d).Within(1e-9));

        LevelProgress atMid = LevelProgression.GetProgress(180);
        Assert.That(atMid.Level, Is.EqualTo(2));
        Assert.That(atMid.XpIntoLevel, Is.EqualTo(60));
        Assert.That(atMid.XpForNextLevel, Is.EqualTo(240));
        Assert.That(atMid.Fraction, Is.EqualTo(0.25d).Within(1e-9));

        LevelProgress nearEnd = LevelProgression.GetProgress(359);
        Assert.That(nearEnd.Level, Is.EqualTo(2));
        Assert.That(nearEnd.XpIntoLevel, Is.EqualTo(239));
        Assert.That(nearEnd.Fraction, Is.EqualTo(239d / 240d).Within(1e-9));
    }

    [TestCase(1, 0)]
    [TestCase(10, 0)]
    [TestCase(11, 1)]
    [TestCase(20, 1)]
    [TestCase(21, 2)]
    [TestCase(91, 9)]
    [TestCase(100, 9)]
    [TestCase(101, 10)]
    [TestCase(190, 18)]
    [TestCase(191, 19)]
    [TestCase(200, 19)]
    [TestCase(250, 19)]
    public void GetTierIndex_MapsTenLevelsPerTierAndClampsAtTwenty(int level, int expectedTier)
    {
        Assert.That(LevelProgression.GetTierIndex(level), Is.EqualTo(expectedTier));
    }

    [Test]
    public void LevelTiers_HasTwentyColorsAndAllBorderAssetsExist()
    {
        Assert.That(LevelTiers.HexColors, Has.Length.EqualTo(20));
        Assert.That(LevelTiers.BorderAssetUris, Has.Length.EqualTo(20));

        string repoBordersDir = Path.GetFullPath(
            Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "Ankilingo", "Assets", "AccountBorders"));

        for (int tier = 1; tier <= 20; tier++)
        {
            string expectedName = $"account_border_{tier}.png";
            Assert.That(LevelTiers.BorderAssetUris[tier - 1], Does.EndWith("/" + expectedName));
            Assert.That(File.Exists(Path.Combine(repoBordersDir, expectedName)), Is.True, $"Missing border asset: {expectedName}");
        }
    }

    [Test]
    public void SequencePlanner_SingleLevelJump_EmitsFillRevealCarry()
    {
        var steps = LevelUpSequencePlanner.Plan(0, 180);

        Assert.That(steps, Has.Count.EqualTo(2));
        Assert.That(steps[0].Level, Is.EqualTo(1));
        Assert.That(steps[0].StartFraction, Is.EqualTo(0d).Within(1e-9));
        Assert.That(steps[0].EndFraction, Is.EqualTo(1d).Within(1e-9));
        Assert.That(steps[0].LevelAfterFill, Is.EqualTo(2));

        Assert.That(steps[1].Level, Is.EqualTo(2));
        Assert.That(steps[1].StartFraction, Is.EqualTo(0d).Within(1e-9));
        Assert.That(steps[1].EndFraction, Is.EqualTo(60d / 240d).Within(1e-9));
        Assert.That(steps[1].LevelAfterFill, Is.Null);
    }

    [Test]
    public void SequencePlanner_MultiLevelJump_EmitsTwoRevealsAndCorrectCarry()
    {
        // Level 1: [0, 120), Level 2: [120, 360), Level 3: [360, 720)
        var steps = LevelUpSequencePlanner.Plan(100, 460);

        Assert.That(steps, Has.Count.EqualTo(3));
        Assert.That(steps.Count(step => step.LevelAfterFill.HasValue), Is.EqualTo(2));
        Assert.That(steps[0].LevelAfterFill, Is.EqualTo(2));
        Assert.That(steps[1].LevelAfterFill, Is.EqualTo(3));
        Assert.That(steps[2].Level, Is.EqualTo(3));
        Assert.That(steps[2].StartFraction, Is.EqualTo(0d).Within(1e-9));
        Assert.That(steps[2].EndFraction, Is.EqualTo(100d / 360d).Within(1e-9));
        Assert.That(steps[2].LevelAfterFill, Is.Null);
    }

    [Test]
    public void Account_AddXp_ValidatesNegativeAndOverflow()
    {
        var account = new Account(Guid.NewGuid(), "Alice", Streak.Empty, 0, 0, xp: 100);
        Assert.Throws<ArgumentOutOfRangeException>(() => account.AddXp(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => account.AddXp(long.MaxValue));

        account.AddXp(50);
        Assert.That(account.Xp, Is.EqualTo(150));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Account(Guid.NewGuid(), "Bob", Streak.Empty, 0, 0, xp: -5));
    }
}
