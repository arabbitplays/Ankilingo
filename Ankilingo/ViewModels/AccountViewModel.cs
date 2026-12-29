using System;
using System.Globalization;
using Ankilingo.Animations;
using Ankilingo.Models.accounts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class AccountViewModel : ViewModelBase
{
    public const int CalendarCellCount = 42;

    private readonly AccountService? _accountService;
    private readonly ShoppingService? _shoppingService;
    private readonly Action? _goBack;
    private readonly Action? _openShop;
    private AccountInfo _accountInfo;

    public AccountViewModel() : this(null!, null!, null, null, null)
    {
    }

    public AccountViewModel(AccountService accountService, AccountInfo accountInfo, Action? goBack = null)
        : this(accountService, accountInfo, goBack, null, null)
    {
    }

    public AccountViewModel(
        AccountService accountService,
        AccountInfo accountInfo,
        Action? goBack,
        ShoppingService? shoppingService)
        : this(accountService, accountInfo, goBack, shoppingService, null)
    {
    }

    public AccountViewModel(
        AccountService accountService,
        AccountInfo accountInfo,
        Action? goBack,
        ShoppingService? shoppingService,
        Action? openShop)
    {
        _accountService = accountService;
        _accountInfo = accountInfo ?? throw new ArgumentNullException(nameof(accountInfo));
        _shoppingService = shoppingService ?? new ShoppingService();
        _goBack = goBack;
        _openShop = openShop;
        DisplayedMonth = new DateOnly(accountInfo.Today.Year, accountInfo.Today.Month, 1);
        RebuildCalendar();
    }

    [ObservableProperty]
    private DateOnly _displayedMonth;

    [ObservableProperty]
    private CalendarDayViewModel[] _days = [];

    public string StreakIcon => "🔥";
    public string FreezeIcon => "❄️";
    public string StreakAnimationPath => LottieAnimations.StreakFlame;
    public bool HasStreak => StreakLength > 0;

    public string Name => _accountInfo.Name;
    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : StringInfo.GetNextTextElement(Name).ToUpperInvariant();
    public int StreakLength => _accountInfo.StreakLength;
    public int Coins => _accountInfo.Coins;
    public int StreakFreezes => _accountInfo.StreakFreezes;
    public string StreakFreezesDisplay => $"{StreakFreezes}/{Account.MaxStreakFreezes}";
    public int StreakFreezePrice => ShoppingService.StreakFreezePrice;
    public string StreakFreezePriceDisplay => $"{StreakFreezePrice} Marx";
    public bool HasMaxStreakFreezes => StreakFreezes >= Account.MaxStreakFreezes;
    public bool CanBuyStreakFreeze =>
        _accountService is not null
        && _shoppingService is not null
        && !HasMaxStreakFreezes
        && Coins >= StreakFreezePrice;

    public string MonthTitle => DisplayedMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    public bool CanGoToPreviousMonth => DisplayedMonth > new DateOnly(1, 1, 1);
    public bool CanGoToNextMonth => DisplayedMonth < new DateOnly(9999, 12, 1);

    /// <summary>Reloads the account info (reconciling the streak) and rebuilds the calendar.</summary>
    public void Refresh()
    {
        if (_accountService is null)
        {
            return;
        }

        AccountInfo? updated = _accountService.GetAccountInfo();
        if (updated is not null && updated.AccountId == _accountInfo.AccountId)
        {
            _accountInfo = updated;
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(Initial));
            OnPropertyChanged(nameof(StreakLength));
            OnPropertyChanged(nameof(HasStreak));
            OnPropertyChanged(nameof(Coins));
            OnPropertyChanged(nameof(StreakFreezes));
            OnPropertyChanged(nameof(StreakFreezesDisplay));
            OnPropertyChanged(nameof(HasMaxStreakFreezes));
            OnPropertyChanged(nameof(CanBuyStreakFreeze));
            RebuildCalendar();
        }
    }

    [RelayCommand]
    private void PreviousMonth()
    {
        if (!CanGoToPreviousMonth)
        {
            return;
        }

        DisplayedMonth = DisplayedMonth.AddMonths(-1);
        RebuildCalendar();
    }

    [RelayCommand]
    private void NextMonth()
    {
        if (!CanGoToNextMonth)
        {
            return;
        }

        DisplayedMonth = DisplayedMonth.AddMonths(1);
        RebuildCalendar();
    }

    [RelayCommand]
    private void GoBack() => _goBack?.Invoke();

    [RelayCommand]
    private void OpenShop() => _openShop?.Invoke();

    [RelayCommand]
    private void BuyStreakFreeze()
    {
        if (_accountService is null || _shoppingService is null)
        {
            return;
        }

        Account? account = _accountService.GetAccount();
        if (account is not null && _shoppingService.BuyStreakFreezes(account, 1))
        {
            _accountService.SaveAccount(account);
            Refresh();
        }
    }

    partial void OnDisplayedMonthChanged(DateOnly value)
    {
        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(CanGoToPreviousMonth));
        OnPropertyChanged(nameof(CanGoToNextMonth));
    }

    private void RebuildCalendar()
    {
        // Monday-first grid with 6 full weeks.
        int leadingDays = ((int)DisplayedMonth.DayOfWeek + 6) % 7;
        DateOnly gridStart = DisplayedMonth.AddDays(-leadingDays);

        var days = new CalendarDayViewModel[CalendarCellCount];
        for (int i = 0; i < CalendarCellCount; i++)
        {
            long dayNumber = (long)gridStart.DayNumber + i;
            if (dayNumber < DateOnly.MinValue.DayNumber || dayNumber > DateOnly.MaxValue.DayNumber)
            {
                days[i] = new CalendarDayViewModel(0, CalendarDayKind.Number, false, false);
                continue;
            }

            DateOnly date = DateOnly.FromDayNumber((int)dayNumber);
            bool isInCurrentMonth = date.Year == DisplayedMonth.Year && date.Month == DisplayedMonth.Month;
            CalendarDayKind kind = isInCurrentMonth
                ? _accountInfo.Streak.GetDayKind(date)
                : CalendarDayKind.Number;
            days[i] = new CalendarDayViewModel(date.Day, kind, isInCurrentMonth, date == _accountInfo.Today);
        }

        Days = days;
    }
}
