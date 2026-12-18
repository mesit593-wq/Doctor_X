using DoctorX.Desktop.Services;
using DoctorX.Desktop.ViewModels;
using DoctorX.Shared.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DoctorX.Tests;

[TestClass]
public class ShellAndNavigationTests
{
    private static MainShellViewModel CreateShell()
    {
        return new MainShellViewModel(
            new NavigationService(),
            new LocalizationService(),
            new ThemeService(),
            new LocalHealthContentService());
    }

    [TestMethod]
    public void MainShell_ShouldStartAtWelcome_AndNavigateAcrossSidebarRoutes()
    {
        var shell = CreateShell();

        Assert.IsFalse(shell.IsInWorkspace);
        Assert.HasCount(11, shell.SidebarItems);
        Assert.IsInstanceOfType<DashboardViewModel>(shell.CurrentViewModel);

        shell.WelcomeViewModel.EnterPreviewWorkspaceCommand.Execute(null);
        Assert.IsTrue(shell.IsInWorkspace);

        shell.NavigateCommand.Execute(NavRoute.SymptomChecker);
        Assert.IsInstanceOfType<SymptomCheckerViewModel>(shell.CurrentViewModel);
        Assert.IsTrue(shell.SidebarItems.Single(i => i.Route == NavRoute.SymptomChecker).IsSelected);
        Assert.IsFalse(shell.SidebarItems.Single(i => i.Route == NavRoute.Dashboard).IsSelected);

        shell.ToggleSidebarCommand.Execute(null);
        Assert.IsTrue(shell.IsSidebarCollapsed);
        Assert.AreEqual(74, shell.SidebarWidth);

        shell.ToggleThemeCommand.Execute(null);
        Assert.IsTrue(shell.IsDarkTheme);

        shell.SignOutCommand.Execute(null);
        Assert.IsFalse(shell.IsInWorkspace);
    }

    [TestMethod]
    public void DashboardViewModel_SearchShouldFilterEthiopianPriorityTopics()
    {
        var nav = new NavigationService();
        var content = new LocalHealthContentService();
        var dash = new DashboardViewModel(nav, content, () => { });

        Assert.IsGreaterThanOrEqualTo(6, dash.FilteredTopics.Count);

        dash.SearchQuery = "Malaria";
        Assert.HasCount(1, dash.FilteredTopics);
        Assert.AreEqual("malaria", dash.FilteredTopics[0].Id);

        dash.ClearSearchCommand.Execute(null);
        Assert.IsGreaterThanOrEqualTo(6, dash.FilteredTopics.Count);
    }
}
