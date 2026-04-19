using System.Collections.Specialized;
using Microsoft.Maui.Handlers;
using UIKit;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Replaces the modal-sheet Picker with an inline UIButton + UIMenu dropdown on Mac Catalyst.
/// </summary>
public class MacPickerHandler : ViewHandler<Picker, UIButton>
{
    private INotifyCollectionChanged? _observedCollection;

    public static readonly IPropertyMapper<Picker, MacPickerHandler> Mapper =
        new PropertyMapper<Picker, MacPickerHandler>(ViewMapper)
        {
            [nameof(Picker.ItemsSource)]  = MapItemsSource,
            [nameof(Picker.SelectedIndex)] = MapSelectedIndex,
            [nameof(Picker.SelectedItem)]  = MapSelectedIndex,
            [nameof(Picker.Title)]        = MapTitle,
            [nameof(Picker.TextColor)]    = MapTextColor,
        };

    public MacPickerHandler() : base(Mapper) { }

    protected override UIButton CreatePlatformView()
    {
        var button = new UIButton(UIButtonType.System);
        button.ShowsMenuAsPrimaryAction = true;
        // ChangesSelectionAsPrimaryAction is set dynamically in RebuildMenu()
        // because UIKit crashes if the menu has no item with State.On when this is true
        return button;
    }

    protected override void DisconnectHandler(UIButton platformView)
    {
        UnsubscribeCollection();
        base.DisconnectHandler(platformView);
    }

    // ── Mappers ──────────────────────────────────────────────────────────

    private static void MapItemsSource(MacPickerHandler h, Picker picker)
    {
        h.UnsubscribeCollection();
        if (picker.ItemsSource is INotifyCollectionChanged nc)
        {
            h._observedCollection = nc;
            nc.CollectionChanged += h.OnCollectionChanged;
        }
        h.RebuildMenu();
    }

    private static void MapSelectedIndex(MacPickerHandler h, Picker picker) => h.RebuildMenu();

    private static void MapTitle(MacPickerHandler h, Picker picker) => h.UpdateButtonTitle();

    private static void MapTextColor(MacPickerHandler h, Picker picker)
    {
        if (picker.TextColor is { } color)
            h.PlatformView.SetTitleColor(UIColor.FromRGBA((nfloat)color.Red, (nfloat)color.Green, (nfloat)color.Blue, (nfloat)color.Alpha), UIControlState.Normal);
    }

    // ── Menu building ────────────────────────────────────────────────────

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildMenu();

    private void RebuildMenu()
    {
        var picker = VirtualView;
        var actions = new List<UIMenuElement>();
        bool hasSelection = false;

        if (picker.ItemsSource != null)
        {
            int i = 0;
            foreach (var item in picker.ItemsSource)
            {
                var idx = i++;
                var captured = item;
                var isSelected = idx == picker.SelectedIndex;
                if (isSelected) hasSelection = true;
                var action = UIAction.Create(
                    GetItemTitle(picker, item),
                    image: null,
                    identifier: null,
                    handler: _ => OnItemSelected(idx, captured));
                action.State = isSelected ? UIMenuElementState.On : UIMenuElementState.Off;
                actions.Add(action);
            }
        }

        // UIKit crashes in setMenu: when ChangesSelectionAsPrimaryAction=true
        // but no menu item has State.On (i.e. nothing is selected yet).
        PlatformView.ChangesSelectionAsPrimaryAction = hasSelection;
        PlatformView.Menu = UIMenu.Create(actions.ToArray());
        UpdateButtonTitle();
    }

    private void OnItemSelected(int index, object item)
    {
        VirtualView.SelectedIndex = index;
    }

    private void UpdateButtonTitle()
    {
        var picker = VirtualView;
        string title;

        if (picker.SelectedIndex >= 0 && picker.ItemsSource != null)
        {
            var list = picker.ItemsSource.Cast<object>().ToList();
            title = picker.SelectedIndex < list.Count
                ? GetItemTitle(picker, list[picker.SelectedIndex])
                : picker.Title ?? "";
        }
        else
        {
            title = picker.Title ?? "";
        }

        PlatformView.SetTitle(title, UIControlState.Normal);
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private static string GetItemTitle(Picker picker, object? item)
    {
        if (item != null && picker.ItemDisplayBinding is Binding binding && !string.IsNullOrEmpty(binding.Path))
        {
            var prop = item.GetType().GetProperty(binding.Path);
            if (prop != null)
                return prop.GetValue(item)?.ToString() ?? "";
        }
        return item?.ToString() ?? "";
    }

    private void UnsubscribeCollection()
    {
        if (_observedCollection != null)
        {
            _observedCollection.CollectionChanged -= OnCollectionChanged;
            _observedCollection = null;
        }
    }
}
