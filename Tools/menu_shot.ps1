# One screenshot of the settings menu from the release player, without taking focus.
param([string]$Out = "Docs\images\menu_player.png"); $root = Split-Path $PSScriptRoot -Parent; . (Join-Path $PSScriptRoot "quiet.ps1")
$p = Start-Quiet (Join-Path $root "Builds\Windows\Poolrooms.exe") "-logFile `"$root\TestResults\menu_player.log`" -screen-fullscreen 0 -screen-width 2560 -screen-height 1440 -poolsMenuShot `"$root\$Out`"" 2560 1440
$t = Get-Date; while (-not $p.HasExited -and ((Get-Date) - $t).TotalSeconds -lt 40) { Invoke-QuietPump; Start-Sleep -Milliseconds 100 }; if (-not $p.HasExited) { $p.Kill(); "TIMEOUT" }; "exit $($p.ExitCode)"
