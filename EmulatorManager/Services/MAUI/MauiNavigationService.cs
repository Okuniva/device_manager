namespace EmulatorManager.Services;

/// <summary>
/// Navigation service implementation for .NET MAUI
/// Based on Microsoft's recommended pattern with clean architecture principles
/// https://learn.microsoft.com/en-us/dotnet/architecture/maui/navigation
/// 
/// This service only handles navigation - it does NOT register routes or know about View types.
/// Route registration should be done in AppShell.xaml.cs to maintain separation of concerns.
/// </summary>
public class MauiNavigationService : INavigationService
{
    // No dependencies needed - Shell handles everything
    
    /// <summary>
    /// Navigate to a route using Shell navigation
    /// </summary>
    /// <param name="route">The route path (e.g., "//Main/Catalog", "DetailsPage")</param>
    /// <param name="routeParameters">Optional dictionary of named parameters to pass to the destination</param>
    public Task NavigateToAsync(string route, IDictionary<string, object>? routeParameters = null)
    {
        // If Shell is not initialized, fail gracefully
        if (Shell.Current is null)
        {
            return Task.CompletedTask;
        }
        
        return routeParameters != null
            ? Shell.Current.GoToAsync(route, routeParameters)
            : Shell.Current.GoToAsync(route);
    }
    
    /// <summary>
    /// Navigate back in the navigation stack
    /// </summary>
    public Task PopAsync()
    {
        // If Shell is not initialized, fail gracefully
        if (Shell.Current is null)
        {
            return Task.CompletedTask;
        }
        
        return Shell.Current.GoToAsync("..");
    }
}
