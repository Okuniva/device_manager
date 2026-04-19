using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Models;
using EmulatorManager.Services;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Maps;
using MauiMap = Microsoft.Maui.Controls.Maps.Map;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views.Android;

public class LocationPicker : ContentView
{
    private readonly LocationPickerBase _locationService;
    private MauiMap? _map;
    private readonly VerticalStackLayout _mapContainer;
    private Entry? _coordEntry;
    private Entry? _citySearchEntry;
    private Pin? _draftPin;
    private bool _isSaveDialogOpen;
    private bool _mapInitialized;

    public LocationPicker(LocationPickerBase locationService)
    {
        _locationService = locationService;
        BindingContext = locationService;

        _mapContainer = new VerticalStackLayout();

        var leftPane = BuildLeftPane();
        var rightPane = BuildRightPane();

        var mainGrid = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            ColumnDefinitions = Columns.Define(Stars(55), Stars(45)),
            RowSpacing = 12,
            ColumnSpacing = 16,
        };

        var header = BuildHeader();
        mainGrid.Children.Add(header);
        Grid.SetRow(header, 0);
        Grid.SetColumnSpan(header, 2);

        mainGrid.Children.Add(leftPane);
        Grid.SetRow(leftPane, 1);
        Grid.SetColumn(leftPane, 0);

        mainGrid.Children.Add(rightPane);
        Grid.SetRow(rightPane, 1);
        Grid.SetColumn(rightPane, 1);

        Content = mainGrid;

        _locationService.DraftLocationChanged += OnDraftLocationChanged;
        _locationService.PropertyChanged += OnLocationServicePropertyChanged;
        _locationService.FocusCoordRequested += OnFocusCoordRequested;
        _locationService.FocusCitySearchRequested += OnFocusCitySearchRequested;
    }

    private void OnLocationServicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LocationPickerBase.IsPickerVisible))
            return;

        if (_locationService.IsPickerVisible)
        {
            LogStore.Instance.LogInfo("[LocationPicker] Picker opened, ensuring map created");
            EnsureMapCreated();
            MoveToInitialRegion();
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _citySearchEntry?.Unfocus();
                _coordEntry?.Unfocus();
            });
        }
    }

    private void OnFocusCoordRequested()
    {
        MainThread.BeginInvokeOnMainThread(() => _coordEntry?.Focus());
    }

    private void OnFocusCitySearchRequested()
    {
        MainThread.BeginInvokeOnMainThread(() => _citySearchEntry?.Focus());
    }

    private void EnsureMapCreated()
    {
        if (_mapInitialized) return;
        _mapInitialized = true;

        _map = CreateMap();
        _mapContainer.Children.Insert(0, _map);
    }

    private void MoveToInitialRegion()
    {
        if (_map == null) return;

        var (lat, lon) = _locationService.GetInitialCenter();
        LogStore.Instance.LogInfo($"[LocationPicker] MoveToInitialRegion: {lat:F6}, {lon:F6}");
        var map = _map;

        // Defer to next layout pass so the map has non-zero size
        map.Dispatcher.Dispatch(() =>
        {
            var span = MapSpan.FromCenterAndRadius(
                new Location(lat, lon),
                Distance.FromKilometers(2));
            map.MoveToRegion(span);
        });
    }

    private MauiMap CreateMap()
    {
        var map = new MauiMap
        {
            HeightRequest = 585,
            MinimumHeightRequest = 390,
            IsShowingUser = false,
            MapType = MapType.Street,
            AutomationId = "LocationPicker_Map",
        };

        map.MapClicked += OnMapClicked;

        return map;
    }

    private Grid BuildHeader()
    {
        var titleLabel = new Label { Text = "Set Location", VerticalOptions = LayoutOptions.Center }
            .DynamicResource(StyleProperty, "SubHeaderLabel");

        var closeButton = new Button
        {
            Text = "✕",
            FontSize = 14,
            Padding = new Thickness(8, 4),
        }
        .DynamicResource(StyleProperty, "SecondaryButton")
        .Bind(Button.CommandProperty, static (LocationPickerBase s) => s.ClosePickerCommand);
        closeButton.Behaviors.Add(MakeTouchBehavior());

        return new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            Children = { titleLabel.Column(0), closeButton.Column(1) }
        };
    }

    private View BuildLeftPane()
    {
        _citySearchEntry = new Entry
        {
            Placeholder = "Search city...",
            FontSize = 13,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing,
        }
        .DynamicResource(Entry.TextColorProperty, "TextPrimary")
        .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
        .Bind(Entry.TextProperty, nameof(LocationPickerBase.CitySearchText), BindingMode.TwoWay);
        var citySearchEntry = _citySearchEntry;

        var cityResultsView = BuildCityResultsView();

        _coordEntry = new Entry
        {
            Placeholder = "lat, lon (e.g. 43.2220, 76.8512)",
            FontSize = 13,
        }
        .DynamicResource(Entry.TextColorProperty, "TextPrimary")
        .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
        .Bind(Entry.TextProperty, static (LocationPickerBase s) => s.DraftCoordText);

        _coordEntry.Completed += (_, _) => _locationService.UpdateDraftFromText(_coordEntry.Text);

        var goButton = new Button
        {
            Text = "Go",
            FontSize = 12,
            Padding = new Thickness(10, 4),
        }
        .DynamicResource(StyleProperty, "SecondaryButton");
        goButton.Clicked += (_, _) => _locationService.UpdateDraftFromText(_coordEntry.Text);
        goButton.Behaviors.Add(MakeTouchBehavior());
        var coordEntry = _coordEntry;

        var coordRow = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 8,
            Children = { coordEntry.Column(0), goButton.Column(1) }
        };

        var errorLabel = new Label
        {
            FontSize = 11,
            TextColor = Colors.OrangeRed,
        }
        .Bind(Label.TextProperty, static (LocationPickerBase s) => s.CoordValidationError)
        .Bind(IsVisibleProperty, static (LocationPickerBase s) => s.CoordValidationError,
            convert: (string? err) => !string.IsNullOrEmpty(err));

        var setButton = new Button
        {
            Text = "Set Location",
            FontSize = 13,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Fill,
            AutomationId = "LocationPicker_SetButton",
        }
        .DynamicResource(StyleProperty, "PrimaryButton")
        .Bind(Button.CommandProperty, static (LocationPickerBase s) => s.ApplyDraftCommand)
        .Bind(IsEnabledProperty, static (LocationPickerBase s) => s.HasDraftLocation);
        setButton.Behaviors.Add(MakeTouchBehavior());

        var saveButton = new Button
        {
            Text = "Save to Favorites",
            FontSize = 12,
            Padding = new Thickness(10, 4),
            HorizontalOptions = LayoutOptions.Fill,
            AutomationId = "LocationPicker_SaveButton",
        }
        .DynamicResource(StyleProperty, "SecondaryButton")
        .Bind(IsEnabledProperty, static (LocationPickerBase s) => s.HasDraftLocation);
        saveButton.Clicked += OnSaveFavoriteClicked;
        saveButton.Behaviors.Add(MakeTouchBehavior());

        _mapContainer.Spacing = 8;

        return new VerticalStackLayout
        {
            Spacing = 8,
            Children = { citySearchEntry, cityResultsView, coordRow, errorLabel, _mapContainer, setButton, saveButton }
        };
    }

    private View BuildCityResultsView()
    {
        var collectionView = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            HeightRequest = 132,
            ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems,
            ItemTemplate = new DataTemplate(() =>
            {
                var nameLabel = new Label { FontSize = 13, VerticalOptions = LayoutOptions.Center }
                    .DynamicResource(Label.TextColorProperty, "TextPrimary")
                    .Bind(Label.TextProperty, static (CityEntry c) => c.Name);

                var detailLabel = new Label { FontSize = 11, VerticalOptions = LayoutOptions.Center }
                    .DynamicResource(Label.TextColorProperty, "TextSecondary")
                    .Bind(Label.TextProperty, static (CityEntry c) => c.DetailText);

                var row = new Grid
                {
                    ColumnDefinitions = Columns.Define(Star, Auto),
                    ColumnSpacing = 10,
                    Children = { nameLabel.Column(0), detailLabel.Column(1) }
                };

                var border = new Border
                {
                    Padding = new Thickness(10, 7),
                    Margin = new Thickness(0, 1),
                    Stroke = Colors.Transparent,
                    StrokeThickness = 0,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(5) },
                    Content = row,
                }
                .DynamicResource(Border.BackgroundColorProperty, "SurfaceVariant")
                .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

                var tap = new TapGestureRecognizer();
                tap.SetBinding(TapGestureRecognizer.CommandProperty,
                    new Binding(nameof(LocationPickerBase.SelectCityCommand), source: _locationService));
                tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, new Binding("."));
                border.GestureRecognizers.Add(tap);

                return border;
            }),
        }
        .Bind(ItemsView.ItemsSourceProperty, static (LocationPickerBase s) => s.CitySearchResults);

        var wrapper = new Border
        {
            Padding = new Thickness(4),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(6) },
            Content = collectionView,
        }
        .DynamicResource(Border.BackgroundColorProperty, "Surface")
        .DynamicResource(Border.StrokeProperty, "SurfaceVariant")
        .Bind(IsVisibleProperty, static (LocationPickerBase s) => s.HasCitySearchResults);

        return wrapper;
    }

    private View BuildRightPane()
    {
        var favLabel = new Label
        {
            Text = "Favorites",
            FontSize = 13,
        }
        .DynamicResource(Label.TextColorProperty, "TextSecondary");

        var emptyView = new Label
        {
            Text = "No favorite locations.\nPick a point on the map or enter coordinates.",
            HorizontalOptions = LayoutOptions.Center,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center,
            FontSize = 12,
        }
        .DynamicResource(Label.TextColorProperty, "TextSecondary");

        var collectionView = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            VerticalScrollBarVisibility = ScrollBarVisibility.Always,
            ItemSizingStrategy = ItemSizingStrategy.MeasureFirstItem,
            ItemTemplate = LocationItemTemplate(),
            EmptyView = emptyView,
        }
        .Bind(ItemsView.ItemsSourceProperty, static (LocationPickerBase s) => s.PickerItems);

        return new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            RowSpacing = 8,
            Children =
            {
                favLabel.Row(0),
                collectionView.Row(1),
            }
        };
    }

    private void OnMapClicked(object? sender, MapClickedEventArgs e)
    {
        LogStore.Instance.LogInfo($"[LocationPicker] Map clicked: {e.Location.Latitude:F6}, {e.Location.Longitude:F6}");
        _locationService.OnMapClicked(e.Location.Latitude, e.Location.Longitude);
    }

    private void OnDraftLocationChanged(double lat, double lon)
    {
        if (_map == null) return;

        var map = _map;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            map.Pins.Clear();
            _draftPin = new Pin
            {
                Label = ".",
                Location = new Location(lat, lon),
                Type = PinType.Place,
            };
            map.Pins.Add(_draftPin);

            var radius = map.VisibleRegion?.Radius ?? Distance.FromKilometers(2);
            var span = MapSpan.FromCenterAndRadius(new Location(lat, lon), radius);
            map.MoveToRegion(span);
        });
    }

    private async void OnSaveFavoriteClicked(object? sender, EventArgs e)
    {
        if (_isSaveDialogOpen) return;

        var page = FindParentPage(this);
        if (page == null) return;

        _isSaveDialogOpen = true;
        try
        {
            var name = await page.DisplayPromptAsync(
                "Save Location",
                "Enter a name for this location:",
                "Save", "Cancel",
                placeholder: "e.g. Office, Home");

            if (!string.IsNullOrWhiteSpace(name))
                _locationService.SaveFavorite(name);
        }
        finally
        {
            _isSaveDialogOpen = false;
        }
    }

    private DataTemplate LocationItemTemplate() => new DataTemplate(() =>
    {
        var nameLabel = new Label { FontSize = 13, VerticalOptions = LayoutOptions.Center }
            .DynamicResource(Label.TextColorProperty, "TextPrimary")
            .Bind(Label.TextProperty, static (FavoriteLocation loc) => loc.Name);

        var coordLabel = new Label { FontSize = 11, VerticalOptions = LayoutOptions.Center }
            .DynamicResource(Label.TextColorProperty, "TextSecondary")
            .Bind(Label.TextProperty, static (FavoriteLocation loc) => loc.CoordText);

        var row = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            ColumnSpacing = 12,
            Children = { nameLabel.Column(0), coordLabel.Column(1) }
        };

        var border = new Border
        {
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 2),
            Stroke = Colors.Transparent,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) },
            Content = row,
        }
        .DynamicResource(Border.BackgroundColorProperty, "SurfaceVariant")
        .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty,
            new Binding(nameof(LocationPickerBase.SelectLocationCommand), source: _locationService));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty, new Binding("."));
        border.GestureRecognizers.Add(tap);

        return border;
    });

    private static Page? FindParentPage(Element element)
    {
        var current = element.Parent;
        while (current != null)
        {
            if (current is Page page) return page;
            current = current.Parent;
        }
        return null;
    }
}
