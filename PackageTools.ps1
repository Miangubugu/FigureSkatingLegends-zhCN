#requires -Version 5.1
Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$FslPackageVersion = '1.1'
$FslPluginPath = 'BepInEx\plugins\FslVisual\FslVisual.dll'
$FslBaselineHash = '6A3E580B749A270D73AA01B6240DA527906C57B3DD7E5BE564EDB4FE2CBABAC7'

function Get-ModVersion($State,[string]$Root) {
    if ($State.PSObject.Properties['modVersion']) {
        if ([string]$State.modVersion -notmatch '^\d+\.\d+(\.\d+)?$') { throw '安装记录中的模组版本无效。 / Invalid mod version in install record.' }
        return [string]$State.modVersion
    }
    foreach ($entry in $State.files) {
        if ($entry.path -eq $FslPluginPath) {
            if ($entry.sha256 -eq $FslBaselineHash) { return '1.0' }
            return
        }
    }
    $dll = Get-SafePath $Root $FslPluginPath
    if ([IO.File]::Exists($dll) -and (Get-Sha $dll) -eq $FslBaselineHash) { return '1.0' }
}

function Get-GameRoot([string]$GameDir) {
    $root = (Get-Item -LiteralPath $GameDir -ErrorAction Stop).FullName.TrimEnd('\')
    foreach ($relative in @('Figure Skating Legends.exe', 'steam_appid.txt', 'Figure Skating Legends_Data\Managed\Assembly-CSharp.dll')) {
        if (-not [IO.File]::Exists((Join-Path $root $relative))) { throw "请选择 Windows 游戏目录 / Select the Windows game folder. Missing: $relative" }
    }
    if ([IO.File]::ReadAllText((Join-Path $root 'steam_appid.txt')).Trim() -ne '3357130') { throw 'Steam App ID 与 Figure Skating Legends 不符。 / This folder belongs to a different Steam app.' }
    foreach ($game in @(Get-Process -Name 'Figure Skating Legends' -ErrorAction SilentlyContinue)) {
        if (-not $game.Path -or $game.Path -eq (Join-Path $root 'Figure Skating Legends.exe')) { throw '请先退出游戏，待进程结束再运行。 / Close the game and try again.' }
    }
    return $root
}

function Get-SafePath([string]$Root,[string]$Relative) {
    if (-not $Relative -or [IO.Path]::IsPathRooted($Relative) -or $Relative -match '[:*?"<>|]' -or $Relative -match '(^|[\\/])(\.|\.\.|)([\\/]|$)') {
        throw "无效的相对路径 / Invalid relative path: $Relative"
    }
    $path = [IO.Path]::GetFullPath((Join-Path $Root $Relative))
    if (-not $path.StartsWith($Root+'\', [StringComparison]::OrdinalIgnoreCase)) { throw "路径超出目标目录 / Path outside the game folder: $path" }
    $cursor = $path
    while ($cursor -ne $Root) {
        try { $attr = [IO.File]::GetAttributes($cursor) }
        catch [IO.FileNotFoundException] { $attr = 0 }
        catch [IO.DirectoryNotFoundException] { $attr = 0 }
        if (($attr -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "路径含有链接 / Linked path: $cursor" }
        $cursor = [IO.Path]::GetDirectoryName($cursor)
    }
    return $path
}

function Test-ModPath([string]$Relative) {
    return $Relative.StartsWith('BepInEx\plugins\FslVisual\', [StringComparison]::OrdinalIgnoreCase)
}

function Test-AllowedFile([string]$Relative) {
    if (Test-ModPath $Relative) { return $true }
    return ($Relative -in @('winhttp.dll','doorstop_config.ini','.doorstop_version'))
}

function Get-Sha([string]$Path) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }

function Get-StatePath([string]$Root) { return (Get-SafePath $Root '.fsl-visual-round1-install.json') }

function Read-InstallState([string]$Root) {
    $path = Get-StatePath $Root
    if (-not [IO.File]::Exists($path)) { return $null }
    $state = [IO.File]::ReadAllText($path) | ConvertFrom-Json
    if ($state.format -ne 1 -or $state.product -ne 'FslVisual' -or $state.appId -ne '3357130') { throw "请保留并核实安装记录 / Unrecognized install record: $path" }
    $permittedDirs = @{}
    foreach ($entry in $state.files) {
        if (-not (Test-AllowedFile $entry.path) -or $entry.sha256 -notmatch '^[0-9A-Fa-f]{64}$') { throw "无效的安装记录 / Invalid install record: $($entry.path)" }
        [void](Get-SafePath $Root $entry.path)
        $parent = [IO.Path]::GetDirectoryName($entry.path)
        while ($parent) { $permittedDirs[$parent] = $true; $parent = [IO.Path]::GetDirectoryName($parent) }
    }
    foreach ($dir in $state.dirs) {
        if (-not $permittedDirs.ContainsKey($dir)) { throw "记录含有无关目录 / Unexpected directory in install record: $dir" }
        [void](Get-SafePath $Root $dir)
    }
    return $state
}

function Get-GameLock([string]$Root) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $key = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Root.ToUpperInvariant()))).Replace('-','') }
    finally { $sha.Dispose() }
    $mutex = [Threading.Mutex]::new($false, 'Local\FslVisualInstaller-'+$key)
    try { $entered = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $entered = $true }
    if (-not $entered) { $mutex.Dispose(); throw '另一安装或卸载进程正在运行。 / Another setup is running. Wait for it to finish.' }
    return $mutex
}

function Get-PackagePayload([string]$PackageDir) {
    $payload = (Get-Item -LiteralPath (Join-Path $PackageDir 'payload') -ErrorAction Stop).FullName.TrimEnd('\')
    foreach ($file in @('winhttp.dll','doorstop_config.ini','.doorstop_version',$FslPluginPath,
            'BepInEx\plugins\FslVisual\zh-CN.tsv','BepInEx\plugins\FslVisual\zh-HUD.tsv','BepInEx\plugins\FslVisual\en-UI.tsv')) {
        if (-not [IO.File]::Exists((Get-SafePath $payload $file))) { throw "请重新完整解压 / Extract the complete ZIP. Missing file: $file" }
    }
    if (-not (Test-ExistingLoader $payload)) { throw '包内 Doorstop 入口无效。 / The loader is incomplete. Extract the complete ZIP.' }
    return $payload
}

function Test-VisualConfig([string]$Path) {
    $values = @{}
    $section = ''
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        $s = $line.Trim()
        if ($s -match '^\[([^\]]+)\]$') { $section = $Matches[1]; continue }
        if ($s -match '^([^#;=\s]+)\s*=\s*(.*?)\s*$') {
            $key = $section+'/'+$Matches[1]
            if ($values.ContainsKey($key)) { return $false }
            $values[$key] = $Matches[2].Trim('"')
        }
    }
    $entry = ([string]$values['General/target_assembly']).Replace('/','\')
    return ($values['General/enabled'] -in @('true','1') -and
        $entry -ieq 'BepInEx\plugins\FslVisual\FslVisual.dll' -and
        [string]::IsNullOrWhiteSpace($values['UnityMono/dll_search_path_override']))
}

function Test-ExistingLoader([string]$Root) {
    $hook = Get-SafePath $Root 'winhttp.dll'
    $ini = Get-SafePath $Root 'doorstop_config.ini'
    if (-not ([IO.File]::Exists($hook) -or [IO.File]::Exists($ini))) {
        foreach ($loader in @('BepInEx\core\BepInEx.dll','MelonLoader')) {
            if (Test-Path -LiteralPath (Get-SafePath $Root $loader)) { throw "检测到其他加载器 / Use a separate copy of the game. Other loader found: $loader" }
        }
        return $false
    }
    if (-not [IO.File]::Exists($ini) -or -not [IO.File]::Exists($hook)) { throw '已有加载器不完整。 / An incomplete Doorstop loader is present. Use a separate copy of the game.' }
    if ((Get-Sha $hook) -ne '0F39399EBA05DEA9419781187AE2A6B0555AFCDF1859F1319B6213BE7729013B') { throw '已有 winhttp.dll 版本或用途不同。 / A different winhttp.dll is installed. Use a separate copy of the game.' }
    if (-not (Test-VisualConfig $ini)) { throw '已有 Doorstop 启动目标与本插件不同。 / Doorstop is configured for another mod. Use a separate copy of the game.' }
    return $true
}

function Remove-RecordedFile([string]$Root,$Entry) {
    $path = Get-SafePath $Root $Entry.path
    if (-not [IO.File]::Exists($path)) { return }
    if ((Get-Sha $path) -ne $Entry.sha256) { Write-Warning "保留已修改的文件 / Preserved modified file: $($Entry.path)"; return }
    [IO.File]::Delete($path)
}

function Remove-EmptyRecordedDirs([string]$Root,$Dirs) {
    foreach ($relative in @($Dirs | Sort-Object -Property Length -Descending)) {
        $path = Get-SafePath $Root $relative
        if ([IO.Directory]::Exists($path) -and [IO.Directory]::GetFileSystemEntries($path).Length -eq 0) { [IO.Directory]::Delete($path, $false) }
    }
}


# A killed installer can leave some new resources beside the previous manifest.
# Restore from the per-file backups before another installation or uninstall.
function Restore-PendingUpdates([string]$Root) {
    foreach ($folder in @(Get-ChildItem -LiteralPath $Root -Directory -Force -Filter '.fsl-update-*')) {
        if ($folder.Name -notmatch '^\.fsl-update-([0-9a-f]{32})$') { continue }
        $id = $Matches[1]
        $scratch = Get-SafePath $Root $folder.Name
        $planPath = Get-SafePath $scratch 'upgrade.json'
        if (-not [IO.File]::Exists($planPath)) { continue }
        $plan = [IO.File]::ReadAllText($planPath) | ConvertFrom-Json
        if ($plan.product -ne 'FslVisual' -or $plan.id -ne $id) { throw "升级恢复记录无效 / Invalid update journal: $planPath" }
        $state = Read-InstallState $Root
        if (-not $state) { throw "升级记录缺少原安装清单 / Install record missing. Keep recovery files in $scratch" }
        $committed = $state.PSObject.Properties['transactionId'] -and $state.transactionId -eq $id
        if (-not $committed) {
            if ((Get-Sha (Get-StatePath $Root)) -ne $plan.oldStateHash) { throw "安装清单与升级记录不匹配 / Install record mismatch. Keep recovery files in $scratch" }
            $parents = @{}
            for ($index=$plan.edits.Count-1; $index -ge 0; $index--) {
                $edit = $plan.edits[$index]
                if (-not (Test-AllowedFile $edit.path) -or $edit.sha256 -notmatch '^[0-9a-f]{64}$' -or
                    ($edit.before -and $edit.before -notmatch '^[0-9a-f]{64}$')) { throw "升级文件记录无效 / Invalid file record: $planPath" }
                $target = Get-SafePath $Root $edit.path
                $parent = [IO.Path]::GetDirectoryName($edit.path)
                while ($parent) { $parents[$parent] = $true; $parent = [IO.Path]::GetDirectoryName($parent) }
                $actual = if ([IO.File]::Exists($target)) { Get-Sha $target }
                if ($actual -eq $edit.before) { continue }
                if ($actual -and $actual -ne $edit.sha256) { throw "升级中断后文件有改动，请保留恢复备份 / File changed during recovery. Keep the backup for: $target" }
                if ($edit.before) {
                    $backup = Get-SafePath $scratch "$index.old"
                    if (-not [IO.File]::Exists($backup) -or (Get-Sha $backup) -ne $edit.before) { throw "升级备份缺失或校验失败 / Missing or damaged update backup: $backup" }
                    if ($actual) { [IO.File]::Replace($backup,$target,(Get-SafePath $scratch "$index.undone")) }
                    else { [IO.File]::Move($backup,$target) }
                } elseif ($actual) { [IO.File]::Delete($target) }
            }
            foreach ($dir in $plan.dirs) { if (-not $parents.ContainsKey($dir)) { throw "升级目录记录无效 / Invalid recovery directory: $dir" } }
            Remove-EmptyRecordedDirs $Root $plan.dirs
            Write-Host '上次升级中断，已恢复安装前的文件。 / Interrupted update rolled back.'
        }
        foreach ($f in [IO.Directory]::GetFiles($scratch)) {
            $name = [IO.Path]::GetFileName($f)
            if ($name -match '^\d+\.(old|new|undone)$|^manifest\.(new|old)$') { [IO.File]::Delete((Get-SafePath $scratch $name)) }
        }
        [IO.File]::Delete($planPath)
        if ([IO.Directory]::GetFileSystemEntries($scratch).Length -eq 0) { [IO.Directory]::Delete($scratch,$false) }
    }
}
