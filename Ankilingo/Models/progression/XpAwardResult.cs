namespace Ankilingo.Models.progression;

public sealed record XpAwardResult(
    int Coins,
    long XpGained,
    long PreviousXp,
    long NewXp,
    long BaseXp = 0,
    bool IsDoubleXp = false,
    int DoubleXpHoursAdded = 0)
{
    public long DisplayBaseXp => BaseXp > 0 ? BaseXp : (IsDoubleXp ? XpGained / 2 : XpGained);
    public int PreviousLevel => LevelProgression.GetLevel(PreviousXp);
    public int NewLevel => LevelProgression.GetLevel(NewXp);
    public int LevelsGained => NewLevel - PreviousLevel;
}
