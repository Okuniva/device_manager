namespace EmulatorManager.Controls;

/// <summary>
/// A draggable splitter for MAUI Grid panels.
/// Place it in its own Grid row (or column) between two content rows (or columns).
/// It redistributes space between the row before and after (or columns left and right).
///
/// Inspired by https://github.com/dotnet/maui/issues/15341
/// </summary>
public class GridSplitter : ContentView
{
    private bool _isDragging;
    private double _beforeSize;
    private double _afterSize;

    public static readonly BindableProperty ResizeDirectionProperty =
        BindableProperty.Create(nameof(ResizeDirection), typeof(GridSplitterDirection),
            typeof(GridSplitter), GridSplitterDirection.Auto);

    public static readonly BindableProperty GripColorProperty =
        BindableProperty.Create(nameof(GripColor), typeof(Color),
            typeof(GridSplitter), Colors.Gray);

    public static readonly BindableProperty MinBeforeSizeProperty =
        BindableProperty.Create(nameof(MinBeforeSize), typeof(double),
            typeof(GridSplitter), 100.0);

    public static readonly BindableProperty MinAfterSizeProperty =
        BindableProperty.Create(nameof(MinAfterSize), typeof(double),
            typeof(GridSplitter), 80.0);

    public GridSplitterDirection ResizeDirection
    {
        get => (GridSplitterDirection)GetValue(ResizeDirectionProperty);
        set => SetValue(ResizeDirectionProperty, value);
    }

    public Color GripColor
    {
        get => (Color)GetValue(GripColorProperty);
        set => SetValue(GripColorProperty, value);
    }

    /// <summary>Minimum size of the row/column BEFORE the splitter.</summary>
    public double MinBeforeSize
    {
        get => (double)GetValue(MinBeforeSizeProperty);
        set => SetValue(MinBeforeSizeProperty, value);
    }

    /// <summary>Minimum size of the row/column AFTER the splitter.</summary>
    public double MinAfterSize
    {
        get => (double)GetValue(MinAfterSizeProperty);
        set => SetValue(MinAfterSizeProperty, value);
    }

    public GridSplitter()
    {
        BuildGrip();

        var pan = new PanGestureRecognizer();
        pan.PanUpdated += OnPanUpdated;
        GestureRecognizers.Add(pan);
    }

    private void BuildGrip()
    {
        Content = new BoxView
        {
            CornerRadius = 2,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        UpdateGripVisual();
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);

        if (propertyName is nameof(GripColor) or nameof(ResizeDirection))
            UpdateGripVisual();
    }

    private void UpdateGripVisual()
    {
        if (Content is not BoxView grip) return;
        grip.Color = GripColor;

        var dir = GetEffectiveDirection();
        if (dir == GridSplitterDirection.Row)
        {
            grip.WidthRequest = 48;
            grip.HeightRequest = 4;
            HeightRequest = 12;
            MinimumHeightRequest = 12;
        }
        else
        {
            grip.WidthRequest = 4;
            grip.HeightRequest = 48;
            WidthRequest = 12;
            MinimumWidthRequest = 12;
        }
    }

    private GridSplitterDirection GetEffectiveDirection()
    {
        if (ResizeDirection != GridSplitterDirection.Auto)
            return ResizeDirection;

        if (Parent is not Grid grid) return GridSplitterDirection.Row;

        var row = Grid.GetRow(this);
        var col = Grid.GetColumn(this);

        if (row > 0 && row < grid.RowDefinitions.Count - 1)
            return GridSplitterDirection.Row;
        if (col > 0 && col < grid.ColumnDefinitions.Count - 1)
            return GridSplitterDirection.Column;

        return GridSplitterDirection.Row;
    }

    private (RowDefinition? before, RowDefinition? after) GetAdjacentRows()
    {
        if (Parent is not Grid grid) return (null, null);
        var row = Grid.GetRow(this);

        var before = row > 0 ? grid.RowDefinitions[row - 1] : null;
        var after = row < grid.RowDefinitions.Count - 1 ? grid.RowDefinitions[row + 1] : null;
        return (before, after);
    }

    private (ColumnDefinition? before, ColumnDefinition? after) GetAdjacentColumns()
    {
        if (Parent is not Grid grid) return (null, null);
        var col = Grid.GetColumn(this);

        var before = col > 0 ? grid.ColumnDefinitions[col - 1] : null;
        var after = col < grid.ColumnDefinitions.Count - 1 ? grid.ColumnDefinitions[col + 1] : null;
        return (before, after);
    }

    private void OnPanUpdated(object? sender, PanUpdatedEventArgs e)
    {
        var status = e.StatusType;
        var totalX = e.TotalX;
        var totalY = e.TotalY;

        var direction = GetEffectiveDirection();

        switch (status)
        {
            case GestureStatus.Started:
                _isDragging = true;
                CaptureCurrentSizes(direction);
                break;

            case GestureStatus.Running:
                if (!_isDragging)
                {
                    _isDragging = true;
                    CaptureCurrentSizes(direction);
                }
                ApplyDelta(direction, totalX, totalY);
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                _isDragging = false;
                break;
        }
    }

    private void CaptureCurrentSizes(GridSplitterDirection direction)
    {
        if (direction == GridSplitterDirection.Row)
        {
            var (before, after) = GetAdjacentRows();
            _beforeSize = GetActualRowHeight(before);
            _afterSize = GetActualRowHeight(after);
        }
        else
        {
            var (before, after) = GetAdjacentColumns();
            _beforeSize = GetActualColumnWidth(before);
            _afterSize = GetActualColumnWidth(after);
        }
    }

    private void ApplyDelta(GridSplitterDirection direction, double deltaX, double deltaY)
    {
        if (Parent is not Grid grid) return;

        if (direction == GridSplitterDirection.Row)
        {
            var (before, after) = GetAdjacentRows();
            if (before == null || after == null) return;

            var newBefore = Math.Max(MinBeforeSize, _beforeSize + deltaY);
            var newAfter  = Math.Max(MinAfterSize,  _afterSize  - deltaY);

            if (newBefore < MinBeforeSize || newAfter < MinAfterSize) return;

            before.Height = new GridLength(newBefore, GridUnitType.Absolute);
            after.Height  = new GridLength(newAfter,  GridUnitType.Absolute);
        }
        else
        {
            var (before, after) = GetAdjacentColumns();
            if (before == null || after == null) return;

            var newBefore = Math.Max(MinBeforeSize, _beforeSize + deltaX);
            var newAfter  = Math.Max(MinAfterSize,  _afterSize  - deltaX);

            if (newBefore < MinBeforeSize || newAfter < MinAfterSize) return;

            before.Width = new GridLength(newBefore, GridUnitType.Absolute);
            after.Width  = new GridLength(newAfter,  GridUnitType.Absolute);
        }

        // Force the Grid to re-measure and re-layout immediately.
        // On Mac Catalyst, RowDefinition/ColumnDefinition changes don't
        // automatically trigger a layout pass — IView.InvalidateMeasure() is
        // the public surface for requesting a layout update from outside the class.
        ((IView)grid).InvalidateMeasure();
    }

    private double GetActualRowHeight(RowDefinition? row)
    {
        if (row == null) return 0;
        if (row.Height.IsAbsolute) return row.Height.Value;

        if (Parent is Grid grid)
        {
            var index = grid.RowDefinitions.IndexOf(row);
            if (index >= 0)
            {
                var totalHeight = grid.Height - grid.Padding.VerticalThickness;
                var fixedHeight = 0.0;
                var starTotal = 0.0;

                foreach (var r in grid.RowDefinitions)
                {
                    if (r.Height.IsAbsolute) fixedHeight += r.Height.Value;
                    else if (r.Height.IsStar) starTotal += r.Height.Value;
                }

                if (starTotal > 0 && row.Height.IsStar)
                    return (totalHeight - fixedHeight) * (row.Height.Value / starTotal);
            }
        }

        return 200;
    }

    private double GetActualColumnWidth(ColumnDefinition? col)
    {
        if (col == null) return 0;
        if (col.Width.IsAbsolute) return col.Width.Value;

        if (Parent is Grid grid)
        {
            var index = grid.ColumnDefinitions.IndexOf(col);
            if (index >= 0)
            {
                var totalWidth = grid.Width - grid.Padding.HorizontalThickness;
                var fixedWidth = 0.0;
                var starTotal = 0.0;

                foreach (var c in grid.ColumnDefinitions)
                {
                    if (c.Width.IsAbsolute) fixedWidth += c.Width.Value;
                    else if (c.Width.IsStar) starTotal += c.Width.Value;
                }

                if (starTotal > 0 && col.Width.IsStar)
                    return (totalWidth - fixedWidth) * (col.Width.Value / starTotal);
            }
        }

        return 200;
    }
}

public enum GridSplitterDirection
{
    Auto,
    Row,
    Column
}
