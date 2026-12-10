$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force dist | Out-Null
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/win32icon:assets/quietfence.ico')
$sourceFiles = @('src/Rules.cs','src/Hosts.cs','src/Desktop.cs')
& $compiler @common '/target:winexe' '/win32manifest:app.manifest' '/out:dist/QuietFence.exe' @sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Application build failed' }
& $compiler @common '/target:exe' '/main:Tests' '/out:dist/Checks.exe' @sourceFiles tests/Tests.cs
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& .\dist\Checks.exe
if ($LASTEXITCODE -ne 0) { throw 'Test failure' }
Remove-Item dist/Checks.exe
$hash = (Get-FileHash dist/QuietFence.exe -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Encoding ascii dist/SHA256SUMS.txt "$hash  QuietFence.exe"
