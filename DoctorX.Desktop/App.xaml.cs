using System.Windows;
using DoctorX.Desktop.Services;
using DoctorX.Desktop.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DoctorX.Desktop;

/// <summary>
/// Application composition root configuring Dependency Injection and startup window.
/// </summary>
public partial class App : Application
{
    public IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        var mainWindow = Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    public static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IHealthContentService, LocalHealthContentService>();
        services.AddSingleton<IBackendApiClient, BackendApiClient>();

        services.AddSingleton<MainShellViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
