param([string]$Output = "$PSScriptRoot\Sumrak.exe", [string]$TestMain = "", [string]$TestFile = "")
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path -LiteralPath $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
$wpf = "$(Split-Path -Parent $csc)\WPF"
$license = Join-Path (Split-Path -Parent $PSScriptRoot) 'LICENSE'
$obj = Join-Path $PSScriptRoot 'obj'
New-Item -ItemType Directory -Force -Path $obj | Out-Null
$dest = [IO.Path]::GetFullPath($Output)
Push-Location -LiteralPath $obj
try {
    if (!(Test-Path -LiteralPath .\Sumrak.ico) -or (Get-Item "$PSScriptRoot\Artwork.cs").LastWriteTime -gt (Get-Item .\Sumrak.ico).LastWriteTime) {
        & $csc /nologo /codepage:65001 /target:exe /r:System.Drawing.dll "$PSScriptRoot\Artwork.cs"
        if ($LASTEXITCODE) { throw "Artwork build failed" }
        & .\Artwork.exe
        if ($LASTEXITCODE) { throw "Artwork generation failed" }
    }
    $sources = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.cs | Where-Object Name -ne 'Artwork.cs').FullName
    $target = @('/target:winexe','/main:Nocturne.Program')
    if ($TestFile) {
        $target = @('/target:exe',"/main:$TestMain",'/define:TEST')
        $sources += $TestFile
    }
    & $csc /nologo /codepage:65001 /platform:anycpu /optimize+ @target "/out:$dest" /win32icon:Sumrak.ico  @sources "/win32manifest:$PSScriptRoot\app.manifest" "/lib:$wpf" /r:Microsoft.CSharp.dll,PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.Xml.Linq.dll /resource:sky0.png,sky0 /resource:sky1.png,sky1 /resource:sky2.png,sky2 /resource:Sumrak.ico,appicon /resource:logo.png,logo "/resource:$PSScriptRoot\Theme.xaml,theme" "/resource:$license,license"
    if ($LASTEXITCODE) { throw "Application build failed" }
}
finally { Pop-Location }
