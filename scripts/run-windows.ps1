param(
    [ValidateSet("wpf", "avalonia")]
    [string]$Ui = "avalonia"
)
if ($Ui -eq "wpf") {
    Write-Host "Starting OS Lab Studio (WPF — Windows)..."
    dotnet run --project src/OsSim.Wpf/OsSim.Wpf.csproj
} else {
    Write-Host "Starting OS Lab Studio (Avalonia — Cross-Platform)..."
    dotnet run --project src/OsSim.Avalonia/OsSim.Avalonia.csproj
}
