# Builds Deadeye.exe with the Unity editor pinned in ProjectSettings/ProjectVersion.txt and zips the player.
$root = (Get-Location).Path
$versionLine = Get-Content ProjectSettings/ProjectVersion.txt | Select-String '^m_EditorVersion: ' | Select-Object -First 1
$version = ($versionLine.Line -split ' ', 2)[1].Trim()
$editor = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
if (!(Test-Path -LiteralPath $editor)) { throw "Install Unity $version with Windows Build Support in Unity Hub." }
$build = Join-Path $root 'Build'
$player = Join-Path $build 'Windows'
$log = Join-Path $build 'Windows-export.log'
New-Item -ItemType Directory -Force -Path $player | Out-Null
Write-Host 'Building Deadeye. The first import can take several minutes. Close the project in the Unity editor first.'
$arguments = '-batchmode -buildTarget Win64 -projectPath "{0}" -executeMethod Deadeye.EditorTools.BuildTool.Batch -logFile "{1}" -quit' -f $root,$log
$process = Start-Process -FilePath $editor -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { Get-Content -LiteralPath $log -Tail 25; throw "Unity could not finish the build. See $log" }
foreach ($required in 'Deadeye.exe','Deadeye_Data','UnityPlayer.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $player $required))) { throw "Missing player component: $required" }
}
$zip = Join-Path $build 'Deadeye-Windows.zip'
$payload = Get-ChildItem -LiteralPath $player | Where-Object { $_.Name -notmatch 'DoNotShip|BackUpThisFolder' }
Compress-Archive -LiteralPath $payload.FullName -DestinationPath $zip -Force
Write-Host "Game: $player\Deadeye.exe"
Write-Host "Share: $zip  (extract everything, then double-click Deadeye.exe)"
