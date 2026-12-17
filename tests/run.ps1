$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path -LiteralPath $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
    New-Item -ItemType Directory -Path work\tests -Force | Out-Null
    & $csc /nologo /codepage:65001 /out:work\tests\Isolated.exe tests\Isolated.cs
    if ($LASTEXITCODE) { throw "Cannot compile desktop test harness" }
    & .\src\build.ps1 -Output "$pwd\work\tests\Test.exe" -TestFile "$pwd\tests\AppTest.cs" -TestMain Nocturne.AppWindow
    foreach ($mode in 'full','background','roundtrip') {
        & .\work\tests\Isolated.exe 30 .\work\tests\Test.exe $mode
        if ($LASTEXITCODE) { throw "Failed test suite $mode" }
    }
    Add-Type -AssemblyName System.Windows.Forms
    if ([System.Windows.Forms.Screen]::AllScreens.Length -eq 2) {
        & $csc /nologo /codepage:65001 /out:work\tests\Move.exe /r:System.Windows.Forms.dll,System.Drawing.dll tests\Move.cs src\WindowMover.cs
        if ($LASTEXITCODE) { throw "Cannot compile movement tests" }
        & .\work\tests\Move.exe
        if ($LASTEXITCODE) { throw "Movement tests failed" }
    }
}
finally { Pop-Location }