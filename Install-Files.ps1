#requires -Version 5.1
[CmdletBinding()]
param([string]$GameDir = 'D:\Program Files\Steam\steamapps\common\Figure Skating Legends')

. (Join-Path $PSScriptRoot 'PackageTools.ps1')
$root = Get-GameRoot $GameDir
$mutex = Get-GameLock $root
try {
    $payload = Get-PackagePayload $PSScriptRoot
    $statePath = Get-StatePath $root
    $old = Read-InstallState $root
    if ($null -ne $old) {
        & (Join-Path $PSScriptRoot 'Install.ps1') -GameDir $root
        return
    }
    $reuseLoader = Test-ExistingLoader $root
    $files = [Collections.Generic.List[object]]::new()
    $dirs = @{}
    foreach ($source in @(Get-ChildItem -LiteralPath $payload -File -Recurse -Force | Sort-Object FullName)) {
        $relative = $source.FullName.Substring($payload.Length+1)
        if (-not (Test-AllowedFile $relative)) { throw "包内含有不属于此版本的文件 / Unexpected file in package: $relative" }
        [void](Get-SafePath $payload $relative)
        if ($reuseLoader -and -not (Test-ModPath $relative)) { continue }
        $destination = Get-SafePath $root $relative
        $digest = Get-Sha $source.FullName
        if ([IO.File]::Exists($destination)) {
            if ((Get-Sha $destination) -ne $digest) { throw "已有文件内容不同，已停止安装 / Existing file differs: $relative" }
            continue
        }
        if ([IO.Directory]::Exists($destination)) { throw "目标位置已有目录 / Existing directory in place of file: $relative" }
        $parent = [IO.Path]::GetDirectoryName($relative)
        while ($parent) {
            $dir = Get-SafePath $root $parent
            if ([IO.Directory]::Exists($dir)) { break }
            if ([IO.File]::Exists($dir)) { throw "无法创建目录，已有同名文件 / Existing file in place of directory: $parent" }
            $dirs[$parent] = $true
            $parent = [IO.Path]::GetDirectoryName($parent)
        }
        $files.Add([pscustomobject]@{path=$relative; sha256=$digest})
    }
    $dirList = @($dirs.Keys | Sort-Object -Property Length)
    $state = [ordered]@{format=1; product='FslVisual'; modVersion=$FslPackageVersion; appId='3357130'; status='installing'; files=$files.ToArray(); dirs=$dirList}
    $encoding = [Text.UTF8Encoding]::new($false)
    $created = [Collections.Generic.List[object]]::new()
    $madeDirs = [Collections.Generic.List[string]]::new()
    $tempState = Join-Path $root ('.fsl-visual-journal-'+[guid]::NewGuid().ToString('N')+'.tmp')
    $stateBackup = $tempState+'.bak'
    $stagedFile = $tempState+'.file'
    $ownsState = $false
    try {
        [IO.File]::WriteAllText($tempState, ($state | ConvertTo-Json -Depth 6), $encoding)
        [IO.File]::Move($tempState, $statePath)
        $ownsState = $true
        foreach ($relative in $dirList) {
            $path = Get-SafePath $root $relative
            if (-not [IO.Directory]::Exists($path)) { [void][IO.Directory]::CreateDirectory($path); $madeDirs.Add($relative) }
        }
        foreach ($entry in $files) {
            $source = Get-SafePath $payload $entry.path
            $destination = Get-SafePath $root $entry.path
            [IO.File]::Copy($source,$stagedFile,$false)
            if ((Get-Sha $stagedFile) -ne $entry.sha256) { throw "复制校验失败 / Copied file failed verification: $($entry.path)" }
            [IO.File]::Move($stagedFile,$destination)
            $created.Add($entry)
        }
        $state.status = 'installed'
        $state.dirs = $madeDirs.ToArray()
        [IO.File]::WriteAllText($tempState, ($state | ConvertTo-Json -Depth 6), $encoding)
        [IO.File]::Replace($tempState, $statePath, $stateBackup)
    } catch {
        foreach ($entry in $created) { Remove-RecordedFile $root $entry }
        Remove-EmptyRecordedDirs $root $madeDirs.ToArray()
        if ($ownsState) { [IO.File]::Delete($statePath) }
        throw
    } finally {
        foreach ($journal in @($tempState,$stateBackup,$stagedFile)) {
            if ([IO.File]::Exists($journal)) { [IO.File]::Delete($journal) }
        }
    }
    if ($reuseLoader) { Write-Host '已沿用指向本插件的 Unity Doorstop。 / Reusing the compatible Unity Doorstop loader.' }
    Write-Host "模组 $FslPackageVersion 安装完成，新增 $($files.Count) 个文件。请从 Steam 启动游戏。 / Mod $FslPackageVersion installed. Start the game from Steam."
} finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
