<#  Records one lap of the fixed route from the release player: video at 60 fps and the mixed sound (not a performance run).
    powershell -ExecutionPolicy Bypass -File Tools\record.ps1 -Out Captures\Video\planar -Reflection planar #>
param([Parameter(Mandatory)][string]$Out, [string]$Reflection = "planar", [string]$Exe = "Builds\Windows\Poolrooms.exe", [int]$Width = 2560, [int]$Height = 1440, [int]$LimitMinutes = 12, [string]$Extra = "")
$ErrorActionPreference = "Stop"; $root = Split-Path $PSScriptRoot -Parent; $exePath = Join-Path $root $Exe; $dir = Join-Path $root $Out; New-Item -ItemType Directory -Force $dir | Out-Null
. (Join-Path $PSScriptRoot "quiet.ps1"); $ffmpeg = (Get-Command ffmpeg).Source
$p = Start-Quiet $exePath "-logFile `"$dir\player.log`" -screen-fullscreen 0 -screen-width $Width -screen-height $Height -poolsRoute -poolsRecord `"$dir`" -poolsFfmpeg `"$ffmpeg`" -poolsReflection $Reflection -poolsFps 0 $Extra" $Width $Height
$id = $p.Id; $start = Get-Date; $stolen = 0
while (-not $p.HasExited) { Invoke-QuietPump; if ([QuietHost]::ForegroundPid() -eq $id) { $stolen++ }; if (((Get-Date) - $start).TotalMinutes -gt $LimitMinutes) { $p.Kill(); "TIMEOUT"; break }; Start-Sleep -Milliseconds 100 }
$p.WaitForExit(); if ($p.ExitCode -ne 0) { "RECORDING FAILED, see $dir\player.log" }; "exit $($p.ExitCode) after $([int]((Get-Date) - $start).TotalSeconds) s, player in foreground in $stolen samples (0.1 s)"
if (Test-Path "$dir\audio.f32") {
  $a = (Get-Content "$dir\audio.txt").Split(" "); & $ffmpeg -y -loglevel error -f f32le -ar $a[0] -ac $a[1] -i "$dir\audio.f32" -i "$dir\video.mp4" -map 1:v -map 0:a -c:v copy -c:a aac -b:a 192k "$dir\route.mp4"
  if ($LASTEXITCODE -eq 0) { Remove-Item "$dir\audio.f32", "$dir\video.mp4" }   # both are contained in route.mp4
}
exit $p.ExitCode
