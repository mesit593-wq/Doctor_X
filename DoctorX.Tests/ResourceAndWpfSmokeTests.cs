using System.Windows;
using DoctorX.Desktop;
using DoctorX.Desktop.ViewModels;
using DoctorX.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DoctorX.Tests;

[TestClass]
public class ResourceAndWpfSmokeTests
{
    private static readonly object AppLock = new();

    private static void EnsureWpfAppInitialized()
    {
        lock (AppLock)
        {
            if (Application.Current is null)
            {
                var app = new App();
                app.InitializeComponent();
            }
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                EnsureWpfAppInitialized();
                action();
            }
            catch (Exception ex)
            {
                caught = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (caught is not null)
        {
            throw new AssertFailedException($"STA execution failed: {caught}", caught);
        }
    }

    [TestMethod]
    public void AllLanguageDictionariesAndThemes_ShouldLoadAndContainCoreKeys()
    {
        RunOnStaThread(() =>
        {
            foreach (var code in new[] { "en", "am", "om", "ti", "so" })
            {
                var uri = new Uri($"pack://application:,,,/DoctorX.Desktop;component/Resources/Languages/Strings.{code}.xaml", UriKind.Absolute);
                var dict = new ResourceDictionary { Source = uri };
                Assert.IsNotNull(dict["App_Tagline"], $"Missing App_Tagline in {code}");
                Assert.IsNotNull(dict["Nav_Dashboard"], $"Missing Nav_Dashboard in {code}");
                Assert.IsNotNull(dict["Emerg_Title"], $"Missing Emerg_Title in {code}");
            }

            foreach (var theme in new[] { "LightTheme.xaml", "DarkTheme.xaml" })
            {
                var uri = new Uri($"pack://application:,,,/DoctorX.Desktop;component/Resources/Themes/{theme}", UriKind.Absolute);
                var dict = new ResourceDictionary { Source = uri };
                Assert.IsNotNull(dict["AppBackgroundBrush"], $"Missing AppBackgroundBrush in {theme}");
                Assert.IsNotNull(dict["EmergencyRedBrush"], $"Missing EmergencyRedBrush in {theme}");
            }
        });
    }

    [TestMethod]
    public void MainWindow_ShouldConstructAndSwitchLanguageThemeAndAllRoutesOnStaThread()
    {
        RunOnStaThread(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services);
            using var provider = services.BuildServiceProvider();

            var window = provider.GetRequiredService<MainWindow>();
            var shell = provider.GetRequiredService<MainShellViewModel>();
            Assert.IsNotNull(window);

            shell.WelcomeViewModel.SelectLanguageCommand.Execute("am");
            shell.WelcomeViewModel.EnterPreviewWorkspaceCommand.Execute(null);
            shell.ToggleThemeCommand.Execute(null);

            foreach (NavRoute route in Enum.GetValues<NavRoute>())
            {
                shell.NavigateCommand.Execute(route);
                Assert.IsNotNull(shell.CurrentViewModel);
            }

            window.Close();
        });
    }
}
