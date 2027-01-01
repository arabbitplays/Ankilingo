namespace Ankilingo.Models.Events.Messages;

public sealed record XpGained(
    int Coins,
    long XpAmount,
    long PreviousXp,
    long NewXp,
    long BaseXp = 0,
    bool IsDoubleXp = false,
    int DoubleXpHoursAdded = 0) : EventMessage;
