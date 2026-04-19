namespace EmulatorManager.Services;

/// <summary>
/// Interface for navigation service
/// Based on Microsoft's .NET MAUI navigation pattern
/// https://learn.microsoft.com/en-us/dotnet/architecture/maui/navigation
/// 
/// Note: This service only handles navigation logic.
/// Route registration should be done in AppShell.xaml.cs to maintain separation of concerns.
/// </summary>
public interface INavigationService
{
    /// <summary>
    /// Navigate to a route with optional parameters
    /// </summary>
    /// <param name="route">The route path (e.g., "//Main", "DetailsPage")</param>
    /// <param name="routeParameters">Optional dictionary of named parameters to pass</param>
    Task NavigateToAsync(string route, IDictionary<string, object>? routeParameters = null);
    
    /// <summary>
    /// Navigate back (pop from navigation stack)
    /// </summary>
    Task PopAsync();
}
