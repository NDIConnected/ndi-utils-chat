$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$poc = Join-Path $root "NdiChatPoc"
$publishScript = Join-Path $root "scripts\publish.ps1"

Write-Host "=== NDI Chat 1.2 - publish ==="
& $publishScript

$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found. Publish completed; compile installer manually:"
    Write-Host "  ISCC.exe `"$(Join-Path $poc 'installer.iss')`""
    exit 0
}

Write-Host "=== Compiling installer ==="
Push-Location $poc
try {
    & $iscc "installer.iss"
    $setup = Join-Path $poc "NDI-CHAT-Setup-1.2.exe"
    if (Test-Path $setup) {
        Write-Host "Installer created: $setup"
    }
}
finally {
    Pop-Location
}
