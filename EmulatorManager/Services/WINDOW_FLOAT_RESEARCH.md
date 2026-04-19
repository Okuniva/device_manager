# Window Float ("Always on Top") — Research & Status

## Goal

When a device is selected in the UI, float its emulator/simulator window above all other windows.

## Status: NOT POSSIBLE on macOS 15+

Apple hardened the window server in macOS 15 (Sequoia). Cross-process window level manipulation via private APIs silently no-ops. The API calls return `err=0` but the actual `kCGWindowLayer` stays at 0.

## What We Tried

### 1. CGSSetWindowLevel (CoreGraphics private API)

```swift
CGSSetWindowLevel(cid, wid, 3) // kCGFloatingWindowLevel
```

- Returns `err=0`
- `CGSGetWindowLevel` reads back the new value (3)
- But `kCGWindowLayer` in `CGWindowListCopyWindowInfo` stays at 0
- The window does NOT float visually
- Tested with levels: 3, 8, 25, 100, 500, 1000 — none work

### 2. SLSSetWindowLevel (SkyLight private framework)

```swift
let skylight = dlopen("/System/Library/PrivateFrameworks/SkyLight.framework/SkyLight", RTLD_NOW)
SLSSetWindowLevel(cid, wid, 3)
```

- Same result as CGS — returns 0, does nothing

### 3. SLSSetWindowSubLevel

- Returns 0, `kCGWindowLayer` stays at 0

### 4. CGSOrderWindow / SLSOrderWindow

```swift
SLSOrderWindow(cid, targetWid, kCGSOrderAbove, 0)
```

- Returns **error 1000** (permission denied)
- Cross-process window ordering is explicitly blocked

### 5. CGSSetWindowTags (float bit)

```swift
var floatTag: UInt32 = (1 << 11)
CGSSetWindowTags(cid, wid, &floatTag, 32)
```

- Returns 0, tags don't change (read-back identical before/after)

### 6. Using owner's CGS connection ID

```swift
CGSGetWindowOwner(cid, wid, &ownerCid) // get Simulator's connection
CGSSetWindowLevel(ownerCid, wid, 3)     // use it
```

- Returns 0, `kCGWindowLayer` stays at 0

### 7. CGWindowListCopyWindowInfo for window name filtering (pre-Hammerspoon)

- `kCGWindowName` returns nil without Screen Recording permission
- Led to all Simulator windows floating together instead of individually
- Replaced by Hammerspoon approach for window discovery

### 8. Hammerspoon AXRaise

```lua
hs.window.find("iPhone 16 Pro"):raise()
```

- Works for bringing window to front of its own app's stack
- Does NOT bring it above other apps' windows
- `AXRaise` is the only available action (no `AXSetLevel` or similar)

## What Works (but doesn't solve the problem)

| API | Cross-process | Effect |
|-----|--------------|--------|
| `CGSSetWindowAlpha` | Yes | Changes window opacity |
| `SLSMoveWindow` | Yes | Moves window position |
| `CGSGetWindowBounds` | Yes | Reads window bounds |
| `CGSGetWindowLevel` | Yes | Reads level (but value is misleading after set) |
| `CGSSetWindowLevel` | **No** | Silently no-ops, layer stays 0 |
| `SLSOrderWindow` | **No** | Error 1000 |
| `CGSSetWindowTags` | **No** | Silently no-ops |

## Why It Can't Work

macOS 15 enforces that **only the process that owns a window can change its z-level**. External processes — regardless of Accessibility permissions, connection ID tricks, or API variant (CGS vs SLS) — cannot modify another process's window layer.

This affects all "always on top" tools:
- **yabai** requires SIP partially disabled (`csrutil enable --without debug`) to inject a scripting addition into the Dock process
- **Afloat** (dead) used SIMBL/mach\_inject — blocked by SIP
- No App Store app can do true "always on top" for other apps' windows

## Alternatives

### Option A: "Bring to front" on select
Use Hammerspoon `focus()` to surface the emulator window when a device is selected. Not persistent — window goes behind when you click elsewhere.

### Option B: Auto-raise polling
Hammerspoon timer calls `raise()`/`focus()` every ~0.5s. Approximates "on top" but causes focus-stealing flicker.

### Option C: Remove the feature
Accept the OS limitation.

## Current Implementation (partially working)

The code in `WindowFloatService.cs` is structurally correct:
- iOS: Hammerspoon finds window IDs by title (Accessibility API, no Screen Recording needed)
- Android: `lsof` resolves PID from port, CGS finds windows by PID
- Swift helper compiles at runtime, supports PID mode and `--wid` mode
- Serial queue + generation counter handles rapid selection changes
- `UnfloatCurrent()` cleans up on app quit

Everything works except the actual `CGSSetWindowLevel` call has no visual effect on macOS 15.

## Environment

- macOS 15.7.3 (Sequoia)
- Apple Silicon (arm64)
- SIP enabled (default)
- Tested: March 2026
