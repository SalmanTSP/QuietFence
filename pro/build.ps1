$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Set-Location $PSScriptRoot
$repo='GameTechDev/PresentMon'
$tag='v2.6.1'
$release=Invoke-RestMethod "https://api.github.com/repos/$repo/releases/tags/$tag"
$asset=@($release.assets | Where-Object name -match '(?i)^PresentMon.*-x64\.exe$')
if($asset.Count -ne 1){throw "Unexpected PresentMon release layout: $($release.assets.name)"}
$out=New-Item -ItemType Directory -Force package
Invoke-WebRequest -TimeoutSec 90 -UseBasicParsing $asset[0].browser_download_url -OutFile "$out/PresentMon.exe"
$digest='sha256:'+(Get-FileHash "$out/PresentMon.exe").Hash.ToLowerInvariant()
if ($digest -ne $asset[0].digest){throw "Upstream digest mismatch"}
Invoke-WebRequest -TimeoutSec 90 -UseBasicParsing "https://raw.githubusercontent.com/$repo/$tag/LICENSE.txt" -OutFile "$out/PresentMon-LICENSE.txt"
Copy-Item manual.md "$out/READ-ME.md"
Copy-Item ../dist/QuietFence.exe "$out/QuietFence.exe"
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:pro.ico /r:System.Windows.Forms.dll /r:System.Windows.Forms.DataVisualization.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /out:package\QuietFencePro.exe Data.cs Recorder.cs Report.cs UI.cs SelfTest.cs
if($LASTEXITCODE){throw 'compile failed'}
Write-Host 'Running Windows recorder and UI smoke test'
$p=Start-Process "$out/QuietFencePro.exe" '--smoke' -PassThru -WorkingDirectory $PSScriptRoot
if(-not $p.WaitForExit(60000)){$p.Kill(); throw 'Desktop smoke timeout'}
if($p.ExitCode){if(Test-Path smoke-error.txt){Get-Content smoke-error.txt}; throw 'Windows UI/metrics tests failed'}
Compress-Archive -Path "$out/*" -DestinationPath QuietFence-Pro-Windows-x64.zip -Force
$hash=(Get-FileHash QuietFence-Pro-Windows-x64.zip).Hash.ToLowerInvariant()
Set-Content -Encoding ascii SHA256SUMS.txt "$hash  QuietFence-Pro-Windows-x64.zip"
