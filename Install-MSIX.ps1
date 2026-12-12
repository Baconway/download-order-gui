param(
    [switch]$Force = $false
)

$ErrorActionPreference = "Stop"

$defaultIniContent = @"
[Settings]
Decryptor = 
OutputFolder = 

[DownloadOrderMenu]
GameId = 
Version = 
Serial = 
DownloadOrderUrl = 
Encode = 
DownloadOrderPath = 
"@

function Ensure-IniFile {
    param([string]$IniPath)

    $dir = Split-Path -Parent $IniPath
    if (-not (Test-Path -LiteralPath $dir)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }

    if (-not (Test-Path -LiteralPath $IniPath)) {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllText($IniPath, $defaultIniContent, $utf8NoBom)
        Write-Host "Created AppData config: $IniPath"
    }
    else {
        Write-Host "Existing AppData config preserved: $IniPath"
    }
}

# 1. Pre-seed %LOCALAPPDATA%\download-order-gui\settings.ini
$appDataSeedIni = Join-Path $env:LOCALAPPDATA "download-order-gui\settings.ini"
Ensure-IniFile -IniPath $appDataSeedIni

# 2. Locate and run the MSIX package installer (Add-AppDevPackage.ps1 / Install.ps1)
$packageSearchDir = $PSScriptRoot
$installScript = Join-Path $packageSearchDir "Install.ps1"

if (-not (Test-Path -LiteralPath $installScript)) {
    $appPackagesRoot = Join-Path $PSScriptRoot "download-order-gui (Package)\AppPackages"
    $latestMsix = Get-ChildItem -Path $appPackagesRoot -Recurse -Filter "*.msix" -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\Dependencies\\' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if (-not $latestMsix) {
        throw "Could not find a built .msix package under $appPackagesRoot. Build the packaging project first."
    }

    $packageSearchDir = $latestMsix.DirectoryName
    $installScript = Join-Path $packageSearchDir "Install.ps1"
}

Write-Host "Installing MSIX package from: $packageSearchDir"
if ($Force) {
    & powershell.exe -ExecutionPolicy Bypass -File $installScript -Force
}
else {
    & powershell.exe -ExecutionPolicy Bypass -File $installScript
}

# 3. Ensure packaged AppData LocalState\settings.ini exists immediately after installation
$pkg = Get-AppxPackage -Name "d349205b-e7c6-472e-9eab-944064f0627f" | Select-Object -First 1
if ($pkg) {
    $packagedLocalStateIni = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState\settings.ini"
    Ensure-IniFile -IniPath $packagedLocalStateIni
    Write-Host "MSIX installation and AppData settings.ini setup complete."
}
else {
    Write-Warning "Package registration was not detected for current user; settings.ini is pre-seeded at $appDataSeedIni and will be adopted on first launch."
}

