param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw '.NET Framework 4.8 x64 compiler was not found. Install or enable .NET Framework 4.8.'
}
$wpf = Join-Path (Split-Path -Parent $csc) 'WPF'
$refs = @(
    "/reference:$wpf\UIAutomationClient.dll",
    "/reference:$wpf\UIAutomationTypes.dll",
    "/reference:$wpf\WindowsBase.dll"
)
foreach ($reference in $refs) {
    if (-not (Test-Path -LiteralPath $reference.Substring('/reference:'.Length))) {
        throw "Missing assembly: $reference"
    }
}
$icon = Join-Path $PSScriptRoot 'WinGlass.ico'
$src = Join-Path $PSScriptRoot 'GlassAuto.cs'
$testSrc = Join-Path $PSScriptRoot 'GlassAuto.Tests.cs'
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$exe = Join-Path $OutputDirectory 'WinGlass.exe'
$testExe = Join-Path $OutputDirectory 'WinGlass.Tests.exe'
& $csc /nologo /platform:x64 /target:winexe /optimize+ /codepage:65001 @refs "/win32icon:$icon" "/out:$exe" $src
if ($LASTEXITCODE -ne 0) { throw "WinGlass compilation failed ($LASTEXITCODE)" }
& $csc /nologo /platform:x64 /target:exe /main:GlassAutoTests /define:WIN_GLASS_TEST /optimize+ /codepage:65001 @refs "/out:$testExe" $src $testSrc
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed ($LASTEXITCODE)" }
Get-FileHash -Algorithm SHA256 -LiteralPath $exe | Format-Table -AutoSize
Write-Output "Build complete: $OutputDirectory"
