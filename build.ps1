# Builds Superlight-Pair.exe with the C# compiler that ships with Windows, then runs the simulated tests.
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
$out = Join-Path $env:TEMP 'SuperlightPair.Tests'
New-Item -ItemType Directory -Force $out | Out-Null
& $csc /nologo /codepage:65001 /out:"$out\MakeIcon.exe" "$root\Logo.cs" "$root\MakeIcon.cs"
if ($LASTEXITCODE) { throw 'Icon build failed' }
& "$out\MakeIcon.exe" $root
if ($LASTEXITCODE) { throw 'Icon failed' }
& $csc /nologo /codepage:65001 /out:"$out\Tests.exe" /resource:"$root\logo.ico,logo.ico" "$root\Language.cs" "$root\Core.cs" "$root\Log.cs" "$root\Logo.cs" "$root\Controls.cs" "$root\Board.cs" "$root\MainForm.cs" "$root\Tests.cs" "$root\UiTests.cs"
if ($LASTEXITCODE) { throw 'Test build failed' }
& "$out\Tests.exe" $out
if ($LASTEXITCODE) { throw 'Tests failed' }
& $csc /nologo /codepage:65001 /optimize /platform:x64 /target:winexe /win32icon:"$root\logo.ico" /resource:"$root\logo.ico,logo.ico" /out:"$out\Superlight-Pair.exe" "$root\Language.cs" "$root\Core.cs" "$root\Log.cs" "$root\Usb.cs" "$root\Logo.cs" "$root\Controls.cs" "$root\Board.cs" "$root\MainForm.cs" "$root\App.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
try { Copy-Item "$out\Superlight-Pair.exe" "$root\Superlight-Pair.exe" -Force }
catch { throw 'Close Superlight Pair, then run build.ps1 again.' }
"Screenshots: $out"