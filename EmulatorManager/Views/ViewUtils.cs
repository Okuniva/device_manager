using CommunityToolkit.Maui.Behaviors;

namespace EmulatorManager.Views;

internal static class ViewUtils
{
    internal static TouchBehavior MakeTouchBehavior() => new TouchBehavior
    {
        HoveredOpacity = 1,
        HoveredBackgroundColor = (Color)Application.Current!.Resources["SurfaceVariantHover"],
        PressedScale = 0.95,
        PressedOpacity = 0.6,
    };
}
