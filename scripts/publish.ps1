param(
    [switch]$RequireNdiDll
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "NDI-Chat\NDI-Chat.csproj"
$out = Join-Path $root "NDI-Chat\publish_win_x64"
$ndiDll = Join-Path $root "native\Processing.NDI.Lib.x64.dll"

Write-Host "Publishing NDI Chat to $out"
if (Test-Path $out) {
    Remove-Item $out -Recurse -Force
}
dotnet publish $proj -c Release -r win-x64 --self-contained true -o $out /p:PublishSingleFile=true

if (Test-Path $ndiDll) {
    Copy-Item $ndiDll $out -Force
    Write-Host "Copied Processing.NDI.Lib.x64.dll to publish output."
} elseif ($RequireNdiDll) {
    throw "native\Processing.NDI.Lib.x64.dll not found (required for installer)."
} else {
    Write-Warning "native\Processing.NDI.Lib.x64.dll not found - copy it before distributing or building the installer."
}

Write-Host "Done."
