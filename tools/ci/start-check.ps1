# S1 (run 606): start the real Windows program and let it check itself (src/Hardwood.Desktop/SelfCheck.cs): a new career,
# every page, the first game, a save and a load. Used by ci.yml on every PR and by release.yml before a release.
# Fails (exit 1) when the program can't start, crashes, hangs or reports a failed step.
param(
    [Parameter(Mandatory)] [string] $Program,
    [Parameter(Mandatory)] [string] $Out,
    [int] $Minutes = 10
)
$ErrorActionPreference = 'Stop'
$Program = (Resolve-Path $Program).Path
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }

$run = Start-Process -FilePath $Program -ArgumentList @('--self-check', "`"$Out`"") -PassThru
$null = $run.Handle   # without this, ExitCode is empty once the program has ended
$ended = $run.WaitForExit($Minutes * 60 * 1000)
if (-not $ended) { $run.Kill($true) }

$report = Join-Path $Out 'self-check.txt'
$passed = $false
if (Test-Path $report) {
    Get-Content $report | Write-Host
    $passed = [bool](Select-String -Path $report -Pattern ' PASSED$' -Quiet)
}
if (-not $ended) { Write-Host "::error::The game was still running after $Minutes minutes and was stopped."; exit 1 }
if ($run.ExitCode -ne 0 -or -not $passed) {
    Write-Host "::error::The game's own check failed (exit code $($run.ExitCode)). The start-check artifact has its report and pictures."
    exit 1
}
Write-Host "The program starts, plays, saves and loads."
exit 0
