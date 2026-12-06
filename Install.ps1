#requires -Version 5.1
[CmdletBinding()]
param([string]$GameDir='D:\Program Files\Steam\steamapps\common\Figure Skating Legends')
. (Join-Path $PSScriptRoot 'PackageTools.ps1')
$root=Get-GameRoot $GameDir
$lock=Get-GameLock $root
try {
    Restore-PendingUpdates $root
    $old=Read-InstallState $root
    $plain=Join-Path $PSScriptRoot 'Install-Files.ps1'
    if ($null -eq $old) {
        Write-Host "首次安装模组 $FslPackageVersion。 / Installing mod $FslPackageVersion."
        & $plain -GameDir $root
        return
    }
    $version = Get-ModVersion $old $root
    if ($version -and [version]$version -gt [version]$FslPackageVersion) {
        throw "已安装模组 $version，高于本包 $FslPackageVersion。请使用相同或更新的安装包。 / Installed mod $version is newer than this package ($FslPackageVersion)."
    }
    if ($version -eq $FslPackageVersion) { Write-Host "检测到模组 $version，正在校验并补齐本版文件。 / Checking and repairing mod $version." }
    else {
        $label = if ($version) { $version } else { '早期未标记版本 (unversioned release)' }
        Write-Host "检测到模组 $label，将升级至 $FslPackageVersion。 / Updating mod $label to $FslPackageVersion."
    }
    if($old.status -ne 'installed'){throw '上一次安装中断。请运行卸载后重装。 / Installation was interrupted. Run Uninstall.cmd, then Install.cmd.'}
    $payload = Get-PackagePayload $PSScriptRoot
    $owned=@{}
    foreach($entry in $old.files){
        $file=Get-SafePath $root $entry.path
        if ([IO.File]::Exists($file) -and (Get-Sha $file) -ne $entry.sha256) {
            throw "已保留本机修改的文件，请先备份并恢复发布版本后重试。 / Back up the modified file, then restore the originally installed copy: $($entry.path)"
        }
        $owned[$entry.path]=$entry
    }
    # A missing installer-owned loader file can be repaired from this package.
    # A complete, borrowed loader keeps its own compatible configuration.
    $hookHere = [IO.File]::Exists((Get-SafePath $root 'winhttp.dll'))
    $configHere = [IO.File]::Exists((Get-SafePath $root 'doorstop_config.ini'))
    if ($hookHere -and $configHere) { [void](Test-ExistingLoader $root) }
    elseif ($hookHere -or $configHere) {
        $missing = if ($hookHere) { 'doorstop_config.ini' } else { 'winhttp.dll' }
        $present = if ($hookHere) { 'winhttp.dll' } else { 'doorstop_config.ini' }
        if (-not $owned.ContainsKey($missing) -or -not $owned.ContainsKey($present)) {
            throw '共用加载器不完整。 / Restore the existing shared loader and its configuration.'
        }
    } else {
        [void](Test-ExistingLoader $root)
        if (-not ($owned.ContainsKey('winhttp.dll') -and $owned.ContainsKey('doorstop_config.ini'))) {
            throw '游戏的共用加载器缺失。 / Restore the shared loader and its configuration.'
        }
    }
    $edits=@()
    $dirs=@{}
    foreach($source in Get-ChildItem -LiteralPath $payload -File -Force -Recurse){
        $rel=$source.FullName.Substring($payload.Length+1)
        if(-not (Test-AllowedFile $rel)){throw "未知的包内文件 / Unexpected file in package: $rel"}
        $dest=Get-SafePath $root $rel
        if (-not (Test-ModPath $rel) -and -not $owned.ContainsKey($rel)) { continue }
        $sha=Get-Sha $source.FullName
        if([IO.File]::Exists($dest)){
            if((Get-Sha $dest) -eq $sha){continue}
            if(-not $owned.ContainsKey($rel) -or -not (Test-ModPath $rel)){throw "目标文件与安装记录冲突 / Existing file conflict: $rel"}
        } elseif([IO.Directory]::Exists($dest)) {throw "目标位置已有目录 / Existing directory in place of file: $rel"}
        $edits+=@([pscustomobject]@{path=$rel; source=$source.FullName; dest=$dest; sha256=$sha; replace=[IO.File]::Exists($dest)})
        $parent=[IO.Path]::GetDirectoryName($rel)
        while($parent -and -not [IO.Directory]::Exists((Get-SafePath $root $parent))){
            $dirs[$parent]=$true
            $parent=[IO.Path]::GetDirectoryName($parent)
        }
    }
    if ($edits.Count -eq 0 -and $old.PSObject.Properties['modVersion'] -and $version -eq $FslPackageVersion) {
        Write-Host "模组 $FslPackageVersion 已安装，文件校验通过。 / Mod $FslPackageVersion is installed and verified."
        return
    }
    $id=[Guid]::NewGuid().ToString('N')
    $scratch=Get-SafePath $root ('.fsl-update-'+$id)
    [void][IO.Directory]::CreateDirectory($scratch)
    $done=@()
    $made=@()
    $safeCleanup=$false
    try {
        $records = @(foreach ($edit in $edits) {
            $prior = if ($edit.replace) { $owned[$edit.path].sha256 } else { '' }
            [pscustomobject]@{path=$edit.path; sha256=$edit.sha256; before=$prior}
        })
        $journal = [ordered]@{product='FslVisual'; id=$id; oldStateHash=(Get-Sha (Get-StatePath $root)); edits=$records; dirs=@($dirs.Keys)}
        $draft = Join-Path $scratch 'upgrade.tmp'
        [IO.File]::WriteAllText($draft,($journal|ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
        [IO.File]::Move($draft,(Join-Path $scratch 'upgrade.json'))
        foreach($d in @($dirs.Keys | Sort-Object Length)){[void][IO.Directory]::CreateDirectory((Get-SafePath $root $d));$made+=@($d)}
        foreach($e in $edits){
            $i=$done.Count
            $stage=Join-Path $scratch "$i.new"
            [IO.File]::Copy($e.source,$stage,$false)
            if((Get-Sha $stage) -ne $e.sha256){throw "暂存校验失败 / Staging checksum failed: $($e.path)"}
            if($e.replace){[IO.File]::Replace($stage,$e.dest,(Join-Path $scratch "$i.old"))}
            else {[IO.File]::Move($stage,$e.dest)}
            $done+=@($e)
            if((Get-Sha $e.dest) -ne $e.sha256){throw "升级校验失败 / Update checksum failed: $($e.path)"}
            $owned[$e.path]=[pscustomobject]@{path=$e.path;sha256=$e.sha256}
        }
        $old | Add-Member -NotePropertyName transactionId -NotePropertyValue $id -Force
        $old | Add-Member -NotePropertyName modVersion -NotePropertyValue $FslPackageVersion -Force
        $old.files=@($owned.Values | Sort-Object path)
        $old.dirs=@($old.dirs)+@($made)
        $next=Join-Path $scratch 'manifest.new'
        [IO.File]::WriteAllText($next,($old|ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
        [IO.File]::Replace($next,(Get-StatePath $root),(Join-Path $scratch 'manifest.old'))
        $safeCleanup=$true
    } catch {
        if ([IO.File]::Exists((Join-Path $scratch 'upgrade.json'))) { Restore-PendingUpdates $root }
        throw
    } finally {
        if ($safeCleanup) { Restore-PendingUpdates $root }
    }
    Write-Host "模组 $FslPackageVersion 安装完成，已校验 $($done.Count) 个新增或替换文件。 / Mod $FslPackageVersion is installed and verified. Start the game from Steam."
} finally {$lock.ReleaseMutex();$lock.Dispose()}
