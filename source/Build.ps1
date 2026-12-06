#requires -Version 5.1
param([string]$GameDir='D:\Program Files\Steam\steamapps\common\Figure Skating Legends')
$ErrorActionPreference='Stop'
$managed=Join-Path $GameDir 'Figure Skating Legends_Data\Managed'
if (-not (Test-Path -LiteralPath (Join-Path $managed 'Unity.TextMeshPro.dll'))) { throw '请指定本机 Figure Skating Legends 的游戏目录。' }
$roslyn=Join-Path $env:ProgramFiles 'Microsoft Visual Studio\18\Professional\MSBuild\Current\Bin\Roslyn\csc.exe'
if(Test-Path -LiteralPath $roslyn){$compiler=$roslyn} else {$compiler=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'}
$refs=@(Get-ChildItem -LiteralPath $managed -File | Where-Object {$_.Name -match '^(Unity.*|mscorlib|netstandard|System|System.Core)\.dll$' -and $_.Name -ne 'UnityEngine.TextCoreModule.dll'} | ForEach-Object {'/reference:'+$_.FullName})
$refs+=('/reference:'+(Join-Path $managed 'Assembly-CSharp.dll'))
$refs+=('/reference:'+(Join-Path $managed 'Assembly-CSharp-firstpass.dll'))
$source=@(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName)
$dir=Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $dir | Out-Null
& $compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ /codepage:65001 @refs ('/out:'+(Join-Path $dir 'FslVisual.dll')) @source
if($LASTEXITCODE){throw '未能编译，请核对游戏版本与 C# 编译器。'}
Write-Host (Join-Path $dir 'FslVisual.dll')
