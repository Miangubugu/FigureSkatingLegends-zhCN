# 维护与发布

`main` 用于后续开发，当前公开发行版本为 `v1.1`。模组版本独立于游戏版本，Windows 兼容性验证使用 Steam 构建 26991086。安装和游戏内操作见 [README](README.md)，下一阶段的工作见 [更新路线](ROADMAP.md)。

## 从哪里修改

| 内容 | 路径 |
| --- | --- |
| 运行时 C# 与编译脚本 | `source/` |
| 中英文词表、冰场贴图和菜单成品 | `payload/BepInEx/plugins/FslVisual/` |
| 可编辑的大厅与加载画面、冰面和图标生成脚本 | `artwork/` |
| 安装、升级与卸载 | 根目录的 PowerShell 脚本和中英文 CMD 入口 |
| 加载器来源与许可 | `licenses/` |

## 编译与验收

从仓库根目录打开 PowerShell，将 `$game` 指向本机购买并安装的 Windows 游戏。编译脚本读取游戏提供的 Unity 和游戏程序集。

```powershell
$game = 'D:\Program Files\Steam\steamapps\common\Figure Skating Legends'
.\source\Build.ps1 -GameDir $game
Copy-Item -LiteralPath .\source\build\FslVisual.dll -Destination .\payload\BepInEx\plugins\FslVisual\FslVisual.dll
```

发布前，在独立存档上静音跑完短节目和自由滑。检查开场、暂停设置选择并继续、两种语言各三种布局、F2 切换作者原版、Shift+F2 两档、静音和恢复声音、重启偏好、动作明细、返回原排名和两段总分。在一份干净的游戏目录上验证安装、升级和卸载。提交新的运行时 DLL 及对应源码后，为发布提交打版本标签。

## 从标签导出安装包

```powershell
New-Item -ItemType Directory -Force dist | Out-Null
git archive --format=zip -o dist/Figure-Skating-Legends-Mod-1.1.zip v1.1
```

解压后可直接运行「安装.cmd」。发布包包含当前标签的源码、安装脚本、许可和运行资源。

## 重做美术素材

在仓库根目录运行 `python artwork/generate_ice.py` 生成冰纹（NumPy、Pillow），或运行 `python artwork/make-symbols.py` 生成图标（Pillow）。大厅和加载画面的可编辑模板分别在 `artwork/panorama/lobby.html` 和 `artwork/preview-loading/scene.html`。用本地 Node.js 和 Chrome 运行 `node artwork/render-panels.cjs` 导出中英双语的大厅与加载图。Chrome 在其他位置时，通过环境变量 `CHROME_PATH` 指定可执行文件。输出位于 `artwork/generated/`，确认外观后将选用的图复制到对应的 `payload` 目录。
