$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$appDir = Join-Path $root "NDI-Chat"
$publishScript = Join-Path $root "scripts\publish.ps1"
$ndiDll = Join-Path $root "native\Processing.NDI.Lib.x64.dll"
$sdkDll = "${env:ProgramFiles}\NDI\NDI 6 SDK\Bin\x64\Processing.NDI.Lib.x64.dll"

function Ensure-NdiDll {
    if (Test-Path $ndiDll) {
        return
    }

    if (Test-Path $sdkDll) {
        $nativeDir = Join-Path $root "native"
        if (-not (Test-Path $nativeDir)) {
            New-Item -ItemType Directory -Path $nativeDir | Out-Null
        }
        Copy-Item $sdkDll $ndiDll -Force
        Write-Host "Copied NDI DLL from NDI 6 SDK to native\"
        return
    }

    throw @"
Processing.NDI.Lib.x64.dll is required for the installer.
Place it in: $ndiDll
Or install the NDI 6 SDK (Bin\x64).
"@
}

Write-Host "=== NDI Chat - installer build ==="
Ensure-NdiDll

& $publishScript -RequireNdiDll

$publishedDll = Join-Path $appDir "publish_win_x64\Processing.NDI.Lib.x64.dll"
if (-not (Test-Path $publishedDll)) {
    throw "Publish output missing NDI DLL: $publishedDll"
}

Write-Host "NDI runtime included: $publishedDll"

$isccCandidates = @(
    "C:\InnoSetup6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found. Publish completed; compile installer manually:"
    Write-Host "  ISCC.exe `"$(Join-Path $appDir 'installer.iss')`""
    exit 0
}

Write-Host "=== Compiling installer ==="
Push-Location $appDir
try {
    & $iscc "installer.iss"
    $setup = Join-Path $appDir "NDI-CHAT-Setup-1.3.1.exe"
    if (Test-Path $setup) {
        Write-Host "Installer created: $setup"
    }
}
finally {
    Pop-Location
}
