using Ankilingo.Models.Accounts;

namespace Ankilingo.ViewModels;

public sealed record CalendarDayViewModel(
    int Day,
    CalendarDayKind Kind,
    bool IsInCurrentMonth,
    bool IsToday)
{
    public bool IsFlame => Kind == CalendarDayKind.Flame;
    public bool IsFrozenFlame => Kind == CalendarDayKind.FrozenFlame;
    public double Opacity => IsInCurrentMonth ? 1.0 : 0.35;

    public string Label => Kind switch
    {
        CalendarDayKind.Flame => "🔥",
        CalendarDayKind.FrozenFlame => "❄️",
        _ => Day.ToString(),
    };
}
