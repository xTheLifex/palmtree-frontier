$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "artifacts"
$publish = Join-Path $out "win-x64"

if (Test-Path $publish) {
    Remove-Item $publish -Recurse -Force
}

dotnet publish (Join-Path $root "src\PrototypeStudio.App\PrototypeStudio.App.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained false `
    -o $publish

$zip = Join-Path $out "PrototypeStudio-win-x64.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

Compress-Archive -Path $publish -DestinationPath $zip
Write-Host "Wrote $zip"
