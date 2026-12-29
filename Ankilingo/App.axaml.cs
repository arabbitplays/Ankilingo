using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Ankilingo.ViewModels;
using Ankilingo.Views;
using Microsoft.Extensions.DependencyInjection;
using NLog;

namespace Ankilingo;

public partial class App : Application
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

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
            var options = ProgramOptions.Parse(desktop.Args ?? []);
            var services = ServiceConfig.BuildServices(options);
            Services = services;
            var mainViewModel = services.GetRequiredService<MainViewModel>();
            desktop.MainWindow = new MainWindow(mainViewModel);
            Logger.Info("Application started.");

            desktop.Exit += (_, _) =>
            {
                Logger.Info("Application stopped.");
                services.Dispose();
                LogManager.Shutdown();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
