#!/bin/bash
# Kill all Emulator Manager app and related dotnet processes.
# Use before rebuild/restart to ensure clean state.

# 1. Graceful quit via macOS (works when app is in Dock)
osascript -e 'quit app "Emulator Manager"' 2>/dev/null || true

# 2. Kill dotnet process running our app (EmulatorManager.dll)
pkill -f "EmulatorManager.dll" 2>/dev/null || true

# 3. Kill dotnet run parent and any EmulatorManager project processes
pkill -f "EmulatorManager" 2>/dev/null || true

sleep 1
