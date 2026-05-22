$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "NdiChatPoc\NdiChatPoc.csproj"
$out = Join-Path $root "NdiChatPoc\publish_win_x64"

Write-Host "Publishing NDI Chat to $out"
dotnet publish $proj -c Release -r win-x64 --self-contained true -o $out /p:PublishSingleFile=true

$ndiDll = Join-Path $root "native\Processing.NDI.Lib.x64.dll"
if (Test-Path $ndiDll) {
    Copy-Item $ndiDll $out -Force
    Write-Host "Copied NDI DLL."
} else {
    Write-Warning "native\Processing.NDI.Lib.x64.dll not found - copy it before distributing."
}

Write-Host "Done."
