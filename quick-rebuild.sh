#!/bin/bash

# Quick rebuild and restart script
# Usage: ./quick-rebuild.sh

cd "$(dirname "$0")"

echo "🔄 Quick rebuild and restart..."

# Build
dotnet build EmulatorManager/EmulatorManager.csproj -f net10.0-maccatalyst -q

if [ $? -eq 0 ]; then
    # Kill old instances properly
    ./kill-emulator-manager.sh
    
    # Run in background
    echo "✅ Restarting app..."
    dotnet run --project EmulatorManager/EmulatorManager.csproj -f net10.0-maccatalyst &
    
    echo "🎉 App is starting!"
else
    echo "❌ Build failed!"
    exit 1
fi
