using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views;

public class QuitConfirmPage : ContentPage
{
    private bool _dontAskAgain;
    private readonly TaskCompletionSource<(bool Quit, bool DontAskAgain)> _tcs = new();

    public Task<(bool Quit, bool DontAskAgain)> ResultTask => _tcs.Task;

    public QuitConfirmPage()
    {
        Title = "Quit Emulator Manager?";
        BackgroundColor = Colors.Transparent;
        Padding = 40;

        var dontAskAgainCheckbox = new CheckBox
        {
            AutomationId = "QuitConfirm_DontAskAgain"
        };
        var dontAskAgainLabel = new Label
        {
            Text = "Don't ask again",
            VerticalOptions = LayoutOptions.Center,
            GestureRecognizers =
            {
                new TapGestureRecognizer
                {
                    Command = new Command(() => dontAskAgainCheckbox.IsChecked = !dontAskAgainCheckbox.IsChecked)
                }
            }
        }.DynamicResource(Label.TextColorProperty, "TextPrimary");
        dontAskAgainLabel.FontSize = 14;

        dontAskAgainCheckbox.CheckedChanged += (_, e) => _dontAskAgain = e.Value;

        var cancelButton = new Button
        {
            Text = "Cancel (esc)",
            AutomationId = "QuitConfirm_Cancel",
            Padding = new Thickness(16, 10)
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));
        cancelButton.Clicked += OnCancelClicked;

        var quitButton = new Button
        {
            Text = "↵ Quit",
            AutomationId = "QuitConfirm_Quit",
            Padding = new Thickness(16, 10)
        }.DynamicResource(StyleProperty, "PrimaryButton")
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));
        quitButton.Clicked += OnQuitClicked;

        var content = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Padding = new Thickness(24),
            WidthRequest = 400,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = new VerticalStackLayout
            {
                Spacing = 20,
                Children =
                {
                    new Label { Text = "Quit Emulator Manager?" }
                        .DynamicResource(StyleProperty, "HeaderLabel"),
                    new Label { Text = "Are you sure you want to quit?" }
                        .DynamicResource(StyleProperty, "BodyLabel"),
                    new Grid
                    {
                        ColumnDefinitions = Columns.Define(Star, Auto, Auto),
                        ColumnSpacing = 12,
                        Children =
                        {
                            new HorizontalStackLayout
                            {
                                Spacing = 8,
                                Children = { dontAskAgainCheckbox, dontAskAgainLabel },
                                VerticalOptions = LayoutOptions.Center
                            }.Column(0),
                            cancelButton.Column(1),
                            quitButton.Column(2)
                        }
                    }
                }
            }
        }.DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Border.StrokeProperty, "Border");
        content.StrokeThickness = 1;

        Content = new Grid
        {
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.5),
            Children = { content },
            GestureRecognizers =
            {
                new TapGestureRecognizer
                {
                    Command = new Command(() => Complete(false, false))
                }
            }
        };
    }


    private void OnCancelClicked(object? sender, EventArgs e) => Complete(false, false);

    private void OnQuitClicked(object? sender, EventArgs e) => Complete(true, _dontAskAgain);

    internal void InvokeCancel() => Complete(false, false);

    internal void InvokeQuit() => Complete(true, _dontAskAgain);

    private void Complete(bool quit, bool dontAskAgain)
    {
        if (!_tcs.TrySetResult((quit, dontAskAgain)))
            return;
        _ = MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (Navigation.ModalStack.Count > 0)
                await Navigation.PopModalAsync();
        });
    }
}
