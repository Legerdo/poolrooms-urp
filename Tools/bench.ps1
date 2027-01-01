<#  One measured run of the release player on the fixed route.
    powershell -ExecutionPolicy Bypass -File Tools\bench.ps1 -Out Bench\run1 -Seconds 300
    -NoSampling leaves out the external sampling below, to see whether the measuring itself costs frame rate.
    Samples the player's own dedicated GPU memory (Windows counter "GPU Process Memory", bytes, per process) and RAM once per second. #>
param([Parameter(Mandatory)][string]$Out, [int]$Seconds = 300, [int]$Warmup = 30, [string]$Reflection = "planar", [int]$Fps = 0, [string]$Exe = "Builds\Windows\Poolrooms.exe", [int]$Width = 2560, [int]$Height = 1440, [int]$LimitMinutes = 15, [string]$Extra = "", [switch]$NoSampling)
$ErrorActionPreference = "Stop"; $root = Split-Path $PSScriptRoot -Parent; $exePath = Join-Path $root $Exe; $dir = Join-Path $root $Out; New-Item -ItemType Directory -Force $dir | Out-Null
Get-ChildItem $dir -File | Where-Object { $_.Name -in "launch.txt","measuring.txt","summary.json","frames.csv","route.txt","memory.csv","player.log","gpu.csv","run.txt" } | Remove-Item
. (Join-Path $PSScriptRoot "quiet.ps1")
$log = Join-Path $dir "player.log"
$a = "-logFile `"$log`" -screen-fullscreen 0 -screen-width $Width -screen-height $Height -poolsBench `"$dir`" -poolsSeconds $Seconds -poolsWarmup $Warmup -poolsReflection $Reflection -poolsFps $Fps $Extra"
$start = Get-Date; $p = Start-Quiet $exePath $a $Width $Height; $id = $p.Id
if (-not $NoSampling) { $smi = Start-Process nvidia-smi -ArgumentList "--query-gpu=timestamp,utilization.gpu,clocks.sm,power.draw,temperature.gpu,memory.used","--format=csv","-l","1" -RedirectStandardOutput (Join-Path $dir "gpu.csv") -WindowStyle Hidden -PassThru }
$rows = New-Object System.Collections.Generic.List[string]; $rows.Add("seconds,measuring,dedicatedBytes,sharedBytes,workingSetBytes,privateBytes"); $stolen = 0
try {
  while (-not $p.HasExited) {
    Invoke-QuietPump; $d = 0; $s = 0; if ($NoSampling) { if (((Get-Date) - $start).TotalMinutes -gt $LimitMinutes) { $p.Kill(); "TIMEOUT" | Write-Output; break }; Start-Sleep -Milliseconds 200; continue }
    try { foreach ($c in (Get-Counter "\GPU Process Memory(pid_$($id)_*)\Dedicated Usage","\GPU Process Memory(pid_$($id)_*)\Shared Usage" -ErrorAction Stop).CounterSamples) { if ($c.Path -like "*dedicated usage") { $d += $c.CookedValue } else { $s += $c.CookedValue } } } catch { }
    $p.Refresh(); if ($p.HasExited) { break }
    if ([QuietHost]::ForegroundPid() -eq $id) { $stolen++ }
    $rows.Add(("{0:0.0},{1},{2},{3},{4},{5}" -f ((Get-Date) - $start).TotalSeconds, [int](Test-Path (Join-Path $dir "measuring.txt")), $d, $s, $p.WorkingSet64, $p.PrivateMemorySize64))
    if (((Get-Date) - $start).TotalMinutes -gt $LimitMinutes) { $p.Kill(); "TIMEOUT: stopped the player started by this script" | Write-Output; break }
    Start-Sleep -Milliseconds 300
  }
} finally { if ($smi -and -not $smi.HasExited) { $smi.Kill() }; [IO.File]::WriteAllLines((Join-Path $dir "memory.csv"), $rows) }
$p.WaitForExit(); "exit $($p.ExitCode), player in foreground in $stolen of $($rows.Count - 1) samples, args: $a" | Tee-Object (Join-Path $dir "run.txt")
exit $p.ExitCode
