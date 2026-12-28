using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Ankilingo.ViewModels;
using Ankilingo.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Ankilingo;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var options = ProgramOptions.Parse(desktop.Args ?? []);
            var services = ServiceConfig.BuildServices(options);
            var mainViewModel = services.GetRequiredService<MainViewModel>();
            desktop.MainWindow = new MainWindow(mainViewModel);

            desktop.Exit += (_, _) => services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
