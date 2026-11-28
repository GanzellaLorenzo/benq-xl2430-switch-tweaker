#requires -Version 5.0
$ErrorActionPreference = 'Stop'

# Compila o XL2430.exe (seletor de perfis) na Área de Trabalho.
# Nao precisa de SDK: usa o csc.exe do .NET Framework.

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe nao encontrado (.NET Framework 4.x)' }

$out = Join-Path ([Environment]::GetFolderPath('Desktop')) 'XL2430.exe'

& $csc /nologo /target:winexe /optimize+ `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /out:"$out" tools\XLProfiles.cs

if ($LASTEXITCODE -ne 0) { throw 'falha na compilacao' }
Write-Host "gerado: $out" -ForegroundColor Green
