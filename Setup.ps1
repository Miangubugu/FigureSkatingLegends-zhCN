#requires -Version 5.1
[CmdletBinding()]
param([string]$GameDir, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'

function Find-SteamGame {
    $roots = @(
        (Get-ItemPropertyValue 'HKCU:\Software\Valve\Steam' SteamPath -ErrorAction SilentlyContinue)
        (Get-ItemPropertyValue 'HKLM:\Software\WOW6432Node\Valve\Steam' InstallPath -ErrorAction SilentlyContinue)
        (Get-ItemPropertyValue 'HKLM:\Software\Valve\Steam' InstallPath -ErrorAction SilentlyContinue)
    ) | Where-Object { $_ } | Select-Object -Unique
    $libraries = foreach ($root in $roots) {
        $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf -PathType Leaf) {
            foreach ($line in [IO.File]::ReadLines($vdf)) {
                if ($line -match '^\s*"(?:path|\d+)"\s+"([^"]+)"\s*$') {
                    $value = $Matches[1].Replace('\\','\')
                    if ([IO.Path]::IsPathRooted($value)) { $value }
                }
            }
        }
    }
    foreach ($library in ($libraries | Select-Object -Unique)) {
        $apps = Join-Path $library 'steamapps'
        $manifest = Join-Path $apps 'appmanifest_3357130.acf'
        if (-not [IO.File]::Exists($manifest)) { continue }
        $entry = [regex]::Match([IO.File]::ReadAllText($manifest),'(?m)^\s*"installdir"\s+"([^"]+)"')
        if (-not $entry.Success) { continue }
        $folder = $entry.Groups[1].Value
        if ($folder -ne [IO.Path]::GetFileName($folder) -or $folder -eq '..') { continue }
        $candidate = Join-Path (Join-Path $apps 'common') $folder
        if ([IO.File]::Exists((Join-Path $candidate 'Figure Skating Legends.exe'))) { return $candidate }
    }
}

if (-not $GameDir) {
    $GameDir = Find-SteamGame
    if (-not $GameDir) {
        Write-Host 'Steam 游戏库中未找到花滑传奇。在 Steam 中右击游戏，选择「管理 → 浏览本地文件」。 / In Steam, right-click Figure Skating Legends and select Manage > Browse local files.'
        $GameDir = (Read-Host '粘贴游戏目录并回车 / Paste the game folder path and press Enter').Trim().Trim('"')
        if (-not $GameDir) { throw '请指定游戏目录。 / Enter the Figure Skating Legends game folder.' }
    }
}
Write-Host "游戏目录 / Game folder: $GameDir"
if ($Uninstall) { & (Join-Path $PSScriptRoot 'Uninstall.ps1') -GameDir $GameDir }
else { & (Join-Path $PSScriptRoot 'Install.ps1') -GameDir $GameDir }
