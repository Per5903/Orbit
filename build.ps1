# Windows PowerShell 5.1+ or PowerShell 7 on Windows x64.
[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$FullTest,
    [string]$SdkPackage
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Orbit requires 64-bit Windows.'
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$releaseKey = 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf) -or
    (Get-ItemProperty -LiteralPath $releaseKey -Name Release).Release -lt 528040) {
    throw 'Install .NET Framework 4.8 or newer and run this build again.'
}
$source = Join-Path $PSScriptRoot 'src'
$work = Join-Path $PSScriptRoot 'artifacts'
$output = Join-Path $work 'Orbit'
$cache = Join-Path $PSScriptRoot '.cache'
$version = '1.0.2903.40'
$digest = 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74'
$package = "microsoft.web.webview2.$version.nupkg"
$endpoint = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$package"
$packagePath = Join-Path $cache $package

function Assert-OrbitSdk([string]$Path) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -cne $digest) {
        throw "Unexpected WebView2 SDK SHA-256. Refusing to use $Path"
    }
}

# Restore only the files needed by this WPF application.
if ($SdkPackage) {
    $packagePath = (Resolve-Path -LiteralPath $SdkPackage).Path
} elseif (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
    [void][IO.Directory]::CreateDirectory($cache)
    $download = Join-Path $cache ([guid]::NewGuid().ToString('N') + '.download')
    $previousProtocols = [Net.ServicePointManager]::SecurityProtocol
    $previousProgress = $ProgressPreference
    try {
        $ProgressPreference = 'SilentlyContinue'
        [Net.ServicePointManager]::SecurityProtocol = $previousProtocols -bor [Net.SecurityProtocolType]::Tls12
        Write-Host "Restoring WebView2 SDK $version from NuGet..."
        Invoke-WebRequest -UseBasicParsing -Uri $endpoint -OutFile $download -TimeoutSec 120
        Assert-OrbitSdk $download
        [IO.File]::Move($download, $packagePath)
    } finally {
        $ProgressPreference = $previousProgress
        [Net.ServicePointManager]::SecurityProtocol = $previousProtocols
        if ([IO.File]::Exists($download)) { Remove-Item -LiteralPath $download -Force }
    }
}
Assert-OrbitSdk $packagePath
Add-Type -AssemblyName System.IO.Compression.FileSystem
[void][IO.Directory]::CreateDirectory($output)
$entries = [ordered]@{
    'lib/net462/Microsoft.Web.WebView2.Core.dll' = 'Microsoft.Web.WebView2.Core.dll'
    'lib/net462/Microsoft.Web.WebView2.Wpf.dll' = 'Microsoft.Web.WebView2.Wpf.dll'
    'runtimes/win-x64/native/WebView2Loader.dll' = 'WebView2Loader.dll'
    'LICENSE.txt' = 'WebView2-LICENSE.txt'
    'NOTICE.txt' = 'WebView2-NOTICE.txt'
}
$archive = [IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    foreach ($entryName in $entries.Keys) {
        $entry = $archive.GetEntry($entryName)
        if ($null -eq $entry) { throw "Missing $entryName in SDK" }
        $dest = Join-Path $output $entries[$entryName]
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dest,$true)
    }
} finally { $archive.Dispose() }

$references = @('PresentationCore','PresentationFramework','WindowsBase','UIAutomationClient','UIAutomationTypes') | ForEach-Object {
    "/r:$framework\WPF\$_.dll"
}
$flags = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    '/win32icon:Orbit.ico', '/r:System.Xaml.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll',
    '/r:System.Security.dll', '/r:System.Net.Http.dll',
    "/r:$output\Microsoft.Web.WebView2.Core.dll", "/r:$output\Microsoft.Web.WebView2.Wpf.dll"
) + $references
# WPF's pack URI resolver expects lower-case paths in <assembly>.g.resources.
# Store the same three static typefaces in each executable. Never install fonts.
$fontSource = Join-Path $source 'fonts'
$fontPack = Join-Path $work 'OrbitFonts.resources'
$resources = [Resources.ResourceWriter]::new($fontPack)
try {
    foreach ($font in @('Inter-Regular.ttf','Inter-SemiBold.ttf','InterDisplay-Bold.ttf')) {
        $stream = [IO.File]::OpenRead((Join-Path $fontSource $font))
        $resources.AddResource(('fonts/' + $font.ToLowerInvariant()),$stream,$true)
    }
} finally { $resources.Dispose() }
Push-Location -LiteralPath $source
try {
    $files = @(Get-ChildItem -LiteralPath $source -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { '.\' + $_.Name })
    foreach ($exe in @('Orbit.exe','Orbit-Quick.exe')) {
        $assembly = [IO.Path]::GetFileNameWithoutExtension($exe)
        $options = $flags + @("/out:$output\$exe", "/resource:$fontPack,$assembly.g.resources")
        if ($exe -eq 'Orbit-Quick.exe') { $options += '/define:QUICK' }
        & $compiler @options @files
        if ($LASTEXITCODE -ne 0) { throw "Compilation failed for $exe" }
    }
} finally { Pop-Location }
Copy-Item -LiteralPath (Join-Path $fontSource 'Inter-LICENSE.txt') -Destination $output -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.txt') -Destination $output -Force

function Invoke-OrbitTest {
    param([string]$Name,[string]$Program,[string[]]$Switches,[string]$Success,[int]$Timeout)
    $testDir = Join-Path $testRoot $Name
    [void][IO.Directory]::CreateDirectory($testDir)
    $process = Start-Process -FilePath (Join-Path $output $Program) -WindowStyle Hidden -WorkingDirectory $testDir -ArgumentList $Switches -PassThru
    try {
        if (-not $process.WaitForExit($Timeout * 1000)) {
            if (-not $process.HasExited) { Stop-Process -InputObject $process -Force }
            throw "Timeout for $Name in $testDir"
        }
        if ($process.ExitCode -ne 0) { throw "$Name failed with exit code $($process.ExitCode). See $testDir" }
    } finally { $process.Dispose() }
    if ($Success) {
        $logs = @(Get-ChildItem -LiteralPath $testDir -File -Filter 'tests.txt' -Recurse)
        if ($logs.Count -ne 1) { throw "Expected one test log in $testDir" }
        $lines = @(Get-Content -LiteralPath $logs[0].FullName -Encoding UTF8)
        if ($lines.Count -lt 1 -or $lines[-1] -notlike $Success -or ($lines -match '^FAIL ')) {
            throw "Incomplete $Name test. See $testDir"
        }
        $score = @($lines -match '^OK   ').Count
        Write-Host "PASS $Name ($score checks)"
    } else {
        Write-Host "PASS $Name"
    }
}
if ($Test -or $FullTest) {
    $testRoot = Join-Path $work ('tests-' + [guid]::NewGuid().ToString('N'))
    Write-Host "Isolated reports: $testRoot"
    Invoke-OrbitTest 'Local' 'Orbit.exe' @('--test','--offline') 'OK   Local suite complete' 150
    Invoke-OrbitTest 'Demo' 'Orbit.exe' @('--demo','--check-demo') '' 45
    Invoke-OrbitTest 'QuickDemo' 'Orbit-Quick.exe' @('--demo','--check-demo') '' 45
    if ($FullTest) {
        Invoke-OrbitTest 'GpoLab' 'Orbit.exe' @('--test','--offline','--gpo-lab') 'OK   GPO lab complete' 240
        Invoke-OrbitTest 'WebView' 'Orbit.exe' @('--test','--offline','--web-lab') 'Web lab complete' 240
        Invoke-OrbitTest 'Timing' 'Orbit.exe' @('--test','--offline','--timing') 'Timing complete*' 120
    }
}
Write-Host "Built Orbit in $output"
