#!/bin/bash
# Build release and install to /Applications so Spotlight can launch it.
# Usage: ./deploy.sh

set -e
cd "$(dirname "$0")"

echo "Building release..."
dotnet publish EmulatorManager -f net10.0-maccatalyst -c Release -p:CodesignKey="-"

APP_SRC="EmulatorManager/bin/Release/net10.0-maccatalyst/EmulatorManager.app"
APP_DEST="/Applications/EmulatorManager.app"

echo "Stopping running instance..."
./kill-emulator-manager.sh 2>/dev/null || true

echo "Installing to /Applications..."
rm -rf "$APP_DEST"
cp -r "$APP_SRC" "$APP_DEST"

echo "Updating Spotlight index..."
mdimport "$APP_DEST"

echo "Done. Launch EmulatorManager from Spotlight."
