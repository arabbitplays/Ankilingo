using System;
using System.Threading;
using System.Threading.Tasks;
using Ankilingo.Models.accounts;
using Ankilingo.Models.helper;
using Ankilingo.Models.helper.sprites;
using Avalonia.Threading;
using NLog;

namespace Ankilingo.Services.Helper;

public class HelperService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string BanterHelperId = "banter";
    private const double BanterChance = 0.3;
    private const double BanterDelayMuSeconds = 256.0;
    private const double BanterDelaySigmaSeconds = 32.0;

    private readonly HelperRepository _repository;
    private readonly GlobalHelperState _state;
    private readonly IMutedHelperStore _mutedHelperStore;
    private readonly AccountService _accountService;
    private readonly Random _rng = new();

    private CancellationTokenSource? _banterCts;

    public HelperService(
        HelperRepository repository,
        GlobalHelperState state,
        IMutedHelperStore mutedHelperStore,
        AccountService accountService)
    {
        _repository = repository;
        _state = state;
        _mutedHelperStore = mutedHelperStore;
        _accountService = accountService;
    }

    public SpriteSet CurrentSpriteSet { get; private set; } = new HelperSpriteSet();

    public void SetSpriteSet(string name)
    {
        CurrentSpriteSet = new HelperSpriteSet(name);
    }

    public void Show(string id) => Enqueue(id, next: false);

    public void ShowNext(string id) => Enqueue(id, next: true);

    private void Enqueue(string id, bool next)
    {
        if (HelperIsMuted(id))
            return;

        var helper = _repository.GetById(id);
        if (helper == null)
        {
            Logger.Warn("Helper '{0}' not found.", id);
            return;
        }

        if (helper.ShowOnce && helper.HasBeenShown)
            return;

        if (_state.Contains(helper))
            return;

        helper.HasBeenShown = true;
        if (next)
            _state.EnqueueNext(helper);
        else
            _state.Enqueue(helper);
    }

    public void TryBanter()
    {
        if (_rng.NextDouble() >= BanterChance)
            return;

        CancelBanter();
        var cts = new CancellationTokenSource();
        _banterCts = cts;

        var delaySeconds = Math.Max(0.0, SampleNormal(BanterDelayMuSeconds, BanterDelaySigmaSeconds));

        _ = Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token)
            .ContinueWith(
                _ => Dispatcher.UIThread.Post(() => Show(BanterHelperId)),
                cts.Token,
                TaskContinuationOptions.OnlyOnRanToCompletion,
                TaskScheduler.Default);
    }

    public void CancelBanter()
    {
        _banterCts?.Cancel();
        _banterCts?.Dispose();
        _banterCts = null;
    }

    private double SampleNormal(double mu, double sigma)
    {
        var u1 = 1.0 - _rng.NextDouble();
        var u2 = 1.0 - _rng.NextDouble();
        var standardNormal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        return mu + sigma * standardNormal;
    }

    public void MuteHelper(string name)
    {
        Account? account = _accountService.GetAccount();
        if (account is null)
        {
            Logger.Warn("Cannot mute helper '{0}' without an active account.", name);
            return;
        }

        _mutedHelperStore.AddMutedHelper(account.Id, name);
    }

    public bool HelperIsMuted(string name)
    {
        Account? account = _accountService.GetAccount();
        return account is not null && _mutedHelperStore.IsMuted(account.Id, name);
    }
}
