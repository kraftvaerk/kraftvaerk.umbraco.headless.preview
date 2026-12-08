<#
.SYNOPSIS
  Build, test, pack and verify Kraftvaerk.Umbraco.Headless.Preview against Umbraco 17, 18 and 19.

.DESCRIPTION
  ./build.ps1 build                               dotnet build -c Release (package, tests, sites)
  ./build.ps1 test                                unit tests: net10.0 @ 17.8.3, net10.0 @ 18.3.3, net11.0 @ 19.0.0-rc4
  ./build.ps1 pack                                pack to artifacts/nupkg and validate the nupkg
  ./build.ps1 run -Umbraco 17|18|19 [-Package]    run a site (+ the example frontend) in the foreground
  ./build.ps1 e2e [-Umbraco 17,18,19] [-Package]  per version: start site + frontend, run Playwright, stop.
                                                  Defaults to the packed nupkg; -Package:$false uses src/.
  ./build.ps1 verify                              build -> test -> pack -> e2e (nupkg) on 17, 18, 19.
                                                  Writes artifacts/verify-summary.md; exit 0 only if all pass.
  ./build.ps1 clean-sites                         delete the site databases (sites/v*/umbraco/Data)

  Works on Windows PowerShell 5.1 and PowerShell 7. Requires the .NET 11 SDK (global.json) and Node/npm
  on PATH for the example frontend and Playwright.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('build', 'test', 'pack', 'run', 'e2e', 'verify', 'clean-sites')]
    [string] $Command = 'build',

    [ValidateSet('17', '18', '19')]
    [string[]] $Umbraco = @('17', '18', '19'),

    [switch] $Package,

    [string] $Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Root = $PSScriptRoot
$PackageId = 'Kraftvaerk.Umbraco.Headless.Preview'
$AssemblyName = 'kraftvaerk.umbraco.headless.preview.Backend'
$SrcProject = Join-Path $Root "src/$PackageId/$PackageId.csproj"
$TestProject = Join-Path $Root "tests/$PackageId.Tests/$PackageId.Tests.csproj"
$Solution = Join-Path $Root "$PackageId.slnx"
$Artifacts = Join-Path $Root 'artifacts'
$NupkgDir = Join-Path $Artifacts 'nupkg'
$LogDir = Join-Path $Artifacts 'logs'
$E2EDir = Join-Path $Root 'tests/e2e'
$FrontendDir = Join-Path $Root 'example-frontend'

# Umbraco version matrix: site folder, TFM, Umbraco.Cms version and the repo's fixed ports (443xx block).
$Matrix = [ordered]@{
    '17' = @{ Tfm = 'net10.0'; Cms = '17.8.3';     Https = 44317; Http = 54317; Frontend = 3317 }
    '18' = @{ Tfm = 'net10.0'; Cms = '18.3.3';     Https = 44318; Http = 54318; Frontend = 3318 }
    '19' = @{ Tfm = 'net11.0'; Cms = '19.0.0-rc4'; Https = 44319; Http = 54319; Frontend = 3319 }
}
$ExpectedDependencies = [ordered]@{
    'net10.0' = '[17.5.0, 19.0.0)'
    'net11.0' = '[19.0.0-rc4, 20.0.0)'
}
$HomeKey = '3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01'   # seeded by sites/uSync
$DeliveryApiKey = 'local-preview-api-key'

# ---------------------------------------------------------------------------------------------------------
# helpers
# ---------------------------------------------------------------------------------------------------------

function Write-Step([string] $Message) { Write-Host "`n==> $Message" -ForegroundColor Cyan }

function Invoke-Native {
    param([Parameter(Mandatory)] [string] $FilePath, [string[]] $Arguments = @(), [string] $WorkingDirectory = $Root)
    Write-Host "> $FilePath $($Arguments -join ' ')" -ForegroundColor DarkGray
    Push-Location $WorkingDirectory
    # Windows PowerShell turns native stderr lines into (terminating, under 'Stop') error records;
    # only the exit code decides success, so print stderr as plain text.
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $FilePath @Arguments 2>&1 | ForEach-Object { "$_" } | Out-Host
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previousPreference
        Pop-Location
    }
    if ($exitCode -ne 0) { throw "'$FilePath $($Arguments -join ' ')' failed with exit code $exitCode" }
}

function Get-PackageVersion {
    [xml] $props = Get-Content (Join-Path $Root 'Directory.Build.props') -Raw
    $group = $props.Project.PropertyGroup | Where-Object { $_.SelectSingleNode('VersionPrefix') } | Select-Object -First 1
    $version = $group.VersionPrefix
    if ($group.SelectSingleNode('VersionSuffix') -and $group.VersionSuffix) { $version = "$version-$($group.VersionSuffix)" }
    return $version
}

function Assert-Npm {
    if (-not (Get-Command npm -ErrorAction SilentlyContinue) -or -not (Get-Command node -ErrorAction SilentlyContinue)) {
        throw 'node/npm not found on PATH. Install Node.js 20+ (or activate it via fnm/nvm) to run the example frontend and Playwright.'
    }
}

function Initialize-NodeProject([string] $Directory) {
    Assert-Npm
    if (-not (Test-Path (Join-Path $Directory 'node_modules'))) {
        Invoke-Native npm @('ci', '--no-audit', '--no-fund') $Directory
    }
}

function Get-NuGetGlobalPackagesFolder {
    $line = (& dotnet nuget locals global-packages --list) | Select-Object -First 1
    return ($line -replace '^global-packages:\s*', '').Trim()
}

function Get-SitePaths([string] $Version) {
    $config = $Matrix[$Version]
    $dir = Join-Path $Root "sites/v$Version"
    $binRoot = if ($script:UsePackage) { 'bin/package' } else { 'bin' }
    return @{
        Dir     = $dir
        Project = Join-Path $dir "PreviewSite.V$Version.csproj"
        Dll     = Join-Path $dir "$binRoot/$Configuration/$($config.Tfm)/PreviewSite.V$Version.dll"
    }
}

function Get-SiteBuildArgs {
    if ($script:UsePackage) { return @("-p:UseLocalPackage=true", "-p:LocalPackageVersion=$(Get-PackageVersion)") }
    return @()
}

function Build-Site([string] $Version) {
    $paths = Get-SitePaths $Version
    $extra = Get-SiteBuildArgs
    if ($script:UsePackage) {
        $nupkg = Join-Path $NupkgDir "$PackageId.$(Get-PackageVersion).nupkg"
        if (-not (Test-Path $nupkg)) { throw "Package not found: $nupkg. Run './build.ps1 pack' first." }
        # The version number is reused between packs, so drop any copy NuGet cached from an earlier pack.
        $cached = Join-Path (Get-NuGetGlobalPackagesFolder) "$($PackageId.ToLowerInvariant())/$((Get-PackageVersion).ToLowerInvariant())"
        if (Test-Path $cached) { Remove-Item $cached -Recurse -Force }
        Invoke-Native dotnet (@('restore', $paths.Project, '--force') + $extra)
        Invoke-Native dotnet (@('build', $paths.Project, '-c', $Configuration, '--no-restore') + $extra)
    }
    else {
        Invoke-Native dotnet (@('build', $paths.Project, '-c', $Configuration) + $extra)
    }
}

function Test-PortInUse([int] $Port) {
    $listener = $null
    try {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
        $listener.Start()
        return $false
    }
    catch { return $true }
    finally { if ($listener) { $listener.Stop() } }
}

function Wait-Http {
    param([string] $Url, [hashtable] $Headers = @{}, [int] $TimeoutSeconds, [System.Diagnostics.Process] $Process, [string] $Name)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($Process -and $Process.HasExited) { throw "$Name exited with code $($Process.ExitCode) before it became ready." }
        try {
            $response = Invoke-WebRequest -Uri $Url -Headers $Headers -UseBasicParsing -TimeoutSec 10
            if ($response.StatusCode -eq 200) { return }
        }
        catch { }
        Start-Sleep -Seconds 2
    }
    throw "$Name did not respond with 200 at $Url within $TimeoutSeconds s."
}

function Start-Logged {
    param([string] $FilePath, [string[]] $Arguments, [string] $WorkingDirectory, [hashtable] $Environment, [string] $LogName)
    New-Item -ItemType Directory -Force $LogDir | Out-Null
    $saved = @{}
    foreach ($key in $Environment.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $Environment[$key], 'Process')
    }
    try {
        return Start-Process -FilePath $FilePath -ArgumentList $Arguments -WorkingDirectory $WorkingDirectory -PassThru -NoNewWindow `
            -RedirectStandardOutput (Join-Path $LogDir "$LogName.out.log") -RedirectStandardError (Join-Path $LogDir "$LogName.err.log")
    }
    finally {
        foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key], 'Process') }
    }
}

function Stop-Tree([System.Diagnostics.Process] $Process) {
    if ($Process -and -not $Process.HasExited) {
        # Only ever the processes this script started (and their children), never by name.
        if ($PSVersionTable.PSEdition -eq 'Desktop' -or $IsWindows) { & taskkill.exe /PID $Process.Id /T /F 2>&1 | Out-Null }
        else { $Process.Kill($true) }
        try { $Process.WaitForExit(15000) | Out-Null } catch { }
    }
}

function Start-Site([string] $Version) {
    $config = $Matrix[$Version]
    $paths = Get-SitePaths $Version
    foreach ($port in @($config.Https, $config.Http)) {
        if (Test-PortInUse $port) { throw "Port $port is already in use; stop whatever runs Umbraco $Version on it first." }
    }
    Write-Step "Starting Umbraco $Version site on https://localhost:$($config.Https)"
    $process = Start-Logged -FilePath 'dotnet' -Arguments @("`"$($paths.Dll)`"") -WorkingDirectory $paths.Dir -LogName "site-v$Version" -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        ASPNETCORE_URLS        = "https://localhost:$($config.Https);http://localhost:$($config.Http)"
    }
    # Ready = booted, installed and uSync-seeded (the seeded Home node is served by the Delivery API).
    Wait-Http -Url "http://localhost:$($config.Http)/umbraco/delivery/api/v2/content/item/$HomeKey" `
        -Headers @{ 'Api-Key' = $DeliveryApiKey } -TimeoutSeconds 300 -Process $process -Name "Umbraco $Version"
    return $process
}

function Start-Frontend([string] $Version) {
    $config = $Matrix[$Version]
    Initialize-NodeProject $FrontendDir
    if (Test-PortInUse $config.Frontend) { throw "Port $($config.Frontend) is already in use (example frontend for Umbraco $Version)." }
    Write-Step "Starting example frontend on http://localhost:$($config.Frontend)"
    $node = (Get-Command node).Source
    $process = Start-Logged -FilePath $node -Arguments @('node_modules/vite/bin/vite.js') -WorkingDirectory $FrontendDir -LogName "frontend-v$Version" -Environment @{
        VITE_UMBRACO_BASE_URL = "http://localhost:$($config.Http)"
        VITE_PORT             = "$($config.Frontend)"
    }
    Wait-Http -Url "http://localhost:$($config.Frontend)/preview" -TimeoutSeconds 60 -Process $process -Name 'Example frontend'
    return $process
}

function Get-TrxCounts([string] $Path) {
    [xml] $trx = Get-Content $Path -Raw
    $c = $trx.TestRun.ResultSummary.Counters
    return @{ Total = [int]$c.total; Passed = [int]$c.passed; Failed = [int]$c.failed + [int]$c.error; Skipped = [int]$c.notExecuted }
}

function Get-JUnitCounts([string] $Path) {
    [xml] $junit = Get-Content $Path -Raw
    $suites = $junit.testsuites
    $total = [int]$suites.tests; $failed = [int]$suites.failures + [int]$suites.errors; $skipped = [int]$suites.skipped
    return @{ Total = $total; Passed = $total - $failed - $skipped; Failed = $failed; Skipped = $skipped }
}

# ---------------------------------------------------------------------------------------------------------
# commands
# ---------------------------------------------------------------------------------------------------------

function Invoke-Build {
    Write-Step 'Build (Release, net10.0 + net11.0)'
    # No backoffice extension in this package, so there is no npm build step.
    Invoke-Native dotnet @('build', $Solution, '-c', $Configuration)
}

function Invoke-Test {
    $results = [ordered]@{}
    $resultsDir = Join-Path $Artifacts 'test-results'
    foreach ($version in $Matrix.Keys) {
        $config = $Matrix[$version]
        Write-Step "Unit tests: $($config.Tfm) @ Umbraco.Cms $($config.Cms)"
        $trx = "unit-v$version.trx"
        $trxPath = Join-Path $resultsDir $trx
        if (Test-Path $trxPath) { Remove-Item $trxPath -Force }
        $ok = $true
        try {
            Invoke-Native dotnet @('test', $TestProject, '-c', $Configuration, '-f', $config.Tfm, "-p:UmbracoCmsVersion=$($config.Cms)",
                '--logger', "trx;LogFileName=$trx", '--results-directory', $resultsDir)
        }
        catch { $ok = $false; Write-Warning $_ }
        $counts = if (Test-Path $trxPath) { Get-TrxCounts $trxPath } else { @{ Total = 0; Passed = 0; Failed = 0; Skipped = 0 } }
        $results[$version] = @{ Ok = ($ok -and $counts.Failed -eq 0 -and $counts.Total -gt 0); Counts = $counts; Label = "$($config.Tfm) @ $($config.Cms)" }
    }
    return $results
}

function Invoke-Pack {
    Write-Step "Pack $PackageId $(Get-PackageVersion)"
    New-Item -ItemType Directory -Force $NupkgDir | Out-Null
    Get-ChildItem $NupkgDir -Filter "$PackageId.*" -ErrorAction SilentlyContinue | Remove-Item -Force
    Invoke-Native dotnet @('pack', $SrcProject, '-c', $Configuration, '-o', $NupkgDir)
    return Test-Nupkg
}

function Test-Nupkg {
    $nupkg = Join-Path $NupkgDir "$PackageId.$(Get-PackageVersion).nupkg"
    $checks = New-Object System.Collections.Generic.List[object]
    function Add-Check([string] $Name, [bool] $Ok, [string] $Detail = '') { $checks.Add([pscustomobject]@{ Name = $Name; Ok = $Ok; Detail = $Detail }) }

    Add-Check 'nupkg exists' (Test-Path $nupkg) $nupkg
    if (Test-Path $nupkg) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkg)
        try {
            $entries = $zip.Entries | ForEach-Object { $_.FullName }
            foreach ($tfm in $ExpectedDependencies.Keys) {
                Add-Check "lib/$tfm/$AssemblyName.dll" ($entries -contains "lib/$tfm/$AssemblyName.dll")
            }
            Add-Check 'README.md' ($entries -contains 'README.md')
            Add-Check 'logo.png (icon)' ($entries -contains 'logo.png')
            # This package ships no backoffice client code; make sure nothing stray (e.g. App_Plugins of other packages) sneaks in.
            $stray = @($entries | Where-Object { $_ -match '^(staticwebassets|contentFiles|content)/' -or $_ -match 'App_Plugins' })
            Add-Check 'no static web assets / App_Plugins expected' ($stray.Count -eq 0) ($stray -join ', ')

            $nuspecEntry = $zip.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1
            $reader = New-Object System.IO.StreamReader($nuspecEntry.Open())
            [xml] $nuspec = $reader.ReadToEnd()
            $reader.Dispose()
            $ns = New-Object System.Xml.XmlNamespaceManager($nuspec.NameTable)
            $ns.AddNamespace('n', $nuspec.DocumentElement.NamespaceURI)
            Add-Check "version $(Get-PackageVersion)" ($nuspec.SelectSingleNode('//n:metadata/n:version', $ns).InnerText -eq (Get-PackageVersion))
            foreach ($tfm in $ExpectedDependencies.Keys) {
                $group = $nuspec.SelectNodes('//n:dependencies/n:group', $ns) | Where-Object { $_.targetFramework -match ($tfm -replace '\.', '\.') }
                $dep = if ($group) { $group.SelectSingleNode("n:dependency[@id='Umbraco.Cms']", $ns) } else { $null }
                $range = if ($dep) { $dep.version } else { '<missing>' }
                Add-Check "dependency group $tfm Umbraco.Cms $($ExpectedDependencies[$tfm])" ($range -eq $ExpectedDependencies[$tfm]) "found $range"
            }
        }
        finally { $zip.Dispose() }
    }

    foreach ($check in $checks) {
        $mark = if ($check.Ok) { 'OK  ' } else { 'FAIL' }
        $color = if ($check.Ok) { 'Green' } else { 'Red' }
        Write-Host "  [$mark] $($check.Name) $($check.Detail)" -ForegroundColor $color
    }
    return $checks
}

function Invoke-E2E([string[]] $Versions) {
    Assert-Npm
    Initialize-NodeProject $E2EDir
    Invoke-Native npx @('playwright', 'install', 'chromium') $E2EDir

    $results = [ordered]@{}
    foreach ($version in $Versions) {
        $config = $Matrix[$version]
        $mode = if ($script:UsePackage) { "nupkg $(Get-PackageVersion)" } else { 'ProjectReference' }
        Write-Step "E2E Umbraco $version ($($config.Cms), $mode)"
        $junit = Join-Path $Artifacts "e2e/junit-v$version.xml"
        if (Test-Path $junit) { Remove-Item $junit -Force }
        $site = $null; $frontend = $null; $ok = $false; $err = ''
        try {
            Build-Site $version
            $site = Start-Site $version
            $frontend = Start-Frontend $version
            $saved = @{ UMBRACO_URL = $env:UMBRACO_URL; FRONTEND_URL = $env:FRONTEND_URL; E2E_JUNIT_FILE = $env:E2E_JUNIT_FILE }
            $env:UMBRACO_URL = "https://localhost:$($config.Https)"
            $env:FRONTEND_URL = "http://localhost:$($config.Frontend)"
            $env:E2E_JUNIT_FILE = $junit
            try {
                Invoke-Native npx @('playwright', 'test', "--output=test-results/v$version") $E2EDir
                $ok = $true
            }
            finally {
                foreach ($k in $saved.Keys) { [Environment]::SetEnvironmentVariable($k, $saved[$k], 'Process') }
            }
        }
        catch { $err = "$_"; Write-Warning "Umbraco ${version}: $err" }
        finally {
            Stop-Tree $frontend
            Stop-Tree $site
        }
        $counts = if (Test-Path $junit) { Get-JUnitCounts $junit } else { @{ Total = 0; Passed = 0; Failed = 0; Skipped = 0 } }
        $results[$version] = @{ Ok = ($ok -and $counts.Failed -eq 0 -and $counts.Total -gt 0); Counts = $counts; Label = "Umbraco $($config.Cms) ($mode)"; Error = $err }
    }
    return $results
}

function Invoke-Run([string] $Version) {
    $config = $Matrix[$Version]
    $paths = Get-SitePaths $Version
    $frontend = $null
    if (Get-Command npm -ErrorAction SilentlyContinue) {
        try { $frontend = Start-Frontend $Version } catch { Write-Warning "Example frontend not started: $_" }
    }
    else { Write-Warning 'npm not found: the example frontend (preview iframe target) is not started.' }
    try {
        if ($script:UsePackage) { Build-Site $Version }
        Write-Step "Running Umbraco $Version on https://localhost:$($config.Https) (admin@example.com / 1234567890), Ctrl+C to stop"
        $runArgs = @('run', '--project', $paths.Project, '-c', $Configuration, '--launch-profile', 'Umbraco.Web.UI') + (Get-SiteBuildArgs)
        if ($script:UsePackage) { $runArgs += '--no-build' }
        Invoke-Native dotnet $runArgs $paths.Dir
    }
    finally { Stop-Tree $frontend }
}

function Invoke-CleanSites {
    foreach ($version in $Matrix.Keys) {
        $data = Join-Path $Root "sites/v$version/umbraco/Data"
        if (Test-Path $data) { Write-Host "Removing $data"; Remove-Item $data -Recurse -Force }
    }
}

function Write-VerifySummary($Unit, $Pack, $E2E, [string] $Failure) {
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("# Verify summary - $PackageId $(Get-PackageVersion)")
    $lines.Add('')
    $lines.Add("Generated $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') on $([Environment]::MachineName), SDK $(& dotnet --version)")
    $lines.Add('')
    if ($Failure) { $lines.Add("**Aborted:** $Failure"); $lines.Add('') }
    $lines.Add('| Umbraco | Unit tests | E2E (Playwright, packed nupkg) |')
    $lines.Add('|---------|------------|--------------------------------|')
    foreach ($version in $Matrix.Keys) {
        $u = if ($Unit -and $Unit.Contains($version)) { $r = $Unit[$version]; "$(if ($r.Ok) {'PASS'} else {'FAIL'}) $($r.Counts.Passed)/$($r.Counts.Total) ($($r.Label))" } else { 'not run' }
        $e = if ($E2E -and $E2E.Contains($version)) { $r = $E2E[$version]; "$(if ($r.Ok) {'PASS'} else {'FAIL'}) $($r.Counts.Passed)/$($r.Counts.Total) ($($r.Label))$(if ($r.Error) { " - $($r.Error)" })" } else { 'not run' }
        $lines.Add("| $version | $u | $e |")
    }
    $lines.Add('')
    $lines.Add('## Package')
    if ($Pack) { foreach ($c in $Pack) { $lines.Add("- [$(if ($c.Ok) {'x'} else {' '})] $($c.Name) $($c.Detail)") } } else { $lines.Add('not run') }
    New-Item -ItemType Directory -Force $Artifacts | Out-Null
    $path = Join-Path $Artifacts 'verify-summary.md'
    Set-Content -Path $path -Value $lines -Encoding UTF8
    Write-Host "`n$($lines -join [Environment]::NewLine)"
    Write-Host "`nSummary written to $path"
}

# ---------------------------------------------------------------------------------------------------------
# main
# ---------------------------------------------------------------------------------------------------------

# e2e/verify default to the packed nupkg; run defaults to the project reference.
$script:UsePackage = switch ($Command) {
    'e2e'    { if ($PSBoundParameters.ContainsKey('Package')) { [bool]$Package } else { $true } }
    'verify' { $true }
    default  { [bool]$Package }
}

switch ($Command) {
    'build' { Invoke-Build }
    'test' {
        $results = Invoke-Test
        $results.Keys | ForEach-Object { Write-Host ("Umbraco {0}: {1} {2}/{3}" -f $_, $(if ($results[$_].Ok) { 'PASS' } else { 'FAIL' }), $results[$_].Counts.Passed, $results[$_].Counts.Total) }
        if (@($results.Values | Where-Object { -not $_.Ok }).Count -gt 0) { exit 1 }
    }
    'pack' {
        $checks = Invoke-Pack
        if (@($checks | Where-Object { -not $_.Ok }).Count -gt 0) { exit 1 }
    }
    'run' {
        if ($Umbraco.Count -ne 1) { throw "'run' needs exactly one version, e.g. ./build.ps1 run -Umbraco 19" }
        Invoke-Run $Umbraco[0]
    }
    'e2e' {
        $results = Invoke-E2E $Umbraco
        $results.Keys | ForEach-Object { Write-Host ("Umbraco {0}: {1} {2}/{3}" -f $_, $(if ($results[$_].Ok) { 'PASS' } else { 'FAIL' }), $results[$_].Counts.Passed, $results[$_].Counts.Total) }
        if (@($results.Values | Where-Object { -not $_.Ok }).Count -gt 0) { exit 1 }
    }
    'verify' {
        $unit = $null; $pack = $null; $e2e = $null; $failure = $null
        try {
            Invoke-Build
            $unit = Invoke-Test
            $pack = Invoke-Pack
            if (@($pack | Where-Object { -not $_.Ok }).Count -gt 0) { throw 'nupkg validation failed' }
            $e2e = Invoke-E2E @($Matrix.Keys)
        }
        catch { $failure = "$_"; Write-Warning $failure }
        Write-VerifySummary $unit $pack $e2e $failure
        $allOk = (-not $failure) -and $unit -and $e2e `
            -and (@($unit.Values | Where-Object { -not $_.Ok }).Count -eq 0) `
            -and (@($e2e.Values | Where-Object { -not $_.Ok }).Count -eq 0)
        if (-not $allOk) { Write-Host "`nVERIFY FAILED" -ForegroundColor Red; exit 1 }
        Write-Host "`nVERIFY PASSED" -ForegroundColor Green
    }
    'clean-sites' { Invoke-CleanSites }
}
