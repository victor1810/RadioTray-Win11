# Скачивает сторонние бинарники, которые не хранятся в Git:
#   * mpv.exe и LICENSE.GPL — из последнего релиза mpv-player/mpv;
#   * d3dcompiler_43.dll — из официального DirectX End-User Runtime (June 2010).
#
# Использование:
#   powershell -ExecutionPolicy Bypass -File .\tools\fetch-deps.ps1
#   powershell -ExecutionPolicy Bypass -File .\tools\fetch-deps.ps1 -DistDir .\dist

param(
    [string]$DistDir = (Join-Path $PSScriptRoot "..\dist")
)

$ErrorActionPreference = "Stop"

$dist = [System.IO.Path]::GetFullPath($DistDir)
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("RadioTray-Win11-deps-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

try {
    try { Add-Type -AssemblyName System.IO.Compression.FileSystem } catch { }
    try { Add-Type -AssemblyName System.IO.Compression } catch { }

    $headers = @{ "User-Agent" = "RadioTray-Win11-build" }
    if ($env:GITHUB_TOKEN) {
        $headers["Authorization"] = "Bearer $env:GITHUB_TOKEN"
    }

    Write-Host "Получаю информацию о последнем релизе mpv..."
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/mpv-player/mpv/releases/latest" -Headers $headers
    $asset = $release.assets |
        Where-Object { $_.name -match '^mpv-v[\d.]+-x86_64-w64-mingw32-full\.zip$' } |
        Select-Object -First 1
    if (-not $asset) {
        throw "Не найден архив mpv x86_64 full в релизе $($release.tag_name)."
    }

    $mpvZip = Join-Path $tmp "mpv.zip"
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $mpvZip -Headers $headers

    $zip = [System.IO.Compression.ZipFile]::OpenRead($mpvZip)
    try {
        foreach ($name in @("mpv.exe", "LICENSE.GPL")) {
            $entry = $zip.Entries | Where-Object { $_.FullName -eq $name } | Select-Object -First 1
            if (-not $entry) {
                throw "В архиве mpv нет файла $name."
            }
            $target = Join-Path $dist $name
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
            Write-Host ("  {0}: {1:N0} байт" -f $name, (Get-Item $target).Length)
        }
    }
    finally {
        $zip.Dispose()
    }
    Write-Host ("mpv {0} готов." -f $release.tag_name)

    Write-Host "Скачиваю DirectX End-User Runtime (June 2010) для d3dcompiler_43.dll..."
    $dxUrl = "https://download.microsoft.com/download/8/4/A/84A35BF1-DAFE-4AE8-82AF-AD2AE20B6B14/directx_Jun2010_redist.exe"
    $dxExe = Join-Path $tmp "directx_Jun2010_redist.exe"
    Invoke-WebRequest -Uri $dxUrl -OutFile $dxExe

    $dxDir = Join-Path $tmp "dx"
    New-Item -ItemType Directory -Force -Path $dxDir | Out-Null
    & $dxExe "/T:$dxDir" /Q | Out-Null

    $cab = Join-Path $dxDir "Jun2010_D3DCompiler_43_x64.cab"
    if (-not (Test-Path $cab)) {
        throw "В DirectX redist не найден $cab."
    }
    & expand.exe $cab -F:d3dcompiler_43.dll $dist | Out-Null

    # CAB содержит имя с заглавными буквами — приводим его к виду, жёстко
    # прописанному в build.ps1 и README.
    $extractedDll = Join-Path $dist "D3DCompiler_43.dll"
    if (Test-Path $extractedDll) {
        Rename-Item -Path $extractedDll -NewName "d3dcompiler_43.dll" -Force
    }

    $dll = Join-Path $dist "d3dcompiler_43.dll"
    if (-not (Test-Path $dll)) {
        throw "Не удалось извлечь d3dcompiler_43.dll."
    }
    Write-Host ("  d3dcompiler_43.dll: {0:N0} байт" -f (Get-Item $dll).Length)
    Write-Host "Зависимости готовы в $dist"
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
