# RePKG Studio

RePKG Studio 是一款面向 Windows 的 Wallpaper Engine 场景壁纸资源提取工具。它不重新实现解包算法，而是调用你本机已有的 [RePKG](https://github.com/notscuffed/repkg) 解包 `.pkg`，再以 Fluent 风格的桌面界面完成扫描、封面匹配、提取、分类预览和产物管理。

软件本身**不包含** RePKG、FFmpeg、.NET 运行时，也不包含任何壁纸素材。所有 `.pkg` 文件和提取产物都留在你的电脑上。

> **非官方声明**：RePKG Studio 是第三方工具，与 RePKG、Wallpaper Engine、Valve、Anthropic 均无关联或背书关系。请仅提取你有权使用的内容，不要重新分发他人的壁纸或创意工坊资源。

## 功能特性

- **外部工具调用**：可指定已有的 `RePKG.exe`，支持自动查找与版本验证；只通过显式路径和参数调用，不修改 RePKG 所在目录。
- **壁纸库扫描**：指定源文件夹后自动识别其中的 `.pkg` 文件，读取相邻 `project.json` 的项目标题、类型和工坊 ID，并支持包含子文件夹扫描。
- **封面匹配**：自动查找 `project.json` 指定的预览图、`preview.*`、`cover.*`；支持为任意壁纸手动选择封面。
- **选中即提取**：开启后，在首页选中尚未提取的壁纸就会自动调用 RePKG；也可以手动点击「提取静态图」或「重新提取」。
- **分类展示**：产物按图片贴图、场景配置、材质、模型、着色器、粒子与特效、视频、原始 TEX、其他分类展示，支持缩略图与文本内容预览。
- **视频贴图补充处理**：对 RePKG 只导出 `.tex` 的视频贴图，自动提取内嵌的 MP4 / MOV 视频；本机有 FFmpeg 时可进一步截取静态帧。
- **可取消、可恢复的提取**：提取在临时目录中进行，成功后整体替换；取消或失败不会破坏上一次的产物。
- **安全清理**：首页可为当前壁纸一键清除提取产物，默认显示二次确认，可在设置中关闭确认。
- **独立的设置页**：RePKG、FFmpeg、源文件夹、输出目录、Steam 工坊检测、主题、运行时检测等统一放在设置页，首页只保留壁纸库与提取工作区。
- **Fluent 界面**：基于 WPF 与 WPF-UI，支持深色、浅色和跟随系统主题，适配高 DPI。
- **易于维护**：核心逻辑与界面分离，解包、扫描、分类、检测、清理等逻辑均有自动化测试覆盖。

## 系统要求

| 项目 | 要求 |
|---|---|
| 操作系统 | Windows 10 / 11（x64） |
| 运行时 | .NET 8 或更高版本的 Desktop Runtime（x64），不随软件捆绑 |
| RePKG | 0.4.0 或兼容版本（Windows x64），需自行准备 |
| FFmpeg | 可选，仅在需要把视频贴图截取为静态帧时使用 |
| 磁盘空间 | 视 `.pkg` 大小及提取产物而定 |

关于 .NET 运行时：

- 软件采用**框架依赖**发布，安装包约 4 MB。程序启动时由 .NET 宿主自动选择本机已安装的兼容桌面运行时；项目设置了 `RollForward=LatestMajor`，因此安装了 .NET 8、9、10 等桌面运行时都可以直接运行。
- 设置页的「数据与运行时」会显示当前使用的运行时版本，以及本机检测到的、满足最低要求（.NET 8）的桌面运行时列表。
- **不提供**内置运行时的自包含或便携打包版本。

## 下载与安装

请从本仓库的 **Releases** 页面下载最新安装包，文件名形如 `RePKG-Studio-Setup-<版本>.exe`。

1. 运行安装包。默认按当前用户安装到 `%LOCALAPPDATA%\Programs\RePKG Studio`，无需管理员权限。
2. 安装程序会先检查本机是否已安装 .NET 8 或更高版本的 Desktop Runtime：
   - 已安装：直接继续安装。
   - 未安装：会提供三个选项——**是**：从 Microsoft 官方地址下载 .NET 8 Desktop Runtime 并启动其安装程序，完成后继续；**否**：只安装 RePKG Studio，稍后自行安装运行时；**取消**：退出安装。
3. 安装完成后即可从开始菜单或桌面快捷方式启动。

补充说明：

- 快捷安装下载的是 Microsoft 官方 .NET 8 Desktop Runtime（x64），下载后会校验 SHA-512。
- 静默安装（`/VERYSILENT`）不会弹出运行时选择框；如果本机缺少运行时，安装程序会以便于脚本识别的非零退出码结束，请先部署运行时再静默安装。
- 升级时安装程序会沿用旧的安装目录，并保留 `data\` 与 `output\` 数据。
- 卸载程序不会删除 `data\` 和 `output\`，如需彻底清理请手动删除安装目录。

## 使用指南

### 1. 首次配置（设置页）

首次启动时，软件会尝试自动定位 RePKG、Steam 工坊目录、FFmpeg 和默认输出目录；如果某些项目没有找到，请打开顶部的「设置」逐项确认。所有更改都会自动保存。

- **提取工具**
  - RePKG：点击「选择 RePKG」指定已有的 `RePKG.exe`，或使用「自动检测」；「验证」会运行 `RePKG --version` 并显示版本。
  - FFmpeg（可选）：可留空由软件自动查找 PATH、软件目录及常见安装位置；也可以手动指定或自动检测。
  - 导出视频贴图时截取静帧：默认开启。关闭后，视频贴图只导出内嵌视频与原 TEX，不调用 FFmpeg，也不会提示缺少 FFmpeg。
- **壁纸来源与输出位置**
  - 源文件夹：包含 `.pkg` 的目录。点击「检测 Steam」可读取 Steam 库配置，自动填入 Wallpaper Engine 的工坊目录。
  - 包含子文件夹：订阅了多个壁纸或需要递归扫描时保持开启。创意工坊目录通常需要开启。
  - 输出文件夹：提取产物保存位置，默认为 `<软件目录>\output`；可修改，也可一键「恢复默认」。
- **外观与行为**
  - 界面主题：跟随系统、浅色或深色。
  - 选中壁纸后自动提取静态图：默认开启；关闭后只在点击「提取静态图」时调用 RePKG。
  - 清除产物前显示二次确认：默认开启；关闭后点击「清除产物」会立即删除当前壁纸的提取目录，请谨慎使用。
- **数据与运行时**
  - 显示软件目录、数据目录、输出目录，并可打开或复制路径。
  - 显示当前使用的 .NET Desktop Runtime 和本机检测到的兼容运行时。

### 2. 首页工作流

1. 点击「扫描」重新扫描源文件夹（快捷键 `F5`）。
2. 在左侧壁纸库搜索标题、工坊 ID 或 PKG 文件名，按「全部 / 壁纸引擎 / 场景 / 待提取 / 已提取」筛选并排序。
3. 选中一张壁纸，右侧会显示封面、标题、类型、工坊 ID、PKG 路径和提取状态。
   - 如果已开启自动提取，选中尚未提取或源文件已变更的壁纸时会立即开始提取。
   - 也可以点击「提取静态图」手动触发。
4. 提取完成后，下方「提取产物」区域显示类别计数与产物列表：
   - 选中文件即可在右侧预览图片、文本或视频静态帧/缩略图。
   - 「打开文件」「在文件夹中显示」「复制路径」对应当前选中的产物。
5. 其他常用操作：
   - 「重新提取」：强制重新解包当前壁纸；提取期间可点击「取消提取」。
   - 「打开输出文件夹」：打开当前壁纸的产物目录；若系统资源管理器被安全软件拦截，会自动改用软件内置的文件夹浏览器。
   - 「选择封面」/「恢复自动封面」：手动指定封面图片或清除手动封面。
   - 「工坊页面」：在浏览器中打开壁纸的创意工坊页面（仅当 PKG 位于工坊目录结构中时可用）。
   - 「清除产物」：删除当前壁纸的提取产物目录（默认需二次确认）。

### 3. 产物分类

| 分类 | 包含内容 |
|---|---|
| 图片贴图 | RePKG 转换出的 PNG / JPG / WebP 等图片，以及视频贴图截取的静态帧 |
| 场景配置 | `scene.json` 等场景相关 JSON |
| 材质 | `materials/` 及相关材质 JSON |
| 模型 | `models/` 及相关模型 JSON |
| 着色器 | `.vert`、`.frag` 等着色器文件 |
| 粒子与特效 | 粒子预设、特效配置与相关资源 |
| 视频 | 从视频贴图提取出的 `.mp4` / `.mov` |
| 原始 TEX | RePKG 保留的原始 `.tex` 文件 |
| 其他 | 未归入以上类别的文件，如字体、说明文本等 |

## 视频贴图与 FFmpeg

部分壁纸使用“视频贴图”：场景中的画面由一段内嵌视频驱动，而不是普通静态贴图。RePKG 0.4.0 默认只会把这类贴图写成 `.tex`，因此刚提取完可能看不到对应的静态图片。RePKG Studio 会在 RePKG 提取完成后自动做补充处理：

1. 扫描本次新生成的视频类 `.tex`（TEXB0004 / QuickTime 等）。
2. 提取其中的内嵌视频：QuickTime 容器保存为 `.mov`，MP4 等容器保存为 `.mp4`，可在产物「视频」分类中找到。
3. 如果开启了「导出视频贴图时截取静帧」且本机有可用的 FFmpeg，则截取视频第 1 秒处的画面（不足 1 秒时取首帧）保存为 `*_still.jpg`，并显示在「图片贴图」分类中作为主图。
4. 如果没有 FFmpeg，仍会导出视频文件并提示安装或指定 FFmpeg；关闭静帧开关后则完全跳过 FFmpeg 检查。

> 即使成功提取出视频或静态帧，产出的文件仍然是**资源素材**，不是可以直接运行的 Wallpaper Engine 壁纸工程。动态壁纸的实际观感还取决于场景、着色器、粒子、特效和 Wallpaper Engine 的运行时渲染。

## 数据与隐私

- 所有设置、提取和预览都在本机完成；软件没有遥测、统计上报或账号系统。
- 软件不会上传 `.pkg` 文件、提取产物、封面或任何个人信息。
- 软件自身只会在以下情况访问网络：
  1. 安装向导在你选择“是”时从 Microsoft 官方地址下载 .NET Desktop Runtime；
  2. 你点击「工坊页面」时在浏览器中打开链接。
- RePKG、FFmpeg 由你自行提供，软件只调用它们，不修改其所在目录；软件不会自动下载 RePKG 或 FFmpeg。

### 本地文件布局

```text
<软件目录>\
├─ RePkgStudio.exe
├─ data\
│  ├─ settings.json              软件设置（含 .bak 备份）
│  ├─ cover-overrides.json       手动封面匹配
│  └─ logs\app.log               运行与提取日志
└─ output\
   └─ <壁纸标题> [工坊ID 或短哈希]\
      ├─ .repkgstudio.json       本软件生成的提取清单
      ├─ scene.json / materials\ / models\ / ...
      └─ ...
```

- 源 `.pkg` 的标题变化或路径冲突时会自动生成不重复的目录名。
- 每个产物目录中的 `.repkgstudio.json` 记录了源 PKG 路径、大小、修改时间、RePKG 版本和主图等信息，用于判断产物是否过期。
- 卸载软件或升级不会删除 `data\` 与 `output\`。
- 如果曾使用旧版本（数据在 `%LOCALAPPDATA%\RePkgStudio`，默认输出在“图片”文件夹下的 `RePKG Studio`），新版首次启动时会自动迁移到软件目录；遇到冲突会保留双方文件并提示，不覆盖已有产物。曾手动修改过的自定义输出路径保持不变。

### 隔离运行（开发与测试）

以下环境变量可用于开发、自动化测试或隔离运行，普通使用无需设置：

| 环境变量 | 作用 |
|---|---|
| `REPKGSTUDIO_BASE_DIR` | 覆盖软件基准目录，影响默认 `data\` 与 `output\` 位置 |
| `REPKGSTUDIO_DATA_DIR` | 单独指定数据目录 |
| `REPKGSTUDIO_SKIP_LEGACY_MIGRATION` | 设为 `1` 时跳过旧版本数据迁移 |
| `REPKGSTUDIO_TEST_REPKG` | 集成测试使用的 RePKG.exe 路径 |
| `REPKGSTUDIO_TEST_PKG` | 集成测试使用的 `.pkg` 路径 |

## 构建与开发

### 环境准备

- Windows 10 / 11 x64
- .NET SDK 8.0 或更高
- [Inno Setup 6](https://jrsoftware.org/isdl.php)（仅生成安装包时需要，需可在 PATH 或默认安装位置找到 `ISCC.exe`）

### 常用命令

```powershell
# 还原并构建整个解决方案（Debug）
dotnet build RePkgStudio.sln

# Release 构建
dotnet build RePkgStudio.sln -c Release

# 运行自动化测试（xUnit）
dotnet test tests\RePkgStudio.Core.Tests\RePkgStudio.Core.Tests.csproj -c Release

# 如果当前终端（如受限沙箱）无法运行 testhost，可使用仓库自带的轻量测试运行器
dotnet build tests\RePkgStudio.TestRunner\RePkgStudio.TestRunner.csproj -c Release
dotnet tests\RePkgStudio.TestRunner\bin\Release\net8.0-windows\RePkgStudio.TestRunner.dll

# 一键测试、发布并生成安装包
.\scripts\build-release.ps1

# 跳过测试或仅生成发布目录
.\scripts\build-release.ps1 -SkipTests
.\scripts\build-release.ps1 -SkipInstaller
```

发布流程会在 `artifacts\` 下生成（该目录已加入 `.gitignore`）：

- `artifacts\publish\framework\win-x64\RePkgStudio.exe`：框架依赖的发布目录（约 7 MB，主程序约 220 KB）
- `artifacts\installer\RePKG-Studio-Setup-<版本>.exe`：Windows 安装包（约 4 MB）

两个产物都**不包含** .NET 运行时、RePKG 或 FFmpeg。

### 测试说明

- 目前共有 48 个自动化测试，覆盖扫描、封面匹配、输出分类、清单存储、路径安全、输出清理、设置存储、视频贴图提取、运行时检测以及基于本机 RePKG 的集成测试。
- 集成测试默认尝试查找常见的本机 RePKG 与示例 `.pkg`，找不到时会自动跳过，不影响其余单元测试；可通过 `REPKGSTUDIO_TEST_REPKG` 与 `REPKGSTUDIO_TEST_PKG` 指定。
- 测试产生的临时目录位于仓库根目录的 `.test-data\`，已被忽略，可随时删除。
- 建议在普通 PowerShell 终端运行测试；部分受限沙箱环境禁止 `testhost` 创建子进程，此时使用上面的 TestRunner 命令。

## 项目结构

```text
RePkgStudio/
├─ LICENSE                         MIT + NO CLAUDE License (MITNC-1.0)
├─ THIRD-PARTY-NOTICES.md          第三方组件与许可声明
├─ README.md
├─ RePkgStudio.sln
├─ docs/
│  └─ logo-preview.png             应用图标预览（由 scripts/gen_assets.py 生成）
├─ installer/
│  ├─ RePkgStudio.iss              Inno Setup 安装脚本（运行时检测与快捷安装）
│  └─ ChineseSimplified.isl        安装向导简体中文翻译（MIT）
├─ scripts/
│  ├─ build-release.ps1            测试、发布、打包脚本
│  └─ gen_assets.py                图标生成脚本（开发用，依赖 Pillow）
├─ src/
│  ├─ RePkgStudio.Core/            与界面无关的核心库
│  │  ├─ Models/                   设置、壁纸、提取、产物清单等模型
│  │  └─ Services/                 扫描、封面、分类、RePKG 调用、提取、视频贴图、
│  │                               输出清理、运行时检测、路径与设置存储
│  └─ RePkgStudio.App/             WPF 界面（MVVM）
│     ├─ Views/                    首页、设置页、确认对话框、内置文件夹浏览器
│     ├─ ViewModels/               主视图模型与条目视图模型
│     ├─ Services/                 对话框、系统外壳调用
│     ├─ Infrastructure/           命令、通知基类、转换器
│     └─ Assets/                   图标与资源
└─ tests/
   ├─ RePkgStudio.Core.Tests/      xUnit 测试项目
   └─ RePkgStudio.TestRunner/      轻量反射测试运行器（兼容受限终端）
```

## 设计与实现要点

- **严格的工具边界**：RePKG 调用只通过 `ArgumentList` 构造显式参数，校验输出目录位于受管输出根目录内；禁止 RePKG 读取任意本地文件（不使用其 `-s` / `-i` 等文件输入参数）。
- **可恢复的提取事务**：先在输出目录旁的临时目录提取，完整成功后再替换旧目录；替换失败时恢复旧目录，取消或失败会终止子进程并清理临时目录。RePKG 输出结尾可能滞后于进程退出，文件清单会在目录改名后从最终目录重新收集，并带短暂重试。
- **数据驱动的分类**：`OutputClassifier` 根据相对路径与扩展名归类，并优先使用清单中的主图信息；新增文件类别只需扩展分类表。
- **产物清理安全**：`OutputCleaner` 会校验目标严格位于受管输出根目录内，拒绝删除输出根目录本身、源文件目录或符号链接/junction 异常路径。
- **运行时与外壳容错**：启动时解析本机兼容运行时列表；打开资源管理器被安全软件拦截时，改用内置文件夹浏览器，不降低软件可用性。
- **设置集中管理**：`SettingsStore` 负责校验、规范化路径并维护 `.bak` 备份；所有设置变更自动保存并记录日志。

## 已知限制

- 仅支持 Windows x64。
- RePKG 与 FFmpeg 需要用户自行提供，软件不附带、不自动下载。
- 提取结果是资源文件集合，不等同于可运行的壁纸工程；动态效果依赖 Wallpaper Engine 本身的渲染。
- GIF 封面和动画 WebP 在缩略图中只显示首帧。
- 大文本预览只显示前 8000 个字符。
- 仅识别 `.pkg` 文件；没有 `scene.pkg` 的壁纸类型（如纯视频、网页壁纸）也会出现在列表中，但可能没有可显示的场景产物。
- 手动封面匹配与旧版数据迁移依赖本地文件；若旧封面路径已失效，需要重新选择封面。
- 在极少数安全软件拦截系统外壳调用的环境中，「在文件夹中显示」可能无法打开资源管理器；可使用「打开输出文件夹」的内置浏览器或「复制路径」。

## 常见问题

**Q：启动时提示缺少 .NET 运行时怎么办？**
安装 [.NET 8 Desktop Runtime（x64）](https://dotnet.microsoft.com/download/dotnet/8.0) 或更高版本的桌面运行时；也可以重新运行安装包，在提示时选择从 Microsoft 官方地址快捷安装。

**Q：为什么安装包只有约 4 MB？**
安装包不包含 .NET 运行时，也不包含 RePKG 和 FFmpeg。桌面运行时由系统提供；RePKG 与 FFmpeg 由用户自行准备。

**Q：「验证」提示找不到 RePKG 或版本校验失败？**
请在设置页重新指定 `RePKG.exe` 的完整路径，确认文件确实存在且可以正常运行 `RePKG.exe --version`。本软件只调用可执行文件，不内置兼容层。

**Q：为什么扫描不到壁纸？**
确认源文件夹选对，并检查是否开启「包含子文件夹」。软件只把 `.pkg` 文件列为壁纸项目；只包含 `.mp4` 或网页文件、没有 `.pkg` 的创意工坊项不会被列出。

**Q：视频贴图壁纸提取后没有静态图？**
请查看产物中的「视频」分类。若开启了截取静帧但本机没有 FFmpeg，软件会给出提示；可在设置页指定 FFmpeg 或点击「重新提取」。关闭静帧开关时只导出视频，不会生成静态帧。

**Q：点击「打开输出文件夹」或「在文件夹中显示」没有反应？**
如果系统资源管理器调用被安全软件拦截，「打开输出文件夹」会改用软件内置的文件夹浏览器，你可以在其中浏览目录、复制所选路径；「在文件夹中显示」依赖系统外壳，被拦截时请改用前一种方式。

**Q：如何删除某个壁纸的提取产物？**
在首页选中该壁纸，点击「清除产物」。默认会弹出确认框并显示将要删除的目录；确认后只删除该壁纸的产物目录，不影响源 PKG、封面匹配和其他壁纸的产物。如果关闭了设置中的二次确认，点击后会立即删除，请谨慎操作。

**Q：如何把设置和产物完全放在别处？**
在设置页修改输出文件夹即可；源文件夹也可以指向任意包含 `.pkg` 的目录。开发或自动化场景可使用「隔离运行」一节中的环境变量。

**Q：升级或卸载会删除我的设置和产物吗？**
不会。`data\` 与 `output\` 位于软件目录下，但在升级和卸载时会被保留；需要彻底清理时请手动删除安装目录。

## 许可证

本项目原创部分采用 **MIT + NO CLAUDE License (MITNC-1.0)**：

- SPDX 标识：`LicenseRef-MITNC-1.0`
- 完整许可文本：[LICENSE](LICENSE)
- 文本来源：[the-shop/mitnc — MITNC-1.0](https://github.com/the-shop/mitnc/blob/main/versions/MITNC-1.0/LICENSE)

该许可证以 MIT License 为基础，增加了针对 Anthropic, PBC 及其关联方的排除条款（不向其授予使用、复制、训练、评估等权利），并要求副本和衍生作品继续受该排除条款约束。**这是一份自定义的 source-available 许可证，不是 OSI 认证的开源许可证**；如果你需要标准的开源许可，请勿直接套用本项目许可证。

第三方组件不适用本项目的许可证，各自保留原有许可：WPF-UI 采用 MIT License，Inno Setup 及其简体中文翻译、仅在开发时使用的 Pillow 等详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。RePKG 与 FFmpeg 由用户自行提供，其许可与合规责任以各自上游为准。

感谢 RePKG、WPF-UI、Inno Setup 及其中文翻译项目的作者与维护者。

## 免责声明

本项目按“现状”提供，不附带任何明示或默示担保。使用本工具提取、保存或使用任何资源前，请确认你拥有相应权利并遵守 Wallpaper Engine、Steam 创意工坊及内容作者的相关条款。因使用本软件产生的任何纠纷或损失，由使用者自行承担。
