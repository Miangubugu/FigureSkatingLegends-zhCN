#requires -Version 5.1
[CmdletBinding()]
param([string]$GameDir = 'D:\Program Files\Steam\steamapps\common\Figure Skating Legends')

. (Join-Path $PSScriptRoot 'PackageTools.ps1')
$root = Get-GameRoot $GameDir
$mutex = Get-GameLock $root
try {
    Restore-PendingUpdates $root
    $state = Read-InstallState $root
    if ($null -eq $state) { Write-Host '没有本包的安装记录。 / No mod installation record found.'; return }
    $keepLoader = $false
    foreach ($entry in $state.files) {
        if ($entry.path -notin @('winhttp.dll','doorstop_config.ini')) { continue }
        $path = Get-SafePath $root $entry.path
        if ([IO.File]::Exists($path) -and $entry.sha256 -ne (Get-Sha $path)) { $keepLoader = $true }
    }
    foreach ($entry in $state.files) {
        if ($keepLoader -and -not (Test-ModPath $entry.path)) { continue }
        Remove-RecordedFile $root $entry
    }
    Remove-EmptyRecordedDirs $root $state.dirs
    [IO.File]::Delete((Get-StatePath $root))
    if ($keepLoader) { Write-Host '已保留修改过的加载器。 / Preserved the modified Doorstop loader.' }
    Write-Host '卸载完成，已保留日志、设置和存档。 / Mod uninstalled. Logs, preferences and saves are preserved.'
} finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
