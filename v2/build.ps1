param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'),
    [ValidateSet('all', 'x64', 'arm64')][string]$Architecture = 'all'
)
$ErrorActionPreference = 'Stop'

function Find-RoslynCsc {
    $candidates = New-Object System.Collections.Generic.List[string]
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        try {
            $found = & $vswhere -latest -prerelease -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' 2>$null
            foreach ($p in $found) { if ($p) { $candidates.Add($p) } }
        } catch {}
    }
    foreach ($root in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
        if (-not $root) { continue }
        $vsRoot = Join-Path $root 'Microsoft Visual Studio'
        if (Test-Path -LiteralPath $vsRoot) {
            Get-ChildItem -LiteralPath $vsRoot -Recurse -Filter 'csc.exe' -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -like '*\Roslyn\csc.exe' } |
                ForEach-Object { $candidates.Add($_.FullName) }
        }
    }
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

function Test-PeHeader([string]$Path, [uint16]$ExpectedMachine, [uint16]$ExpectedMagic) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 0x40) { throw "PE file too small: $Path" }
    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($peOffset -le 0 -or $peOffset + 26 -gt $bytes.Length) { throw "Invalid PE offset in: $Path" }
    $sig = [BitConverter]::ToUInt32($bytes, $peOffset)
    if ($sig -ne 0x00004550) { throw "Invalid PE signature in: $Path" }
    $machine = [BitConverter]::ToUInt16($bytes, $peOffset + 4)
    $magic = [BitConverter]::ToUInt16($bytes, $peOffset + 24)
    if ($machine -ne $ExpectedMachine -or $magic -ne $ExpectedMagic) {
        throw ("PE mismatch for {0}: Machine=0x{1:X4} (expected 0x{2:X4}), Magic=0x{3:X4} (expected 0x{4:X4})" -f $Path, $machine, $ExpectedMachine, $magic, $ExpectedMagic)
    }
    return ("Machine=0x{0:X4} Magic=0x{1:X4}" -f $machine, $magic)
}

$fx64 = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$legacyCsc = Join-Path $fx64 'csc.exe'
$roslynCsc = Find-RoslynCsc
if (-not (Test-Path -LiteralPath $legacyCsc) -and -not $roslynCsc) {
    throw '.NET Framework 4.8 compiler was not found. Install .NET Framework 4.8 or Visual Studio Build Tools.'
}

$targets = @()
if ($Architecture -eq 'x64') {
    $targets = @('x64')
} elseif ($Architecture -eq 'arm64') {
    if (-not $roslynCsc) { throw 'Roslyn csc.exe is required to build ARM64 binaries.' }
    $targets = @('arm64')
} else {
    $targets = @('x64')
    if ($roslynCsc) {
        $targets += 'arm64'
    } else {
        Write-Warning 'Roslyn csc.exe not found; building x64 only.'
    }
}

$icon = Join-Path $PSScriptRoot 'WinGlass.ico'
$manifest = Join-Path $PSScriptRoot 'WinGlass.manifest'
$src = Join-Path $PSScriptRoot 'GlassAuto.cs'
$testSrc = Join-Path $PSScriptRoot 'GlassAuto.Tests.cs'
$refs = @(
    "/r:$fx64\mscorlib.dll",
    "/r:$fx64\System.dll",
    "/r:$fx64\System.Core.dll",
    "/r:$fx64\System.Drawing.dll",
    "/r:$fx64\System.Windows.Forms.dll"
)

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path

$builtExes = @()
foreach ($arch in $targets) {
    $csc = if ($roslynCsc) { $roslynCsc } else { $legacyCsc }
    $expectedMachine = if ($arch -eq 'arm64') { [uint16]0xAA64 } else { [uint16]0x8664 }
    $exeName = "WinGlass-$arch.exe"
    $testName = if ($arch -eq 'x64') { 'WinGlass.Tests.exe' } else { "WinGlass.Tests-$arch.exe" }
    $exePath = Join-Path $OutputDirectory $exeName
    $testPath = Join-Path $OutputDirectory $testName

    $commonArgs = @('/nologo', '/optimize+', '/codepage:65001', "/platform:$arch")
    if ($roslynCsc) {
        $commonArgs += @('/nostdlib', '/noconfig')
        $commonArgs += $refs
    }

    Write-Output "Building $arch with $csc ..."
    & $csc @commonArgs '/target:winexe' "/win32icon:$icon" "/win32manifest:$manifest" "/out:$exePath" $src
    if ($LASTEXITCODE -ne 0) { throw "WinGlass $arch compilation failed ($LASTEXITCODE)" }
    $peInfo = Test-PeHeader -Path $exePath -ExpectedMachine $expectedMachine -ExpectedMagic 0x020B
    Write-Output "  Verified $exeName ($peInfo)"

    & $csc @commonArgs '/target:exe' '/main:GlassAutoTests' '/define:WIN_GLASS_TEST' "/win32manifest:$manifest" "/out:$testPath" $src $testSrc
    if ($LASTEXITCODE -ne 0) { throw "WinGlass.Tests $arch compilation failed ($LASTEXITCODE)" }
    $testPeInfo = Test-PeHeader -Path $testPath -ExpectedMachine $expectedMachine -ExpectedMagic 0x020B
    Write-Output "  Verified $testName ($testPeInfo)"

    $builtExes += $exePath
    if ($arch -eq 'x64') {
        $compatExe = Join-Path $OutputDirectory 'WinGlass.exe'
        Copy-Item -LiteralPath $exePath -Destination $compatExe -Force
        [void](Test-PeHeader -Path $compatExe -ExpectedMachine 0x8664 -ExpectedMagic 0x020B)
    }
}

Get-FileHash -Algorithm SHA256 -LiteralPath $builtExes | Format-Table -AutoSize
Write-Output "Build complete: $OutputDirectory"
