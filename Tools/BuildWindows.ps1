param([Parameter(Mandatory = $true)][string]$UnityEditor)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$editor = (Resolve-Path -LiteralPath $UnityEditor).Path
$log = Join-Path $project 'Logs/OutpostWindowsBuild.log'
$arguments = @('-batchmode', '-quit', '-projectPath', ('"' + $project + '"'), '-buildTarget', 'Win64', '-executeMethod', 'OutpostWindowsBuild.Run', '-logFile', ('"' + $log + '"'))
$build = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($build.ExitCode -ne 0) {
    throw "Unity build failed. Review $log. When the project is open, use the ARPG build menu in Unity."
}
Get-Item -LiteralPath (Join-Path $project 'Builds/Outpost-Windows.zip')
