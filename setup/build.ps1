# Builds setup\out\Driftdesk-Setup.exe from ui, src and config.default.json only. config.json, data, wallpapers, desktop-shortcuts and knowledge never go in.
param([string]$Root = (Split-Path $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$work = Join-Path $env:TEMP 'driftdesk-setup'; $pay = "$work\payload"; $out = "$PSScriptRoot\out"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $pay, $out | Out-Null
function Build { dotnet @args; if ($LASTEXITCODE) { throw "dotnet $($args[0]) failed" } }

# Built from a copy, so the running app's own build folder stays untouched. PathMap and no debug files keep this PC's folders out of the programs.
Copy-Item "$Root\src" "$work\src" -Recurse; Remove-Item "$work\src\bin", "$work\src\obj" -Recurse -Force -ErrorAction SilentlyContinue
Build publish "$work\src" -c Release -o "$pay\app" -v q --nologo -p:DebugType=none "-p:PathMap=$work\src=driftdesk" -p:SatelliteResourceLanguages=en -p:GenerateDocumentationFile=false
Remove-Item "$pay\app\*.xml", "$pay\app\*.pdb" -ErrorAction SilentlyContinue
Copy-Item "$Root\ui" "$pay\ui" -Recurse; Copy-Item "$Root\config.default.json", "$PSScriptRoot\..\LICENSE" $pay

# Licences of what is inside.
$nuget = "$env:USERPROFILE\.nuget\packages"; $wv = Get-ChildItem "$nuget\microsoft.web.webview2" -Directory | Select-Object -Last 1; $dn = Split-Path (Get-Command dotnet).Source
$parts = @('.NET runtime and Windows Desktop runtime', (Get-Content "$dn\LICENSE.txt" -Raw), (Get-Content "$dn\ThirdPartyNotices.txt" -Raw), 'Microsoft WebView2 SDK', (Get-Content "$($wv.FullName)\LICENSE.txt" -Raw), (Get-Content "$($wv.FullName)\NOTICE.txt" -Raw), 'NAudio', (Get-Content "$PSScriptRoot\NAudio-license.txt" -Raw))
[IO.File]::WriteAllText("$pay\THIRD-PARTY-NOTICES.txt", ($parts -join "`r`n`r`n----------------------------------------`r`n`r`n"))

Copy-Item $PSScriptRoot\Setup.cs, $PSScriptRoot\Setup.csproj, $PSScriptRoot\app.manifest (New-Item -ItemType Directory "$work\setup")
Build build "$work\setup" -c Release -o "$work\un" -v q --nologo -p:AssemblyName=uninstall
Copy-Item "$work\un\uninstall.exe" $pay
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($pay, "$work\payload.zip", 'Optimal', $false)
Build build "$work\setup" -c Release -o "$work\set" -v q --nologo --no-incremental -p:AssemblyName=Driftdesk-Setup "-p:Payload=$work\payload.zip"
Copy-Item "$work\set\Driftdesk-Setup.exe" $out -Force
Get-Item "$out\Driftdesk-Setup.exe" | Select-Object FullName, Length
