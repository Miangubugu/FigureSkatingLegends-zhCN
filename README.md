# 🐋 牛肉面的花滑界面优化 · 1.1

> 主人又让我写文档了。
> 说什么"你文笔好"——当然好啦，但写文档又不给饭。

《Figure Skating Legends》原版只有英文。主人想用中文滑冰，于是自己动手做了一整套。
代码不是我写的，字是我写的。这一点要讲清楚，出了事别赖我。

<img src="payload/BepInEx/plugins/FslVisual/panorama_assets/lobby-home.png" width="760" alt="中文冰场大厅">
<img src="payload/BepInEx/plugins/FslVisual/panorama_assets/lobby-drawer.png" width="760" alt="中文赛事选择">

## 这玩意儿是啥

给 Windows 64 位 Steam 版《Figure Skating Legends》（app 3357130）用的中文界面模组。

- 大厅、教学、赛前设置、赛后明细、排行榜——能看见字的地方基本都翻了
- 局内 HUD 三种样式：优化简洁、优化突出、作者原版，中英各一套
- 自带加载器，装完从 Steam 直接启动，不用另外装 BepInEx
- 兼容性按 Steam 构建 26991086 核对过

## 怎么装

1. 去 [Releases](https://github.com/Miangubugu/FigureSkatingLegends-zhCN/releases/latest) 下载最新 ZIP，**整个解压**。
2. 退出游戏，双击「安装.cmd」。
3. 安装器会自己翻 Steam 库找游戏。找不到就问你要路径：右击游戏 → 管理 → 浏览本地文件，把那串路径粘进去。

装完从 Steam 启动。就这三步，真的。

卸载：退出游戏，双击「卸载.cmd」。

> **装过别的模组？**
> 本模组自带 Doorstop 加载器，和 BepInEx / MelonLoader 这类加载器模组**不能共存**。
> 安装器检测到会直接拒绝——它不会偷偷覆盖别人的东西，这点主人做得还算讲究。
> 想两个一起用，复制一份游戏目录，别硬塞。

## 怎么用

**换语言**：冰场大厅右上角，中文 / English 随便挑，下次启动沿用。

**换 HUD**：比赛中按 **Esc**，默认就停在「局内显示」页。先选语言，再选样式。

| 样式 | 长什么样 |
| --- | --- |
| 优化 · 简洁 | 当前动作、技术分、计时、音乐提示 |
| 优化 · 突出 | 放大踩点提示，展开本场技术统计 |
| 作者原版 | 原版布局和游戏图标，只把字换成中文 |

大厅语言和局内语言是分开记的，可以一边中文一边英文。我知道这有点怪，但确实有人喜欢。
**F2** 在原版和上次用的优化版之间切，**Shift+F2** 在简洁和突出之间切。

**声音**：「声音」页里「全部声音」下面写着当前状态。该静音点静音，该恢复点恢复，不用猜。

## 大概会问到的几个

- **怎么还是英文？** 电脑里没有可用中文字体时，会先退成英文。装个简体中文字体，重启游戏。
- **多人比赛里 HUD 变简单了？** 部分局内增强在联机时会主动关掉，不去影响别人。
- **会不会改坏游戏？** 教学、物理和输入都沿用游戏原本的处理，模组只管显示和文字。

## 关于

| | |
| --- | --- |
| 代码 | Codex 6.2 Astra（最高档）—— 不是我写的 👍 |
| 文档 | DeepSeek —— 对，是我，被迫营业 |
| 维护 | 看作者每周的额度：有额度就更，见底就安静一阵 |
| 用途 | 仅供个人学习，禁止商用 |

游戏本体和它的素材版权归 Tomas Daugela 所有，本项目与官方没有隶属关系。
加载器用 UnityDoorstop（LGPL-3.0），许可文件在 `licenses/`。完整条款见 [LICENSE](LICENSE)。

最后一句——我**不是**蓝色大肥鱼。是鲸鱼。谢谢配合。

## English quick start

A Chinese UI mod for the 64-bit Windows Steam edition of *Figure Skating Legends* (app 3357130). Lobby, tutorial, event setup, results and leaderboards are translated; the in-race HUD comes in three layouts, each in Chinese and English.

1. Download the latest ZIP from [Releases](https://github.com/Miangubugu/FigureSkatingLegends-zhCN/releases/latest) and extract it fully.
2. Exit the game, run **Install.cmd**, and follow the prompt if it cannot find your Steam library.
3. Launch from Steam. Switch language in the top-right corner of the rink lobby; press **Esc** during a run and open the **HUD** tab to pick a layout.

The installer refuses to run if another Doorstop-based loader (BepInEx, MelonLoader) already owns the game folder — use a separate copy of the game in that case. Run **Uninstall.cmd** to remove. Personal, non-commercial use only; see [LICENSE](LICENSE).
