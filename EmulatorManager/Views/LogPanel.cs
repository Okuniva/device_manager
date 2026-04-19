using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Controls;
using EmulatorManager.Services;
using EmulatorManager.ViewModels;

namespace EmulatorManager.Views;

public class LogPanel : ContentView
{
    private readonly LogPanelViewModel _vm = new(new MauiUiDispatcher());
    private readonly HorizontalStackLayout _filterBar;
    private readonly LogTextView _logEditor;

    public LogPanel()
    {
        BackgroundColor = Color.FromArgb("#0f1419");

        _filterBar = new HorizontalStackLayout { Spacing = 6, Padding = new Thickness(0, 2) };

        _logEditor = new LogTextView
        {
            VerticalOptions = LayoutOptions.Fill,
            HorizontalOptions = LayoutOptions.Fill,
        };

        _vm.LogTextChanged += OnLogTextChanged;

        LogStore.Instance.SourceAdded += OnSourceAdded;
        LogStore.Instance.Cleared += OnSourcesCleared;

        RebuildFilterChips();
        Unloaded += OnUnloaded;

        var copyButton = new Button
        {
            Text = "Copy",
            Padding = new Thickness(8, 4),
            FontSize = 12,
            Margin = new Thickness(0, 0, 6, 0)
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));
        copyButton.Clicked += OnCopyLogsClicked;

        var clearButton = new Button
        {
            Text = "Clear",
            Padding = new Thickness(8, 4),
            FontSize = 12
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));
        clearButton.Clicked += OnClearLogsClicked;

        var headerLabel = new Label { Text = "Logs", VerticalOptions = LayoutOptions.Center }.DynamicResource(StyleProperty, "SubHeaderLabel");
        var header = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto }],
            Margin = new Thickness(0, 0, 0, 6),
            Children =
            {
                headerLabel,
                copyButton,
                clearButton
            }
        };
        Grid.SetColumn(headerLabel, 0);
        Grid.SetColumn(copyButton, 1);
        Grid.SetColumn(clearButton, 2);

        var filterScroll = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            Margin = new Thickness(0, 0, 0, 6),
            Content = _filterBar
        };

        Content = new Grid
        {
            RowDefinitions = [new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Star }],
            Padding = new Thickness(12, 8),
            Children = { header, filterScroll, _logEditor }
        };
        Grid.SetRow(header, 0);
        Grid.SetRow(filterScroll, 1);
        Grid.SetRow(_logEditor, 2);
    }

    private void OnLogTextChanged()
    {
        _logEditor.Text = _vm.LogText;
    }

    private void OnSourceAdded(string _) =>
        MainThread.BeginInvokeOnMainThread(RebuildFilterChips);

    private void OnSourcesCleared() =>
        MainThread.BeginInvokeOnMainThread(RebuildFilterChips);

    private void RebuildFilterChips()
    {
        _filterBar.Clear();
        _filterBar.Add(MakeChip("All", null));

        foreach (var source in LogStore.Instance.SourceLogs.Keys)
            _filterBar.Add(MakeChip(LogPanelViewModel.GetDisplayName(source), source));
    }

    private Button MakeChip(string label, string? source)
    {
        var isActive = source == null ? _vm.IsAllActive : _vm.IsSourceExplicitlyActive(source);

        var btn = new Button
        {
            Text = label,
            FontSize = 11,
            Padding = new Thickness(10, 4),
            CornerRadius = 12,
            BackgroundColor = isActive ? Color.FromArgb("#3b82f6") : Color.FromArgb("#1e2530"),
            TextColor = isActive ? Colors.White : Color.FromArgb("#6b7280"),
            BorderColor = isActive ? Color.FromArgb("#3b82f6") : Color.FromArgb("#374151"),
            BorderWidth = 1
        };

        btn.Clicked += (_, _) =>
        {
            if (source == null)
                _vm.ClearActiveFilters();
            else
                _vm.ToggleSource(source);

            RebuildFilterChips();
        };

        return btn;
    }

    private async void OnCopyLogsClicked(object? sender, EventArgs e) =>
        await Clipboard.Default.SetTextAsync(_logEditor.Text ?? string.Empty);

    private void OnClearLogsClicked(object? sender, EventArgs e) =>
        LogStore.Instance.Clear();

    private void OnUnloaded(object? sender, EventArgs e)
    {
        _vm.LogTextChanged -= OnLogTextChanged;
        LogStore.Instance.SourceAdded -= OnSourceAdded;
        LogStore.Instance.Cleared -= OnSourcesCleared;
        _vm.Dispose();
        Unloaded -= OnUnloaded;
    }
}
