# Сборка RadioTray-Win11 (порт Radio++) для Windows.
#
# Требования:
#   * Windows 10/11 x64;
#   * .NET Framework 4.8 (в Windows 11 уже установлен);
#   * csc.exe из состава .NET Framework;
#   * mpv.exe и d3dcompiler_43.dll в папке dist (не хранятся в Git, положите их вручную).
#
# Использование:
#   powershell -ExecutionPolicy Bypass -File .\build.ps1
#   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Package
#   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Package -OutputDir .\artifacts -Version 1.5.0
#   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Package -Installer -OutputDir .\artifacts -Version 1.5.0
#
# -Package дополнительно собирает ZIP-комплект в $OutputDir
# (по умолчанию C:\Users\Public\RadioTray-Win11).

param(
    [switch]$Package,
    [switch]$Installer,
    [string]$OutputDir = "C:\Users\Public\RadioTray-Win11",
    [string]$Version = "1.5.0"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$dist = Join-Path $root "dist"
$assets = Join-Path $root "assets"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Не найден csc.exe: $csc. Установите .NET Framework 4.8."
}

# Пересборка невозможна, пока exe занят запущенным приложением.
$running = Get-Process -ErrorAction SilentlyContinue |
    Where-Object { $_.ProcessName -in @("RadioTray-Win11", "RADIOTR~1", "RadioPlusPlus", "RADIOP~1", "mpv") }
if ($running) {
    Write-Host "Останавливаю запущенные RadioTray-Win11/RadioPlusPlus/mpv..."
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 900
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem -Path $src -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }

$arguments = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/codepage:65001",
    "/win32icon:$assets\app.ico",
    "/win32manifest:$root\app.manifest",
    "/resource:$assets\icon.png,RadioTrayWin11.icon.png",
    "/resource:$assets\app.ico,RadioTrayWin11.app.ico",
    "/out:$dist\RadioTray-Win11.exe",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Web.Extensions.dll",
    "/reference:System.IO.Compression.FileSystem.dll"
) + $sources

& $csc $arguments
if ($LASTEXITCODE -ne 0) {
    throw "Сборка не удалась (код $LASTEXITCODE)."
}

$exe = Join-Path $dist "RadioTray-Win11.exe"
Write-Host ("Готово: {0} ({1:N0} байт)" -f $exe, (Get-Item $exe).Length)

foreach ($required in @("mpv.exe", "d3dcompiler_43.dll")) {
    if (-not (Test-Path (Join-Path $dist $required))) {
        Write-Warning "В dist отсутствует $required — без него воспроизведение не заработает."
    }
}

if ($Package) {
    $target = $OutputDir
    $staging = Join-Path $env:TEMP ("RadioTray-Win11_package_" + [Guid]::NewGuid().ToString("N"))

    New-Item -ItemType Directory -Force -Path $staging | Out-Null
    Copy-Item (Join-Path $dist "RadioTray-Win11.exe") $staging
    Copy-Item (Join-Path $dist "mpv.exe") $staging
    Copy-Item (Join-Path $dist "d3dcompiler_43.dll") $staging
    foreach ($doc in @("README.txt", "CHANGELOG.md", "LICENSE", "THIRD_PARTY_NOTICES.md")) {
        Copy-Item (Join-Path $root $doc) $staging -ErrorAction SilentlyContinue
    }
    Copy-Item (Join-Path $dist "LICENSE.GPL") $staging -ErrorAction SilentlyContinue

    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Get-ChildItem -Path $staging | Copy-Item -Destination $target -Force

    $zip = Join-Path $target "RadioTray-Win11-$Version-win64.zip"
    if (Test-Path $zip) {
        Remove-Item $zip -Force
    }
    Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $zip -CompressionLevel Optimal

    Remove-Item $staging -Recurse -Force

    Write-Host "Комплект: $target"
    Write-Host "Архив:   $zip"
}

if ($Installer) {
    $isccCandidates = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    )
    $iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        Write-Warning "Inno Setup 6 (ISCC.exe) не найден. Установщик не собран; ZIP уже готов."
    }
    else {
        $iss = Join-Path $root "installer\RadioTray-Win11.iss"
        if (-not (Test-Path $iss)) {
            throw "Не найден скрипт установщика: $iss"
        }
        New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
        & $iscc "/DAppVersion=$Version" "/O$OutputDir" $iss
        if ($LASTEXITCODE -ne 0) {
            throw "Сборка установщика не удалась (код $LASTEXITCODE)."
        }
        $setup = Join-Path $OutputDir "RadioTray-Win11-$Version-setup-win64.exe"
        if (Test-Path $setup) {
            Write-Host "Установщик: $setup"
        }
    }
}
