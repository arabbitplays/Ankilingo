using System;
using Ankilingo.Models.Accounts;
using Ankilingo.Services.Accounts;
using Ankilingo.Util;
using Ankilingo.ViewModels;
using Ankilingo.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using NLog;

namespace Ankilingo;

public partial class App : Application
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private AccountScope? _accountScope;

    /// <summary>Services of the logged-in account's scope, for views that resolve their own dependencies.</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
#if DEBUG
        this.AttachDeveloperTools();
#endif
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (ThemePreference.Load() is { } theme)
                RequestedThemeVariant = theme;

            var options = ProgramOptions.Parse(desktop.Args ?? []);
            ServiceProvider services = ServiceConfig.BuildServices(options);
            var accountRegistry = services.GetRequiredService<AccountRegistry>();

            if (accountRegistry.FindAccountToLogIn() is { } account)
            {
                desktop.MainWindow = LogIn(services, account);
            }
            else
            {
                desktop.MainWindow = CreateRegisterWindow(accountRegistry, registered =>
                {
                    Window registerWindow = desktop.MainWindow!;
                    desktop.MainWindow = LogIn(services, registered);
                    desktop.MainWindow.Show();
                    registerWindow.Close();
                });
            }

            Logger.Info("Application started.");

            desktop.Exit += (_, _) =>
            {
                Logger.Info("Application stopped.");
                _accountScope?.Dispose();
                services.Dispose();
                LogManager.Shutdown();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private MainWindow LogIn(IServiceProvider services, Account account)
    {
        _accountScope = services.GetRequiredService<IAccountScopeFactory>().CreateScope(account.Id);
        Services = _accountScope.Services;
        return new MainWindow(_accountScope.GetRequiredService<MainViewModel>());
    }

    private static Window CreateRegisterWindow(AccountRegistry accountRegistry, Action<Account> onRegistered) =>
        new()
        {
            Title = "Ankilingo",
            Width = 480,
            Height = 360,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new RegisterViewModel(accountRegistry, onRegistered)
        };
}
