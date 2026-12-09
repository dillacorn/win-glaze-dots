param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedRevision,
    [Parameter(Mandatory=$true)][string]$ExpectedOrigin,
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExpectedBranch,
    [switch]$CI,
    [switch]$InstallForReview,
    [switch]$TestInteractiveConsole
)
$ErrorActionPreference = 'Stop'
$sourceTestToken = [Environment]::GetEnvironmentVariable('WGDOT_SOURCE_TEST_TOKEN','Process')
Remove-Item Env:\WGDOT_SOURCE_TEST_TOKEN -ErrorAction SilentlyContinue
Set-StrictMode -Version 2.0
$repo = Split-Path -Parent $PSScriptRoot
$origin = $null
if (-not [Uri]::TryCreate($ExpectedOrigin, [UriKind]::Absolute, [ref]$origin) -or $origin.Scheme -cne 'https' -or $origin.UserInfo -or $origin.AbsolutePath -cne '/' -or $origin.Query -or $origin.Fragment) { throw 'ExpectedOrigin must be a trusted HTTPS origin.' }
if ($null -eq $origin) { throw 'ExpectedOrigin URI was not resolved.' }
$ExpectedOrigin = $origin.GetLeftPart([UriPartial]::Authority)
Write-Host 'Verified HTTPS origin parameter.'
$expectedRemote = "$ExpectedOrigin/dillacorn/win-glaze-dots.git"
if ($CI -and ($InstallForReview -or $TestInteractiveConsole -or [string]::IsNullOrWhiteSpace($sourceTestToken))) { throw 'CI requires a scoped source token and forbids live installation or interactive tests.' }
if ($CI) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'CI must be non-elevated.' }
}
$git = Get-Command git.exe -ErrorAction Stop
$head = @(& $git.Source -C $repo rev-parse HEAD)
if ($LASTEXITCODE -ne 0 -or $head.Count -ne 1 -or $head[0] -cne $ExpectedRevision) { throw 'Checkout revision mismatch.' }
Write-Host 'Verified exact checkout revision.'
# A detached HEAD produces no output from branch --show-current.
# Capture native output as an array rather than calling methods on null.
$branch = @(& $git.Source -C $repo branch --show-current)
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect checkout branch.' }
if ($branch.Count -eq 0) {
    if (-not $CI) { throw 'Detached checkout allowed only for isolated CI.' }
} elseif ($branch.Count -ne 1 -or $branch[0] -cne $ExpectedBranch) {
    throw 'Unexpected checkout branch.'
}
Write-Host 'Verified checkout branch or CI detached HEAD.'
$remote = @(& $git.Source -C $repo remote get-url origin)
if ($LASTEXITCODE -ne 0 -or $remote.Count -ne 1 -or $remote[0] -cne $expectedRemote) { throw 'Unexpected repository origin.' }
Write-Host 'Verified expected repository origin.'
$changes = @(& $git.Source -C $repo status --porcelain)
if ($LASTEXITCODE -ne 0 -or $changes.Count -ne 0) { throw 'The private checkout must be clean.' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) { throw 'Windows .NET Framework compiler not found.' }
$root = Join-Path ([IO.Path]::GetTempPath()) ('wgdot-ai-review-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $root)
$variables = @('WGDOT_TEST_ROOT','WGDOT_SKIP_RUNTIME_REFRESH','WGDOT_SOURCE_ROOT','WGDOT_SOURCE_REF','WGDOT_SOURCE_REVISION','WGDOT_SOURCE_EXPLICIT','WGDOT_LOCAL_CHECKOUT_ONLY')
$saved = @{}
foreach ($name in $variables) { $saved[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
function Require-LastExit([string]$stage) { if ($LASTEXITCODE -ne 0) { throw "$stage failed with exit code $LASTEXITCODE." } }
try {
    $env:WGDOT_TEST_ROOT = Join-Path $root 'isolated'
    Remove-Item Env:\WGDOT_SKIP_RUNTIME_REFRESH -ErrorAction SilentlyContinue
    $exe = Join-Path $root 'wgdot.exe'
    $source = Join-Path $repo 'wgdot\wgdot-native.cs'
    Write-Host "Compiling exact private revision $ExpectedRevision"
    & $csc /nologo /optimize+ /target:exe "/out:$exe" /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Xml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $source
    Require-LastExit 'Native compilation'
    & $exe self-test
    Require-LastExit 'Native self-test'
    & $exe maintenance-self-test
    Require-LastExit 'Isolated native maintenance self-test'
    if (-not [string]::IsNullOrWhiteSpace($sourceTestToken)) {
        $previousTestRoot = $env:WGDOT_TEST_ROOT
        $transportRoot = Join-Path $env:LOCALAPPDATA ('wgs-' + [guid]::NewGuid().ToString('N').Substring(0,12))
        if (Test-Path -LiteralPath $transportRoot) { throw 'Transport fixture already exists.' }
        try {
            $env:WGDOT_TEST_ROOT = $transportRoot
            $env:WGDOT_SOURCE_TEST_TOKEN = $sourceTestToken
            & $exe private-source-self-test --origin $ExpectedOrigin --branch $ExpectedBranch --revision $ExpectedRevision
            Require-LastExit 'Authenticated private source self-test'
        } finally {
            Remove-Item Env:\WGDOT_SOURCE_TEST_TOKEN -ErrorAction SilentlyContinue
            $sourceTestToken = $null
            $env:WGDOT_TEST_ROOT = $previousTestRoot
            if ($CI) {
                if (Test-Path -LiteralPath $transportRoot) { Remove-Item -LiteralPath $transportRoot -Recurse -Force -ErrorAction Stop }
            } else { Write-Host "Private source transport evidence retained at: $transportRoot" }
        }
    } else {
        Write-Host 'NOT RUN: authenticated private source transport test (CI credential unavailable).'
    }
    $ps51 = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
    foreach ($file in @('test-wgdot.ps1','test-yasb-parity.ps1','test-desktop-contracts.ps1')) {
        Write-Host "Running $file"
        & $ps51 -NoProfile -File (Join-Path $PSScriptRoot $file)
        Require-LastExit $file
    }
    $menuHarness = Join-Path $root 'ai-menu-console-test.exe'
    & $csc /nologo /target:exe "/out:$menuHarness" (Join-Path $PSScriptRoot 'ai-menu-console-test.cs')
    Require-LastExit 'Native console test harness compilation'
    Write-Host 'PASS: native compilation and automated regression checks, including console harness compilation.'
    if ($TestInteractiveConsole) {
        $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
        $principal = New-Object Security.Principal.WindowsPrincipal($identity)
        if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -or -not [Environment]::UserInteractive) {
            throw 'Interactive console testing requires a non-elevated Windows desktop session.'
        }
        $menuLog = Join-Path $root 'ai-menu-console-test.log'
        & $menuHarness $exe $menuLog (Join-Path $root 'menu-fixture')
        $menuCode = $LASTEXITCODE
        if (Test-Path -LiteralPath $menuLog) { Get-Content -LiteralPath $menuLog }
        if ($menuCode -ne 0) { throw "Native AI menu console test failed with exit code $menuCode." }
        Write-Host 'PASS: real console menu smoke test.'
    } else {
        Write-Host 'NOT RUN: interactive console smoke test; use -TestInteractiveConsole in a non-elevated desktop session.'
    }
    Write-Host 'NOT RUN: graphical desktop hotkeys and live AI package/inference tests.'
    if ($InstallForReview) {
        if ($saved['WGDOT_TEST_ROOT']) { throw 'Unset the existing WGDOT_TEST_ROOT before a real test install.' }
        $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
        $principal = New-Object Security.Principal.WindowsPrincipal($identity)
        if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run the review installation unelevated.' }
        if ((Read-Host 'Replace WGDot runtime on this approved disposable Windows account? Type INSTALL') -cne 'INSTALL') { return }
        Remove-Item Env:\WGDOT_TEST_ROOT -ErrorAction SilentlyContinue
        $env:WGDOT_SOURCE_ROOT = $repo
        $env:WGDOT_SOURCE_REF = $expectedBranch
        $env:WGDOT_SOURCE_REVISION = $ExpectedRevision
        $env:WGDOT_SOURCE_EXPLICIT = '1'
        $env:WGDOT_LOCAL_CHECKOUT_ONLY = '1'
        & $exe install
        Require-LastExit 'Private runtime installation'
        $installed = Join-Path $env:LOCALAPPDATA 'wgdot\bin\wgdot.exe'
        $statePath = Join-Path $env:LOCALAPPDATA 'wgdot\state\native-bootstrap.json'
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        if ($state.sourceRevision -ne $ExpectedRevision -or $state.sourceRef -ne $expectedBranch -or -not $state.localCheckoutOnly) {
            throw 'Installed local source pin did not verify.'
        }
        if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $exe).Hash) { throw 'Installed runtime hash mismatch.' }
        & $installed status
        Require-LastExit 'Installed runtime status'
        Write-Host 'PASS: verified local candidate installed. No AI packages or managed dots were installed.'
    }
}
finally {
    foreach ($name in $variables) { [Environment]::SetEnvironmentVariable($name,$saved[$name],'Process') }
    if ($CI) {
        if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction Stop }
    } else { Write-Host "Validation binaries and diagnostic state retained at: $root" }
}
