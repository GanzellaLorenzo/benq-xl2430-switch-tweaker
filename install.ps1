#requires -Version 5.0
[CmdletBinding()]
param([switch]$Force)

$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------------------
# DEPRECATED. This installs a watchdog that writes 0xDC = 0 whenever an
# S-Switch button is pressed, to undo the preset. That write was measured to
# latch the scaler: the screen becomes a permanent double image, no register
# shows it, and only a video-device bounce or a power cycle clears it.
#
# Use XL2430.exe (build-app.ps1) instead, and cover the preset buttons.
# ---------------------------------------------------------------------------

if (-not $Force) {
    Write-Host ''
    Write-Host '  O keeper esta DESCONTINUADO.' -ForegroundColor Yellow
    Write-Host '  Escrever 0xDC=0 trava o scaler e deixa a imagem dupla.' -ForegroundColor Yellow
    Write-Host '  Use o XL2430.exe (build-app.ps1) e cubra os botoes do puck.' -ForegroundColor Yellow
    Write-Host ''
    Write-Host '  Se quiser reproduzir as medicoes mesmo assim: .\install.ps1 -Force' -ForegroundColor DarkGray
    Write-Host ''
    exit 1
}

$exe = Join-Path $PSScriptRoot 'XLKeeper.exe'
if (-not (Test-Path $exe)) {
    throw 'XLKeeper.exe not found. Run .\build.ps1 first.'
}

$dir = Join-Path $env:LOCALAPPDATA 'XLKeeper'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
Copy-Item $exe (Join-Path $dir 'XLKeeper.exe') -Force

schtasks /create /tn XLKeeper /tr "`"$dir\XLKeeper.exe`"" /sc onlogon /it /f | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'failed to register the scheduled task' }

schtasks /run /tn XLKeeper | Out-Null

Write-Host "Installed to $dir" -ForegroundColor Green
Write-Host 'Registered to start at logon (interactive session).'
Write-Host "Log: $env:TEMP\xlkeeper.log"
