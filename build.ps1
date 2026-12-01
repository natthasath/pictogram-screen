# Builds dist\PictogramScreen.exe with the C# compiler that ships with Windows (.NET Framework 4.8).
# No SDK install needed. Downloads the WebView2 SDK and the IBM Plex Sans Thai font on first run.
# If Inno Setup 6 is installed, also builds the installer dist\PictogramScreen-Setup.exe.
param([string]$Version = '1.1.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$webview2Version = '1.0.2903.40'
$pkg = "build\packages\webview2"
$obj = "build\obj"

New-Item -ItemType Directory -Force $obj, dist, app\web\fonts | Out-Null

if (-not (Test-Path "$pkg\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
    Write-Host "Downloading WebView2 SDK $webview2Version..."
    Invoke-WebRequest "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$webview2Version" -OutFile build\packages\webview2.zip
    Expand-Archive build\packages\webview2.zip $pkg -Force
}

if (-not (Test-Path app\web\fonts\Doto.ttf)) {
    Write-Host "Downloading app\web\fonts\Doto.ttf..."
    Invoke-WebRequest "https://github.com/google/fonts/raw/main/ofl/doto/Doto%5BROND,wght%5D.ttf" -OutFile app\web\fonts\Doto.ttf
}

if (-not (Test-Path app\web\fonts\Geist.ttf)) {
    Write-Host "Downloading app\web\fonts\Geist.ttf..."
    Invoke-WebRequest "https://github.com/google/fonts/raw/main/ofl/geist/Geist%5Bwght%5D.ttf" -OutFile app\web\fonts\Geist.ttf
}

foreach ($w in 'Regular', 'Medium', 'SemiBold', 'Bold') {
    $font = "app\web\fonts\IBMPlexSansThai-$w.ttf"
    if (-not (Test-Path $font)) {
        Write-Host "Downloading $font..."
        Invoke-WebRequest "https://github.com/google/fonts/raw/main/ofl/ibmplexsansthai/IBMPlexSansThai-$w.ttf" -OutFile $font
    }
}

& "$PSScriptRoot\app\make-icon.ps1" -Out "$obj\app.ico"

# Version info shown in the exe's file properties.
@"
using System.Reflection;
[assembly: AssemblyTitle("Pictogram Screen")]
[assembly: AssemblyProduct("Pictogram Screen")]
[assembly: AssemblyCompany("Natthasath Saksupanara")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
"@ | Set-Content "$obj\AssemblyInfo.cs" -Encoding UTF8

$lib = "$pkg\lib\net462"
$resources = @(
    "/resource:$obj\app.ico,app.ico"
    "/resource:$lib\Microsoft.Web.WebView2.Core.dll,bin/Microsoft.Web.WebView2.Core.dll"
    "/resource:$lib\Microsoft.Web.WebView2.WinForms.dll,bin/Microsoft.Web.WebView2.WinForms.dll"
    "/resource:$pkg\runtimes\win-x64\native\WebView2Loader.dll,bin/WebView2Loader.dll"
    # The page reuses the web version's styles and screen data.
    "/resource:src\styles.css,web/styles.css"
    "/resource:src\screens.js,web/screens.js"
    "/resource:src\dotmatrix.js,web/dotmatrix.js"
)
Get-ChildItem app\web -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring((Resolve-Path app\web).Path.Length + 1).Replace('\', '/')
    $resources += "/resource:$($_.FullName),web/$rel"
}

& $csc /nologo /target:winexe /platform:x64 /optimize+ `
    /out:dist\PictogramScreen.exe `
    /win32icon:$obj\app.ico /win32manifest:app\app.manifest `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
    /r:$lib\Microsoft.Web.WebView2.Core.dll /r:$lib\Microsoft.Web.WebView2.WinForms.dll `
    @resources "$obj\AssemblyInfo.cs" (Get-ChildItem app\src\*.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$outputs = @('dist\PictogramScreen.exe')

$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if ($iscc) {
    & $iscc /Q "/DAppVersion=$Version" app\setup.iss
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed" }
    $outputs += 'dist\PictogramScreen-Setup.exe'
} else {
    Write-Warning "Inno Setup 6 not found, skipping the installer. Install it with: winget install JRSoftware.InnoSetup"
}

Get-Item $outputs | Select-Object FullName, @{ n = 'SizeKB'; e = { [int]($_.Length / 1KB) } }
