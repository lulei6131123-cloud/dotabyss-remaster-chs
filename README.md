# DotAbyss Remaster v1.6.8（简体中文合并版）

> **普通玩家请直接前往仓库右侧 [Releases](https://github.com/lulei6131123-cloud/dotabyss-remaster-chs/releases) 页面下载最新的 `DotAbyss-Remaster-v1.6.8-CHS.7z` 完整懒人整合包，解压覆盖到游戏根目录即玩，无需下载或编译本仓库源码。**

> [!WARNING]
> **v1.6.8 已知问题提示（v1.6.9 修复版测试与打包准备中）**
> - **触发场景**：启动游戏后若存在上次未打完的「中断战斗」并点击恢复直接进战，或未在「基地主界面」停留满 1 秒便快速进图（以及进战后才打开 `F6` 总开关），标题页落地门禁（`WaitingForResume`）可能未能自动复位。
> - **表现与影响**：战斗进行中 BepInEx 控制台会每隔约 2.5 秒打印 `(WaitingForResume) no 復歸 yet ... center-click to advance` 并对屏幕背景空点一次（不影响当前战斗结算）；但若打完后不回主界面、直接在深渊地图进入下一层战斗，可能导致下一层的掉落 Reroll 判定被跳过。
> - **临时规避方法（无需重启游戏）**：打完当前战斗后，**退回一次「基地主界面」（能看到冒险 / 抽卡 / 商店按钮的首页）并停留 1～2 秒**，控制台提示 `Landing gate OPEN` 后即可彻底解除，后续深渊自动寻路与 Reroll 均恢复正常。
> - 该问题与故障日志体验优化将在 **v1.6.9** 中彻底修复并经过实机检验后上传更新。

该 1.6.8 mod 是由本人 lulei6131123-cloud 参考之前 s88037zz 的 v1.2.0 PC端 dotabyss 汉化 mod 和 DotGoodGirl114514 的 Dot Abyss Remaster (v1.6.4) 进行整合与升级的合并版本（仅支持 DMM PC-X 版，禁止商用，仅供技术学习与交流）。

自 v1.6.6 版本起，本合并版 MOD 由 lulei6131123-cloud 与猫猫（AI 协作助手）共同维护升级。

本版本将「游戏简体中文汉化」与「掉落 Reroll / 深渊自动化」合二为一（统一基于 BepInEx 6.0.0-be.784 运行，无需再来回切换两个 mod），主要功能与改动如下：

1. 汉化与自动化二合一：内置离线简体中文汉化词库（支持完全离线/免代理加载，亦可通过根目录工具随时对齐更新 Yaku 最新汉化），同时插件右上角面板与提示全面简体中文化，且在开启汉化或关闭汉化（原版日文）两种状态下均可正常自动识别深渊代码（Abyss Code）与蓝水晶。
2. 新增「深渊-禁踏领域」独立适配：将普通「深渊」（1～150层）与新深渊「深渊-禁踏领域」（1～30层）的开关、自动寻路、自动选卡（Abyss Code）与掉落 Reroll 规则彻底分离，两边独立配置、互不干扰。
3. 适配 Rank 6 装备与 UI 防遮挡：右上角「探索掉落筛选」支持最高 Rank 6 装备筛选；右上角自动化面板位置已下移，避开战斗画面右上角原生按键。
4. 移除冲突旧补丁：已移除与新版游戏存在冲突的「体验优化 / 跨 Z 轴攻击」功能，并默认关闭启动时的旧版 GitHub 联网更新弹窗检查。
5. 新增按需故障诊断：默认完全关闭，只有玩家确认开启后才写入游戏根目录的单个 `MOD故障诊断日志.txt`（不联网、不记录 API 响应原文与账号凭据，自动脱敏系统用户名与用户目录路径）。

## 使用说明

### 安装方法

1. 彻底关闭游戏（建议同时退出或确保未在启动游戏进程）；
2. 解压缩安装包，将压缩包内的所有文件/文件夹直接复制到游戏根目录（即包含 `ドットアビスX.exe` 的 `dotabyss_x_cl` 文件夹），提示合并或覆盖时选择允许；
3. 启动游戏。第一次启动或游戏版本刚更新后首次启动时，BepInEx 需要约 1～3 分钟自动生成桥接文件，请耐心等待；成功载入后，游戏画面右上角会出现「自动化开关 F6」面板。

### 环境自检

双击根目录的 `一键环境自检.bat`，只读检查游戏本体文件、BepInEx 运行时、插件本体、配置文件语法与跨深渊袋子 ID 是否混填。脚本不会写入游戏目录、不收集日志；发现异常时会输出中文修复提示，可先按提示处理后再启动游戏。

### 故障诊断日志（默认关闭）

本 MOD 默认绝不主动记录、收集或上传任何日志与数据。遇到报错或闪退需要反馈时，可在游戏右上角按 `F6` 打开面板并点击「故障日志」开关；若进不去游戏，可用记事本打开 `BepInEx\plugins\AbyssSniff\reroll_config.json`，将 `"diagnostic_log_enabled": false` 改为 `true`。复现问题后，直接将游戏根目录生成的单个文件 `MOD故障诊断日志.txt` 发给作者即可。反馈完成后请关闭开关（或改回 `false`），日志不会继续记录。

### 如何更新汉化词库

- 本安装包已内置离线简中翻译缓存，解压后无需联网/无需挂代理即可直接显示中文。
- 若后续游戏更新了新剧情/新活动文本，可在关闭游戏后双击运行游戏根目录下的「一键检查并更新Yaku翻译.bat」，即可自动检测本地词库是否与 Yaku 在线翻译源对齐，并一键下载最新汉化到本地缓存。

### 如何关闭汉化（仅使用日文原版 + 1.6.8 自动化/Reroll 功能）

如果你不需要游戏汉化、习惯游玩日文原版：

- 方法一（永久生效）：先关闭游戏，用记事本打开游戏目录下的 `BepInEx\config\AbyssMod.cfg`，找到 `[Translation]` 段落下的 `Enabled = true`，将其改为 `Enabled = false` 并保存，重新启动游戏即可（插件自身的深渊自动选卡与蓝水晶施放在日文原版下同样100%正常工作）。
- 方法二（游戏内实时切换）：在游戏内直接按快捷键 `F9`，即可实时开启/关闭汉化，并自动写回 `AbyssMod.cfg`。

### 如何卸载并恢复纯净原生版本

不需要使用本 mod 时，在关闭游戏的状态下，直接删除游戏根目录下的以下文件与文件夹即可完全恢复纯净原版（不会影响你的游戏存档）：

- `BepInEx`（文件夹）
- `dotnet`（文件夹）
- `winhttp.dll`
- `doorstop_config.ini`
- `.doorstop_version`

（以及根目录附带的 `README.txt`、`深渊reroll修改教程.txt`、`BEPINEX_LICENSE.txt`、`一键检查并更新Yaku翻译.bat` 说明与工具文件）

## 目录说明

解压至游戏根目录（`dotabyss_x_cl`）后，各新增项说明如下：

- `BepInEx\plugins\AbyssSniff\AbyssSniff.dll`：1.6.8 核心自动化与掉落 Reroll 插件本体
- `BepInEx\plugins\AbyssSniff\reroll_config.json`：深渊 / 深渊-禁踏领域 / 灾厄 / 蓝水晶等详细 Reroll 规则配置文件（修改方法详见 [`docs/深渊reroll修改教程.md`](docs/深渊reroll修改教程.md)；整合包内为 `深渊reroll修改教程.txt`）
- `BepInEx\plugins\AbyssSniff\data\`：保存右上角开关状态（`reroll_toggles.txt`）与探索掉落筛选状态（`exploration_filter.txt`）
- `BepInEx\plugins\AbyssMod\AbyssMod.dll`：v1.2.0 游戏文本与剧情汉化插件本体
- `BepInEx\plugins\AbyssMod\cache\translations\`：本地离线简体中文汉化词库与 `add-on` 补充词条目录
- `BepInEx\config\AbyssMod.cfg`：汉化插件配置文件（可在此设置 `Enabled = false` 关闭游戏汉化）
- `BepInEx\config\BepInEx.cfg`：BepInEx 基础与控制台配置（游戏版本大更新后也会自动重建 `BepInEx\interop` 桥接目录）
- `dotnet\`、`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`：BepInEx 6 (IL2CPP) 运行所需的 .NET 6 运行时与注入引导组件
- `一键检查并更新Yaku翻译.bat`：免安装依赖的一键校验并从 Yaku 更新本地离线汉化工具
- `一键环境自检.bat`：只读检查游戏环境、运行时、插件与配置（不收集日志、不写入游戏目录）；异常时输出中文修复提示
- `MOD故障诊断日志.txt`：默认不会生成；仅在玩家主动开启「故障日志」后生成于游戏根目录的单个诊断文件，可直接发给作者
- `深渊reroll修改教程.txt`：修改普通深渊与深渊-禁踏领域刷袋子规则的图文/ID对照教程
- `README.txt` / `BEPINEX_LICENSE.txt`：本说明文档与 BepInEx LGPL-2.1 开源许可文本

本 GitHub 仓库中的源码与工具对应关系：

- `src/AbyssSniff/`：插件 C# 源码与工程文件
- `config/reroll_config.example.json`：默认 Reroll 配置示例
- `scripts/一键环境自检.bat`、`scripts/一键检查并更新Yaku翻译.bat`：随包工具母本
- `docs/深渊reroll修改教程.md`：Reroll 规则修改教程

## 按键说明

| 按键 | 功能 |
| :--- | :--- |
| `F3` | 显示 / 隐藏左上角「深渊最多强敌路线」浮窗（自动记忆上次显示/隐藏状态；隐藏后不影响后台自动寻路） |
| `F4` | 显示 / 隐藏 Boss 战画面中间的「Boss 异常抗性」面板（自动记忆上次显示/隐藏状态；隐藏后不影响后台统计） |
| `F6` | 展开 / 收起右上角「自动化开关」与「探索掉落筛选」面板 |
| `Shift + F6` | 紧急解除 Reroll 断网/遮罩保护锁定（仅在极端卡死时手动救援使用） |
| `F5` | 重置当前战斗 DPS 统计数据 |
| `F1` / `F2` | 将战斗 DPS 面板按「总伤害」/「对 Boss 伤害」排序 |
| `F12` | 开启 / 停止战斗 DPS 统计（`Shift + F12` 仅隐藏/显示 DPS 面板，不停统计） |
| `F9` | 实时开启 / 关闭游戏内汉化翻译（同步保存至 `BepInEx\config\AbyssMod.cfg`） |
| `F10` | 强制清空内存翻译字典并从本地缓存重新加载汉化文本 |

## 配置示例

完整默认配置见 [`config/reroll_config.example.json`](config/reroll_config.example.json)。下面是最常用的两段规则示例，分别对应普通「深渊」与「深渊-禁踏领域」，两者互不影响：

```json
{
  "nether_rules": [
    {
      "comment": "100-150 普通深渊 强敌/BOSS：只刷火铳(銃) Rank5 金袋或红袋",
      "floor_min": 100,
      "floor_max": 150,
      "floor_types": [3, 2],
      "pass_content_ids": [],
      "reroll_attempt_cap": 0,
      "equip_content_type": 31,
      "pass_requirements": [
        {
          "content_ids": [210225, 210235, 210325, 210335],
          "min_total": 1
        }
      ]
    }
  ],
  "nether2": {
    "rules": [
      {
        "comment": "1-30 深渊-禁踏领域 强敌/BOSS：只刷火铳(銃) Rank6 金袋或红袋",
        "floor_min": 1,
        "floor_max": 30,
        "floor_types": [3, 2],
        "pass_content_ids": [],
        "reroll_attempt_cap": 0,
        "equip_content_type": 31,
        "pass_requirements": [
          {
            "content_ids": [210425, 210435],
            "min_total": 1,
            "count_amount": true
          }
        ]
      }
    ]
  }
}
```

## 武器袋子 ID 速查

| 武器种类（日文原名） | 深渊 91～100F 金袋 (Rank5 SSR) | 深渊 91～100F 红袋 (Rank5 LE) | 深渊 101～150F 金袋 (侵蚀R5 SSR) | 深渊 101～150F 红袋 (侵蚀R5 LE) | 深渊-禁踏领域 1～30F 金袋 (Rank6 SSR) | 深渊-禁踏领域 1～30F 红袋 (Rank6 LE) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| 单手剑（片手剣） | `210221` | `210231` | `210321` | `210331` | `210421` | `210431` |
| 双手剑（両手剣） | `210222` | `210232` | `210322` | `210332` | `210422` | `210432` |
| 拳套（拳） | `210223` | `210233` | `210323` | `210333` | `210423` | `210433` |
| 弓（弓） | `210224` | `210234` | `210324` | `210334` | `210424` | `210434` |
| 火铳/枪（銃） | `210225` | `210235` | `210325` | `210335` | `210425` | `210435` |
| 法杖（杖） | `210226` | `210236` | `210326` | `210336` | `210426` | `210436` |
| 魔导书（魔導書） | `210227` | `210237` | `210327` | `210337` | `210427` | `210437` |
| 十字镐（ピッケル） | `210228` | `210238` | `210328` | `210338` | `210428` | `210438` |

详细规则字段、修改示例与注意事项请阅读 [`docs/深渊reroll修改教程.md`](docs/深渊reroll修改教程.md)。

## 更新日志

### v1.6.8

- 右上角 `F6` 面板第 6 行原位将已废弃的「代码紫优先」替换为「自动寻路」开关（默认开启并持久化；旧配置 `codepurplefirst=True` 自动忽略）；关闭后不再自动移动格子、可人工手动走路，`F3` 浮窗与战斗 Reroll / 代码自动选卡重掷照常运行；
- 新增禁踏领域多难度兼容与「选择难度」防抢点保护：默认（`preferred_difficulty = 0`）在选难度界面暂停自动点击等待玩家手选难度；实时追踪难度并在 `F3` 浮窗显示 `深渊-禁踏领域 (难度2) · 最多强敌路线`，规则支持 `difficulties` / `difficulty_min` / `difficulty_max`（默认空/0 通配全难度）；
- 深渊代码（Abyss Code）升级为四阶段状态机：未满 5 净蓝有蓝拿蓝、无蓝自动点「重掷」（含动画锁与防连点超时保护，耗尽兜底红/黄），满 5 净蓝后按 `蓝 > 红=黄` 省下重掷，普通深渊满槽直接「不领取」，禁踏深渊满槽 `10/10` 搜寻非紫可升级卡原地升级（无卡继续重掷至 `0` 后「不领取」），全程彻底禁取紫卡。

### v1.6.7

- 新增根目录独立只读《一键环境自检.bat》，支持一键排查安装目录、运行库、冲突残留与 `reroll_config.json` 语法/袋子 ID 防呆；
- 新增严格默认关闭（不主动收集任何数据）的单文件「故障日志」开关（支持右上角 `F6` 面板或 `reroll_config.json` 中 `diagnostic_log_enabled` 开启），开启后实时脱敏输出至游戏根目录单文件 `MOD故障诊断日志.txt`（含上一局防重开覆盖保留）。

### v1.6.6

- 右上角面板名称规范为「深渊」与「深渊-禁踏领域」，默认刷取规则调整为对应层段强敌/BOSS 刷取火铳金/红袋；
- 新增 `F3`（左上角深渊路线浮窗）与 `F4`（中间 Boss 异常抗性面板）独立隐藏/显示快捷键，并支持跨重启自动记忆状态；
- 同步最新 Yaku 离线简中词库，并在根目录提供免依赖《一键检查并更新Yaku翻译.bat》。

### v1.6.5（合并基座）

- 整合 `AbyssMod v1.2.0` 离线简中汉化与 `Dot Abyss Remaster v1.6.4`（统一至 `BepInEx 6.0.0-be.784`），新增新深渊独立双域适配与 Rank 6 筛选，移除冲突的旧版体验优化。

## 致谢

- 汉化与剧情翻译框架：s88037zz（AbyssMod v1.2.0）
- 掉落 Reroll 与深渊自动化基座：DotGoodGirl114514（Dot Abyss Remaster v1.6.4）
- Yaku 翻译源：Yaku 协作汉化平台（yaku.ntr.best / translation.ntr.best）及全体汉化贡献者
- floor events 等补充词条：参考 Lienchu 社群包
- 底层插件加载框架：BepInEx Team（BepInEx 6.0.0-be.784 IL2CPP，依 LGPL-2.1 授权分发）

## 从源码编译（开发者）

安装 `.NET 6 SDK` 后，在仓库根目录执行：

```powershell
dotnet build src/AbyssSniff/AbyssSniff.csproj -c Release -p:BepInExRoot="<游戏根目录>\BepInEx"
```

编译产物为 `src/AbyssSniff/bin/Release/net6.0/AbyssSniff.dll`。其中 `<游戏根目录>` 替换为包含 `BepInEx` 文件夹的实际游戏目录；也可以直接修改工程文件中的 `BepInExRoot` 默认值。
