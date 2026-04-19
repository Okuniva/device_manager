#!/bin/bash

# Script to build, kill old instance, and run EmulatorManager
# Usage: ./run-app.sh

cd "$(dirname "$0")"

echo "🧹 Cleaning EmulatorManager..."
dotnet clean EmulatorManager/EmulatorManager.csproj -f net10.0-maccatalyst

echo "🔨 Building EmulatorManager..."
dotnet build EmulatorManager/EmulatorManager.csproj -f net10.0-maccatalyst

if [ $? -eq 0 ]; then
    echo "✅ Build succeeded!"
    
    echo "🔪 Killing old instances..."
    ./kill-emulator-manager.sh
    
    echo "🚀 Starting EmulatorManager..."
    dotnet run --project EmulatorManager/EmulatorManager.csproj -f net10.0-maccatalyst
else
    echo "❌ Build failed!"
    exit 1
fi
