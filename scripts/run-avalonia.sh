#!/usr/bin/env bash
set -euo pipefail
echo "Starting OS Lab Studio (Avalonia — Linux/macOS/Windows)..."
dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
