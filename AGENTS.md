# AGENTS.md

面向在本仓库工作的 AI 编码代理（以及人类贡献者）。
本文件只写**在这个 fork 里必须知道、且从上游 osu! 资料看不出来**的内容；通用架构与玩法逻辑请直接读代码。

---

## 1. 这是什么项目

- `g0v0.osu.Game` 是 [ppy/osu](https://github.com/ppy/osu)（osu!lazer）的 fork，由 **GooGuTeam** 维护，客户端对外名称是 **g0v0!**，对接 [g0v0-server](https://github.com/GooGuTeam/g0v0-server)。
- 相比上游的主要改动：自定义 API 服务器、Relax / Autopilot 特殊规则集、规则集哈希校验、服务器信息通知、更新源与错误上报切换到 GooGuTeam。逐条说明见 `README.md`，代码位置见第 6 节。
- 许可：代码 MIT（上游部分见 `LICENCE-OSU`，本 fork 新增部分见 `LICENCE`）；游戏资源由私有仓库 `GooGuTeam/g0v0-resources-2`（包 `g0v0.Game.Resources`）提供，不再使用上游 CC-BY-NC 4.0 资源（见 `g0v0-resources-2/LICENCE.md`）。

### Git 布局（重要）

| 远端 / 分支 | 说明 |
|---|---|
| `origin` | `https://github.com/GooGuTeam/g0v0.git` |
| `upstream` | `https://github.com/ppy/osu.git`，只读，用于同步 |
| **`v2`** | **默认开发分支**，日常改动都落在这里；与上游的差距用 `git rev-list --left-right --count upstream/master...v2` 自查 |
| ~~`master`~~ | 已删除：GitHub 上该分支早已不存在，本地分支也已清理；仅剩失效的 `origin/master` 跟踪引用，**不要基于它开发** |
| 标签 | 发布标签形如 `v2026.910.2-g0v0`；同步前自行打基线标签（历史遗留的 `backup/*` 系列已于 2026-09 清理） |
| 依赖仓库 | `GooGuTeam/g0v0-framework`（包 `g0v0.Framework`，它再引用 `GooGuTeam/g0v0-veldrid`）与私有资源仓库 `GooGuTeam/g0v0-resources-2`（包 `g0v0.Game.Resources`）。引用与编译方式见第 2 节「依赖仓库与编译」 |

---

## 2. 环境与常用命令

需要 .NET SDK **10.0.100+**（`global.json` 固定 10.0.100，`rollForward: latestFeature`）；C# 12、`Nullable` 已开启。

```bash
dotnet build -c Debug -warnaserror osu.Desktop.slnf                                   # 与 CI 一致
dotnet build -c Debug -warnaserror osu.Desktop.slnf -p:EnforceCodeStyleInBuild=true   # 额外开启代码风格分析器

bash CheckSanity.sh <目录|文件>   # 代码规范体检（Windows 用 ./CheckSanity.ps1）
bash InspectCode.sh              # ReSharper 静态检查（Windows 用 ./InspectCode.ps1，需先构建）

# 测试：CI 先构建，再对构建产物跑 dotnet test
OSU_EXECUTION_MODE=SingleThread dotnet test osu.Game.Tests/bin/Debug/**/osu.Game.Tests.dll
```

注意：

- `CheckSanity.sh` / `InspectCode.sh` 在 checkout 里**没有可执行位**，请用 `bash <script>`，或先 `chmod +x`（CI 就是这么做的）。
- 方案过滤器：`osu.Desktop.slnf`（桌面 + 测试）、`osu.Android.slnf`、`osu.iOS.slnf`。不要直接构建 `osu.sln`。
- 完整测试项目清单与矩阵见 `.github/workflows/ci.yml`：`osu.Game.Tests`、`osu.Game.Rulesets.{Osu,Taiko,Catch,Mania}.Tests`、`osu.Game.Tournament.Tests`、`Templates/**/*.Tests`，跑 Windows + Linux × `SingleThread`/`MultiThreaded` 两种线程模型。
- `bin/`、`obj/` 已在 `.gitignore` 中，不要提交。

### 依赖仓库与编译

g0v0-framework、g0v0-veldrid、g0v0-resources-2 三个依赖用**同一套规则**：检出在本仓库旁边就按源码引用，否则还原已发布的包。所有开关、路径和版本只在一个地方定义：客户端的 `Directory.Build.props`（`g0v0 dependencies` 一节），framework 自己的 `Directory.Build.targets` 管 veldrid。

```
<父目录>/
├── g0v0/                 # 本仓库（worktree 也放在这一层，如 g0v0-wt-xxx/，同样能找到兄弟目录）
├── g0v0-framework/       # → osu.Framework/osu.Framework.csproj
├── g0v0-veldrid/         # 由 framework 引用：src/Veldrid、src/Veldrid.SPIRV
└── g0v0-resources-2/     # → g0v0.Game.Resources/g0v0.Game.Resources.csproj（私有）
```

| 依赖 | 兄弟目录存在（默认） | 不存在 / 强制用包 | 单项开关 |
|---|---|---|---|
| g0v0-framework | `ProjectReference`，并给每个项目补 `ppy.osu.Framework.SourceGeneration` | `g0v0.Framework` `$(G0V0FrameworkVersion)`（移动端为 `g0v0.Framework.Android` / `.iOS`，同一版本） | `G0V0SourceFramework` |
| g0v0-veldrid | framework 引用其源码 | framework 自带的 `g0v0.Veldrid` 包版本 | `G0V0SourceVeldrid`（framework 侧） |
| g0v0-resources-2 | `ProjectReference` | `g0v0.Game.Resources` `$(G0V0ResourcesVersion)`（私有源；必需，缺少无法构建或启动游戏） | `G0V0SourceResources` |

```bash
dotnet build -c Debug osu.Desktop.slnf                            # 默认：有兄弟目录就用源码
dotnet build -c Debug osu.Desktop.slnf -p:G0V0SourceBuild=false   # 三者全部用包
dotnet build -c Debug osu.Desktop.slnf -p:G0V0SourceBuild=true    # 三者必须是源码，缺目录直接报错
dotnet build -c Debug osu.Desktop.slnf -p:G0V0SourceResources=false   # 只让某一项改用包
dotnet build ... -p:G0V0FrameworkRoot=D:/src/g0v0-framework/      # 检出不在默认位置时改路径（G0V0ResourcesRoot 同理，末尾带 /）
```

- **版本只改一处**：`Directory.Build.props` 里的 `G0V0FrameworkVersion`（`osu.Game`、`osu.Android.props`、`osu.iOS.props`、ui-design 的 Previewer 都读它）与 `G0V0ResourcesVersion`（`osu.Game` 读它）。不要在 csproj 里写死版本号。
- **打包永远用包**：`dotnet pack` 时自动关掉源码引用；显式开着源码开关去打包会被 `G0V0RejectSourcePack` 拒绝。CI 与发布没有兄弟目录，天然走包。
- **改了 framework / veldrid / res2 的源码，客户端要能用包编译，就得先发布对应的包**，再更新 `G0V0FrameworkVersion` / `G0V0ResourcesVersion`（res2 走私有源）。在那之前 `-p:G0V0SourceBuild=false` 会编译失败（例如客户端用到的 `SampleChannel.Seek`、`TrueTypeGlyphStore` 从 `2026.1126.0` 起才在包里）。
- **移动端**（`osu.Android.slnf` / `osu.iOS.slnf`）只走 `g0v0.Framework.Android` / `.iOS` 包；本机有 g0v0-framework 检出时要加 `-p:G0V0SourceFramework=false`，否则 `osu.Game` 会引用源码 framework，与移动端包冲突。
- 源码引用的项目不在 `osu.sln` 里，`ShouldUnsetParentConfigurationAndPlatform=false` 让它们跟随当前配置（VS 里 Release 构建不会去找 Debug 产物）。
- 想看某次构建实际选了哪条路：
  ```bash
  dotnet msbuild osu.Game/osu.Game.csproj -getProperty:G0V0SourceFramework -getProperty:G0V0SourceResources -getProperty:G0V0FrameworkVersion -getProperty:G0V0ResourcesVersion
  ```
- 资源与译文改动落在 `g0v0-resources-2`，它是单独提交、单独发布的私有仓库（本地化流程见第 3 节）。

---

## 3. 代码规范（CI 会拦）

### 格式

`.editorconfig`：`.cs` 使用 **CRLF**、4 空格缩进、去行尾空白、文件末尾换行；`*.csproj|props|targets` 使用 **UTF-8 BOM + CRLF + 2 空格**。

### `CheckSanity.sh` 的四条硬性检查（逐 `.cs`）

1. 行尾必须是 CRLF（不允许出现孤立的 `\r`）；
2. 不允许 tab 字符；
3. 不允许行尾空格（`///` 文档注释行豁免）；
4. **文件名必须与文件内定义的类型名一致**（`Foo.cs` 中需有 `class/struct/record/interface/enum Foo`）。

`*.designer.cs` 与 `AssemblyInfo.cs` 跳过；扫描忽略 `.git`、`bin`、`obj`、`Migrations`、`packages`。

### 版权头（按文件来源三种）

```csharp
// 1) GooGuTeam 全新创建的文件
// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// 2) 修改了上游文件
// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

// 3) 未改动的上游文件（版权行保留 ppy 原文，第二行指向 LICENCE-OSU）
// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.
```

- 全仓库统一**英式拼写**（`Licence` / `LICENCE`），与上游 ppy/osu 一致；不要写成美式 `License` / `LICENSE`。
- 根目录许可文件是 `LICENCE`（GooGuTeam 部分）与 `LICENCE-OSU`（上游部分），头里的引用必须与文件名一致：GooGuTeam 自己的文件指 `LICENCE`，纯上游文件指 `LICENCE-OSU`，两者都涉及就都写。
- 第 3 类与上游字面上只差第二行的文件名，这是有意为之；同步时若该行产生冲突，按本文件的口径解决。
- ppy 的版权署名是 MIT 的要求，**不是**商标问题，不要删（详见第 5 节）。

### 分析与命名

- `CodeAnalysis/osu.globalconfig` + `CodeAnalysis/BannedSymbols.txt`（被禁用的 API 会让构建报错）；CI 使用 `-warnaserror -p:EnforceCodeStyleInBuild=true`。
- 公共/受保护成员 PascalCase，私有成员 camelCase，私有 `const` 与 `static readonly` 全小写加下划线。

### 提交前自检（对应 CI 的 `inspect-code`）

```bash
bash CheckSanity.sh <改动目录>    # 规范体检；Windows: ./CheckSanity.ps1
bash InspectCode.sh               # ReSharper 静态检查；Windows: ./InspectCode.ps1
```

- **两个都要跑。** `InspectCode.ps1`（Windows）第一行就会调用 `CheckSanity.ps1`，但 `InspectCode.sh`（Linux/macOS）只是 `chmod +x CheckSanity.sh` 而**不执行它** —— 在 Linux 上必须自己再跑一次 `CheckSanity.sh`。
- `InspectCode` 脚本用 `--no-build` 跑，**必须先构建**（第 2 节的 `dotnet build -c Debug osu.Desktop.slnf`），否则找不到程序集。
- 报告经 `dotnet nvika parsereport --treatwarningsaserrors` 汇总 —— 这里 InspectCode 的 warning **等同 error**，脚本退出码非 0 就是没过。脚本自带 `dotnet tool restore`（工具版本见 `.config/dotnet-tools.json`），首次运行需要联网拉取工具。
- 改动很小时至少跑 `CheckSanity.sh`；碰到公共 API、可空性、性能写法、分析器规则时，把 `InspectCode` 一起跑掉再提交。

### 用户可见字符串（本地化）

本地化由私有资源仓库 `g0v0-resources-2` 里的 **k=v 表**驱动，resx 在构建时生成，不再手写：

| 文件 | 内容 | 谁来改 |
|---|---|---|
| 本仓库 `*Strings.cs`（`osu.Game/Localisation/` 及规则集子目录） | key、英文原文（也是运行时 fallback）、`prefix` 命名空间 | 手写 |
| `g0v0-resources-2/g0v0.Game.Resources/Localisation/en.lang` | 从代码扫描出的全部英文，`[prefix]` 分节 | **只由扫描器生成** |
| 同目录 `zh.lang`、`zh-Hant.lang` | 译文 | 手写 |
| `obj/.../GeneratedLocalisation/**/*.resx` | `Localisation.targets` 在构建时从 `.lang` 生成 | 不入库 |

格式见 `g0v0-resources-2/tools/localisation/langfile.py`：`[完整 prefix]` 一节，`key=value`，值里用 `
` `	` `\` 转义。

流程：

1. **改类**。按现有模式加 `getKey(@"snake_case_key")` + 英文原文（key 必须 snake_case，CI 规则 L10N007）。
   **新的 GooGuTeam 文案放进 `prefix` 为 `g0v0.Game.Resources.Localisation.*` 的类**。`en.lang` 的所有节都会被构建进
   `g0v0.Game.Resources`，`ResourceManagerLocalisationStore` 对任何 prefix 都先查它：上游 `osu.Game.Resources.*`
   节一旦在 res2 有译文就用它，没译到的 key 回退到代码里的英文原文（游戏已不再引用 CC-BY-NC 的 `g0v0-resources`）。
2. **重新扫描**（在 `g0v0-resources-2` 下）：
   ```bash
   python -I tools/localisation/scan_strings.py ../g0v0 g0v0.Game.Resources/Localisation/en.lang
   ```
3. **补译文**。在 `zh.lang`（必须）和 `zh-Hant.lang`（有把握就补）对应 `[prefix]` 节里加同名 key。
   双语是硬要求；上游 Crowdin 维护的其他语言是 NC 内容，**不要**导入。
   其他语言可以用 `tools/localisation/translate.py` 机翻：先 `estimate` 看费用，`run` 写进
   `Localisation/.pending/`，`review`（或 `review --list` + `set`）人工抽检，最后 `apply` 合入 `<culture>.lang`。
   机翻结果不经 `apply` 不会进入构建。
4. **自查**：
   ```bash
   python -I tools/localisation/check_lang.py g0v0.Game.Resources/Localisation --code ../g0v0
   ```
   报告缺译、过期 key、`{0}` 占位符不一致，以及 `en.lang` 是否落后于代码。
5. **构建**即生成 resx（`dotnet build` 资源项目或游戏都会触发）；私有资源随 `g0v0.Game.Resources` 包发布。

### 测试

NUnit 4 + `osu.Framework` 的 `TestScene`：可视化测试放 `osu.Game.Tests/Visual/**`，纯逻辑测试放 `osu.Game.Tests/NonVisual/**`。fork 的破坏性改动使部分上游测试被 `[Ignore]`，恢复前先搞清楚原因（`git log` 里搜相关提交）。

---

## 4. 同步上游（例行操作，最容易踩坑）

1. `git fetch upstream`，把 `upstream/master` 合并进 `v2`；解冲突时**顺手丢弃品牌字符串**比事后清理省事。
2. framework 单独同步：在 `g0v0-framework` 合并其上游；客户端需要新的 framework API 时，先发布 `g0v0.Framework` 新包，再更新 `Directory.Build.props` 的 `G0V0FrameworkVersion`（见第 2 节「依赖仓库与编译」）。
3. 合并后检查 `.github/workflows/*.yml` 与 `.github/actions/*.sh` 中的 `dotnet-version` / `--framework`（例如 `net8.0-*` → `net10.0-*`）是否与 `global.json`、csproj 对齐 —— 不对齐会直接让 CI 构建失败（历史上发生过）。
4. 确认 `G0V0FrameworkVersion` 指向的 `g0v0.Framework` 已在 nuget.org 上发布，并且 `-p:G0V0SourceBuild=false` 能编译通过（CI 与发布都只用包）。
5. 同步**前**先打一个基线标签（如 `sync-baseline-YYYYMMDD`）再动手，方便 diff 与商标扫描；历史遗留的 `backup/*` 标签已在 2026-09 清理，`trademark-check` 会退回到 `git merge-base HEAD upstream/master`。

---

## 5. 品牌与商标（硬性规则）

> **删除 / 重命名任何 osu!、ppy 商标内容之前，必须先获得人类确认。**

这个 fork 以 **g0v0!** 名义发布，不能把上游品牌呈现为自己的；但许可证要求的署名必须保留。

- 流程、报告模板与只读检测脚本都在 `.agents/skills/trademark-check/`：
  - `SKILL.md` —— 何时使用、clean/keep 对照表、报告格式；
  - `scripts/detect.sh` —— 只读检测，支持 `--base <ref>`、`--incoming`；
  - `references/known-outstanding.md` —— 已分类的既有项，避免重复上报。
- 触发时机：从上游同步后、更新并发布资源包后、打 `v*-g0v0` 发布标签前、新增用户可见字符串或图片素材时。
- 口径速记 —— **要清理**：用户可见的 `osu!` 字样、吉祥物 / logo / 宣传素材、商业字体、上游推广与联系链接；**要保留**：MIT 版权头、NuGet 包名 `ppy.osu.Framework.*` / 本 fork 自己的 `g0v0.Framework`、`g0v0.Game.Resources`、`osu.Game.*` 命名空间与类型名、`.osu` 格式以及 `osu!stable` / `osu!direct` 这类 nominative 用法。
- 产出永远是「清单 + 建议 + 提问」，拿到明确范围后才动文件。

---

## 6. Fork 改动分布（代码地图）

| 功能 | 主要位置 |
|---|---|
| 生产端点（`lazer.g0v0.top`） | `osu.Game/Online/ProductionEndpointConfiguration.cs`、`DevelopmentEndpointConfiguration.cs` |
| 自定义 API 服务器设置 | `osu.Game/OsuGameBase.cs`、`osu.Game/Configuration/OsuConfigManager.cs`、`osu.Game/Online/TrustedDomainOnlineStore.cs`、`osu.Game/Overlays/Settings/Sections/Online/ContentDownloadSettings.cs` |
| 规则集哈希校验 | `osu.Game/Rulesets/RulesetHashCache.cs`、`osu.Game/Online/API/APIAccess.cs`、`osu.Game/Online/HubClientConnector.cs`、`osu.Game/Screens/Play/{SubmittingPlayer,SoloPlayer,RoomSubmittingPlayer}.cs` |
| Relax / Autopilot | `osu.Game/Rulesets/Mods/ModRelax.cs`、`osu.Game.Rulesets.Osu/Difficulty/Skills/Relax.cs`、`osu.Game.Rulesets.Osu/Difficulty/Evaluators/Relax{Aim,Rhythm}Evaluator.cs` |
| 更新源（GooGuTeam/g0v0，双通道 g0v0/robin） | `osu.Game/Updater/{MobileUpdateNotifier,NoActionUpdateManager}.cs`（查 `GooGuTeam/g0v0` Releases），桌面侧用 Velopack（`osu.Desktop`） |
| 错误上报 | `osu.Game/Utils/SentryLogger.cs`（仅当连接的是 g0v0.top 时启用） |
| 程序名 / 图标 | `osu.Desktop/osu.Desktop.csproj`（`AssemblyName` = `g0v0!`） |
| 奖章素材与新增奖章 | `osu.Game/Users/Medal.cs`（`lazer-data.g0v0.top`）、`osu.Game/Medals/Awarders/` |

改到 `g0v0-framework` / `g0v0-veldrid` / `g0v0-resources-2` 时，记住它们是要单独提交推送、单独发布的另一个仓库；本地默认按源码引用，但 CI 与发布只用已发布的包（第 2 节「依赖仓库与编译」）。

---

## 7. CI 与发布

- `.github/workflows/ci.yml`：`inspect-code`（构建 + CheckSanity + InspectCode）、`test`（Windows/Linux × 两种线程模型，120 分钟超时）、`build-only-android` 等。
- 主仓库 `.github/workflows/release.yml`：
  - **完整发布**：`v*-g0v0` 标签（如 `v2026.913.1-g0v0`，稳定通道）或 `v*-robin` 标签（如 `v2026.1013.0-robin`，不稳定通道，GitHub Release 会标记为 prerelease）触发全平台构建 + NuGet + GitHub Release。双通道的实现与上游 lazer/tachyon 同构：通道编码进版本后缀，Velopack nupkg 版本带 `-g0v0`/`-robin` 后缀。NuGet 任务发布 `g0v0.osu.Game` 和全部 ruleset（`Osu` / `Catch` / `Mania` / `Taiko`），依赖按 `G0V0FrameworkVersion` 引用已发布的 `g0v0.Framework`。
  - **仅 NuGet / 不重跑平台构建**：`v*-g0v0-nuget-only` 标签（如 `v2026.913.2-g0v0-nuget-only`）只跑 `version` 和 `nuget` 两个 job，**不跑平台构建、不创建 GitHub Release**。版本号同样取 tag 中的数字（仍要取下一个可用版本号）。
- **推送标签时只推 `-g0v0` 的发布标签。** 绝不要用 `git push --tags`：本地约 930 个标签里绝大多数是随 `upstream` 一起 fetch 下来的上游历史标签，一条命令就会把它们全部推到 `origin`。始终用显式标签名：
  ```bash
  git tag -l 'v*-g0v0*'                 # 本仓库自己的发布标签（含 -nuget-only）
  git push origin v2026.913.2-g0v0              # 完整发布：只推这一个
  git push origin v2026.913.2-g0v0-nuget-only   # 仅 NuGet：只推这一个
  ```
  推错标签既不会触发 release 构建，又会污染 `origin` 的标签空间（`origin` 目前只有 8 个 `v*-g0v0` 标签，保持这样）。
- 依赖与 Actions 版本由 Dependabot 维护（`.github/dependabot.yml`）。
- 打标签、推送远端、发布这类对外可见且不可逆的动作，先问人。

---

## 8. 提交与协作

- 提交信息沿用上游风格：祈使句、首字母大写、句末不加句号，例如 `Fix code sanity failures`；来自上游的提交保持原样并保留 `(#PR号)`，便于对账。
- 新分支从 `v2` 切出，PR 提到 `GooGuTeam/g0v0`。
- 大范围重格式化提交要记入 `.git-blame-ignore-revs`，避免污染 blame。

---

## 9. 代理工作方式

- **用户要改动或设计 UI 时（外观、布局、配色、间距、动效、对齐与 stable 一致等），必须先加载 `.agents/skills/ui-design/` 技能并按其流程做**：用离屏预览器截「改前 / 改后」图对比，不凭读布局代码下结论，也不打开可见的游戏窗口。
- 改完先跑 `bash CheckSanity.sh <改动目录>`，涉及公共 API 或分析器规则时再加 `bash InspectCode.sh`（Windows 用 `./InspectCode.ps1`），然后跑与改动相关的测试项目，不要动辄全量。
- 判断某处差异是不是「fork 有意为之」时，查 `git log`、同步基线标签、`.agents/skills/trademark-check/references/known-outstanding.md`，别凭感觉改回去。
- 碰到用户可见文案，按第 3 节「用户可见字符串」改类、重新扫描 `en.lang`、补 `zh.lang`，再跑 `check_lang.py`；`g0v0-resources-2` 没 clone 就直接问用户要路径，别跳过、也别自己往本仓库里 clone。
- 上游大版本升级后，优先核对 `global.json`、csproj 的 `TargetFramework` 与 CI 里的 SDK / framework 版本三者一致。
