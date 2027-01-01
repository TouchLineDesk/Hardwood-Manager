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
if (Test-Path $Out) {
    # Only an earlier check's folder is cleared: any other could hold somebody's careers.
    if ((Get-ChildItem $Out -Force) -and -not (Test-Path (Join-Path $Out 'self-check.txt'))) { throw "$Out isn't empty and isn't an earlier check's folder." }
    Remove-Item $Out -Recurse -Force
}

$run = Start-Process -FilePath $Program -ArgumentList @('--self-check', "`"$Out`"") -PassThru
$null = $run.Handle   # without this, ExitCode is empty once the program has ended
$ended = $run.WaitForExit(20 * 1000)
if (-not $ended) {
    # What the screen really shows, to look at. It never fails the check.
    try {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $area = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $shot = [System.Drawing.Bitmap]::new($area.Width, $area.Height)
        [System.Drawing.Graphics]::FromImage($shot).CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
        $shot.Save((Join-Path $Out 'screen.png'))
    } catch { Write-Host "(no picture of the screen: $_)" }
    $ended = $run.WaitForExit($Minutes * 60 * 1000)
}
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
