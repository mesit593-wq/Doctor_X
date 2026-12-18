using DoctorX.Desktop.ViewModels;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.Services;

public interface INavigationService
{
    NavRoute CurrentRoute { get; }
    ObservableObject? CurrentViewModel { get; }
    event EventHandler<NavRoute>? Navigated;
    void RegisterRoute(NavRoute route, Func<ObservableObject> viewModelFactory);
    void NavigateTo(NavRoute route);
}

/// <summary>
/// Coordinates page transitions inside the DOCTOR X desktop shell.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly Dictionary<NavRoute, Func<ObservableObject>> _factories = [];
    private readonly Dictionary<NavRoute, ObservableObject> _cache = [];

    public NavRoute CurrentRoute { get; private set; } = NavRoute.Dashboard;
    public ObservableObject? CurrentViewModel { get; private set; }

    public event EventHandler<NavRoute>? Navigated;

    public void RegisterRoute(NavRoute route, Func<ObservableObject> viewModelFactory)
    {
        _factories[route] = viewModelFactory;
    }

    public void NavigateTo(NavRoute route)
    {
        if (!_factories.TryGetValue(route, out var factory))
        {
            throw new InvalidOperationException($"Navigation route '{route}' is not registered.");
        }

        if (!_cache.TryGetValue(route, out var vm))
        {
            vm = factory();
            _cache[route] = vm;
        }

        CurrentRoute = route;
        CurrentViewModel = vm;
        Navigated?.Invoke(this, route);
    }
}
