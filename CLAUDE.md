# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

### Build & Run

```bash
# Restore dependencies
dotnet restore

# Build the app (Mac Catalyst)
dotnet build EmulatorManager --framework net10.0-maccatalyst

# Run the app
dotnet build EmulatorManager -t:Run -f net10.0-maccatalyst
```

### Unit Tests

```bash
# Run all unit tests
dotnet test EmulatorManager.Tests

# Run a single test
dotnet test EmulatorManager.Tests --filter "FullyQualifiedName~SettingsServiceTests.SaveSettings_WithValidJson_ShouldSaveToFile"
```

**ADB path fix for Rider**: Add to Run Configuration environment variables:
`PATH=/opt/homebrew/bin:$HOME/Library/Android/sdk/platform-tools:$HOME/Library/Android/sdk/emulator:$PATH`

## Architecture

### Project Structure

```
EmulatorManager/           # MAUI app (Mac Catalyst, net10.0-maccatalyst)
EmulatorManager.Core/      # Shared models & services (platform-agnostic)
EmulatorManager.Tests/     # xUnit unit tests (net10.0)
```

### Key Architectural Decisions

**Static singletons vs DI**: Two services are initialized as static singletons before the DI container builds (`LogStore`, `SettingsService`). This makes them available everywhere without injection. All other services go through DI. See `MauiProgram.cs`.

**`LogStore`** is the central event hub for logging. It fires `EntryAdded`/`SourceAdded`/`Cleared` events. `LogPanelViewModel` subscribes to these events. Log entries are per-source (device ID or `"global"`), with per-source display names registered on device refresh.

**`SettingsService`** reads/writes `appsettings.json` inside the app bundle at `Contents/Resources/appsettings.json`. `SettingsView` / `SettingsViewModel` keep typed fields and the JSON editor in sync; known obsolete top-level keys are removed when loading and saving (see `ObsoleteTopLevelJsonKeys` in `SettingsViewModel`). Users can still edit raw JSON directly.

**`AndroidActions`** and **`IosActions`** define device commands (`TestCommand` objects): names, icons, `AutomationId` (for UI testing), and optional `PostExecuteHint`. `MainPageViewModel` fills per-platform `AndroidMergeableCommands` / `IosMergeableCommands` (not `IgnoreMerge`; used in merge mode on all devices) and `AndroidSeparatedCommands` / `IosSeparatedCommands` (`IgnoreMerge = true`, per device only). `AndroidAllCommands` / `IosAllCommands` list mergeable then separated in that order for the normal-mode per-device command column (`MainPageView`).

**`IApkWatcherService`** / `ApkWatcherService` watches a folder for new APK files. When a new APK arrives, it fires `ApkChanged` event, which triggers a checksum comparison pass via `IApkStatusService`.

**`ExternalProgramRunner`** (`Utils/ProcessRunner/`) is the single entry point for all shell process execution (adb, emulator). Returns `ProcessResult` with stdout/exit code; throws `ProcessResultException` on assert failures.

### MVVM Pattern

- All ViewModels extend `ViewModelBase : ObservableObject` (CommunityToolkit.Mvvm)
- Properties use `[ObservableProperty]` source generator; commands use `[RelayCommand]`
- `MainWindowViewModel` is singleton (master layout); page-level VMs are transient
- `ViewModelBase.InitializeAsync()` is the hook for post-navigation initialization (e.g., `MainPageViewModel` starts device refresh + checksum loop there)

### Settings (appsettings.json)

Core fields include: `packageName`, `screenshotPath`, `defaultTimeout`, `doNotAskConfirmQuitDialog`, optional `apkDownloadPath`, `appActivity`, `adbPath`, `emulatorPath`, `iosBundleId`, `iosAppDownloadPath`, `favoriteAvds`, `favoriteSimulators`, `favoriteLocations`, and nested `telemetry` (`enabled`, `lokiUrl`, `labels`).

### Hotkey System (Mac Catalyst)

Hotkeys are defined in `HotkeyConfigurationService.BuildDefaults()` and persisted to `hotkeys.json` in `FileSystem.AppDataDirectory`. The system has two layers:

1. **NSMenu shortcuts** (`AppDelegate.BuildMenu`) — registered as macOS menu bar items. Work for `Cmd`-modifier shortcuts when any view has focus.
2. **Responder-chain key commands** (`RootVcKeyCommandInjector`) — injected onto the root view controller class via ObjC runtime. Work for all modifiers (including `Ctrl`) even when a text field has focus. Commands are cached as a pre-built `NSArray` handle (`NativeHotkeyHandler.CachedNSArrayHandle`) — the native callback must **not** allocate managed objects to avoid crashing mono's GC during layout passes.

**To add a new hotkey:**

1. Add a `HotkeyConfig` entry in `HotkeyConfigurationService.BuildDefaults()`:
   ```csharp
   new HotkeyConfig { CommandName = "MyAction", Binding = new HotkeyBinding { Key = "M", Modifiers = "Cmd" } }
   ```
   - `Key`: single character or special name (`Space`, `Return`, `Escape`, `Tab`, `Delete`, `Up`, `Down`, `Left`, `Right`)
   - `Modifiers`: comma-separated list — `Cmd`, `Shift`, `Ctrl`, `Alt`

2. Handle the action in `MainWindow.SetupNativeHotkeys` callback (the `name =>` lambda):
   - Navigation hotkeys: add a case to `TryHandleNavigationHotkey`
   - Page-level actions: handled by `MainPageViewModel.GetHotkeyAction(name)`

3. For page-level actions, register the name in `MainPageViewModel.GetHotkeyAction` to return the corresponding `Action`.

**Key constraints:**
- Do NOT allocate managed objects inside `RootVcKeyCommandInjector.KeyCommandsGetter` — it is called from native code and any GC trigger there crashes mono's `interp_mark_stack`.
- `NativeHotkeyHandler.RebuildCachedKeyCommands()` is the only place that rebuilds the `UIKeyCommand[]` array and its `NSArray` wrapper; it runs on the managed thread when config changes.

### UI testing (optional)

End-to-end tests are not in this repository. Use `AutomationId` on controls when adding flows you intend to automate externally.
