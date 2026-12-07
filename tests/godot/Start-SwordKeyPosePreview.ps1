[CmdletBinding()]
param(
    [string]$GodotPath = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe',
    [switch]$Validate,
    [switch]$Capture,
    [switch]$CaptureAnimation
)
$ErrorActionPreference = 'Stop'
if (@(@($Validate.IsPresent,$Capture.IsPresent,$CaptureAnimation.IsPresent) | Where-Object { $_ }).Count -gt 1) { throw 'Choose one validation/capture mode.' }
$repoPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) { throw 'Godot executable not found.' }
& dotnet build (Join-Path $repoPath 'Ashenfall.csproj') --no-restore --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Preview build failed.' }
$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName = $GodotPath
$startInfo.WorkingDirectory = $repoPath
$startInfo.UseShellExecute = $false
# Remove configuration from the child only. Never read project credentials or print environment values.
foreach ($name in @($startInfo.EnvironmentVariables.Keys)) {
    if ([string]$name -like 'ASHENFALL_*') { $startInfo.EnvironmentVariables.Remove([string]$name) }
}
$mode = if ($Validate) { ' --headless' } else { ' --rendering-driver vulkan' }
$extra = if ($Validate) { ' -- --validate' } elseif ($CaptureAnimation) { ' -- --capture-animation' } elseif ($Capture) { ' -- --capture' } else { '' }
$startInfo.Arguments = '--path "' + $repoPath + '"' + $mode + ' res://tests/godot/SwordKeyPosePreview.tscn' + $extra
if ($Validate) { $startInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden; $startInfo.CreateNoWindow = $true }
$child = [Diagnostics.Process]::Start($startInfo)
try { $child.WaitForExit(); if ($child.ExitCode -ne 0) { throw 'Key-pose preview failed; inspect its diagnostic output.' } }
finally { $child.Dispose() }
