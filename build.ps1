# Builds MKW100 Editor, runs the tests and puts the program in the dist folder.
# Needs only Windows: the compiler is part of the .NET Framework 4.8 that comes with Windows 10 and 11.

param(
    [switch]$SkipTests,
    # Also saves pictures of the window in this folder
    [string]$Screenshots
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$msbuild = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
if (-not (Test-Path $msbuild)) { throw "MSBuild was not found at $msbuild" }

# Building the tests builds the program too.
# Warning MSB3644 is expected on a PC without the .NET Framework developer pack, and it does no harm.
$project = if ($SkipTests) { 'src\Mkw100Editor\Mkw100Editor.csproj' } else { 'tests\Mkw100Editor.Tests\Mkw100Editor.Tests.csproj' }
& $msbuild (Join-Path $root $project) /nologo /verbosity:minimal /target:Rebuild /property:Configuration=Release
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

if (-not $SkipTests) {
    $testArguments = @()
    if ($Screenshots) {
        $testArguments = '--screenshots', $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Screenshots)
    }
    & (Join-Path $root 'tests\Mkw100Editor.Tests\bin\Release\Mkw100Editor.Tests.exe') @testArguments
    if ($LASTEXITCODE -ne 0) { throw 'Some tests failed.' }
}

$dist = New-Item -ItemType Directory -Force (Join-Path $root 'dist')
Copy-Item (Join-Path $root 'src\Mkw100Editor\bin\Release\MKW100 Editor.exe') $dist -Force
Write-Host "`nReady: $(Join-Path $dist 'MKW100 Editor.exe')"
