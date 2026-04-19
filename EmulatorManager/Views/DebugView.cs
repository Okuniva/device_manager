using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace EmulatorManager.Views;

public class DebugView : ContentView
{
    public DebugView()
    {
        AutomationId = "Debug_Root";
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        Content = new ScrollView
        {
            Padding = 24,
            Content = new VerticalStackLayout
            {
                Spacing = 24,
                Children =
                {
                    new Label { Text = "🐛 Debug Panel" }.DynamicResource(StyleProperty, "HeaderLabel"),
                    DebugInfoCard(),
                    new Label { Text = "Log Output" }.DynamicResource(StyleProperty, "SubHeaderLabel"),
                    new LogPanel(),
                }
            }
        };
    }

    private static Border DebugInfoCard()
    {
        var addButton = new Button
        {
            Text = "Add Test Log",
            AutomationId = "Debug_AddTestLog",
            HorizontalOptions = LayoutOptions.Start
        }.DynamicResource(StyleProperty, "PrimaryButton")
         .Bind(Button.CommandProperty, static (DebugViewModel vm) => vm.AddTestLogCommand)
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        var clearButton = new Button
        {
            Text = "Clear All Logs",
            AutomationId = "Debug_ClearLogs",
            HorizontalOptions = LayoutOptions.Start
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Bind(Button.CommandProperty, static (DebugViewModel vm) => vm.ClearAllLogsCommand)
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        return new Border
        {
            Padding = 16,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Log Store Debug Information" }.DynamicResource(StyleProperty, "SubHeaderLabel"),
                    new HorizontalStackLayout
                    {
                        Spacing = 8,
                        Children =
                        {
                            new Label { Text = "Total Logs:" }.DynamicResource(StyleProperty, "BodyLabel"),
                            new Label
                            {
                                FontSize = 14,
                                FontAttributes = FontAttributes.Bold
                            }
                                .DynamicResource(Label.TextColorProperty, "Primary")
                                .Bind(Label.TextProperty, static (DebugViewModel vm) => vm.LogCount),
                        }
                    },
                    addButton,
                    clearButton,
                }
            }
        }.DynamicResource(StyleProperty, "CardRounded");
    }
}
