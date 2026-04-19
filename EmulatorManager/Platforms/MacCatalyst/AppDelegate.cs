using EmulatorManager.Platforms.MacCatalyst;
using Foundation;
using UIKit;

namespace EmulatorManager;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{   
    protected override MauiApp CreateMauiApp()
    {
        // Install before MAUI initialises so no quit can slip through unguarded.
        AppQuitController.Install();
        return MauiProgram.CreateMauiApp();
    }

    // Called by UIMenuSystem when building the macOS menu bar.
    // Registers navigation hotkeys as NSMenu items (selector-based UIKeyCommands).
    // NSMenu shortcuts are processed at the AppKit level — even when a text field has
    // focus — and UIKit dispatches the handleHotkey: action down to AppDelegate when no
    // view in the responder chain handles it first.
    public override void BuildMenu(IUIMenuBuilder builder)
    {
        base.BuildMenu(builder);

        // Only build for the main menu bar. Context menus (right-click) also call BuildMenu
        // via _UIContextMenuSystem, but UIKit has already collected our key commands from
        // the responder chain (RootVcKeyCommandInjector), so inserting them again here would
        // trigger "duplicate key command" and crash.
        if (!builder.System.Equals(UIMenuSystem.MainSystem)) return;

        var commands = NativeHotkeyHandler.GetKeyCommands();
        if (commands.Length == 0) return;

        var menu = UIMenu.Create(
            string.Empty,
            null,
            new NSString("com.emulatormanager.navigation"),
            UIMenuOptions.DisplayInline,
            Array.ConvertAll(commands, c => (UIMenuElement)c));

        // Insert into the root of the menu hierarchy. UIMenuIdentifier.View refers to the
        // system View menu, which does not exist in MAUI apps — that causes a silent failure.
        // Inserting at Root is always valid and ensures shortcuts appear in the macOS menu bar.
        builder.InsertChildMenuAtEnd(menu, UIMenuIdentifier.Root.GetConstant()!);
    }

    [Export("handleHotkey:")]
    public void HandleHotkey(UIKeyCommand command) => NativeHotkeyHandler.HandleCommand(command);
}
