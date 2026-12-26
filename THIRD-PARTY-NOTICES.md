# 第三方组件与许可声明

本文件汇总 RePKG Studio 使用的第三方软件、工具和资源及其许可信息。

本项目的原创部分采用 **MIT + NO CLAUDE License (MITNC-1.0)**，详见 [LICENSE](LICENSE)。该许可证仅适用于本项目原创部分，不改变下列任何第三方组件各自的许可条件。凡第三方组件自身许可要求保留版权声明或许可文本的，均以本文件保留的内容为准。

## 1. 随软件分发的组件

### WPF-UI 4.3.0

- **组件**：WPF-UI（`Wpf.Ui.dll`、`Wpf.Ui.Abstractions.dll`）
- **用途**：为 WPF 应用提供 Fluent 风格控件、图标和主题
- **许可**：MIT License
- **版权**：Copyright (C) 2021-2026 Leszek Pomianowski and WPF UI Contributors
- **项目地址**：<https://github.com/lepoco/wpfui>
- **许可文本**：见本文件末尾的 MIT License 全文

WPF-UI 以未修改的 NuGet 程序集形式随框架依赖发布目录和安装包分发。

## 2. 由系统提供或被引用的运行环境

### .NET 8 及更高版本 Desktop Runtime（含 WPF）

- **组件**：.NET Desktop Runtime / Windows Desktop Runtime、WPF
- **许可**：MIT License
- **版权**：Copyright (c) .NET Foundation and Contributors
- **项目地址**：<https://github.com/dotnet/runtime>（许可文本：<https://github.com/dotnet/runtime/blob/main/LICENSE.TXT>）

RePKG Studio 不捆绑 .NET 运行时。程序启动时由已安装的 .NET 宿主从本机选择兼容的 Desktop Runtime（需要 8.0 或更高版本）；如果本机没有安装，安装向导可以调用 Microsoft 官方下载地址获取并启动 .NET 8 Desktop Runtime 安装程序，此时适用 Microsoft 的软件许可条款。

## 3. 仅在构建或开发时使用的工具

### Inno Setup 6

- **用途**：生成 Windows 安装程序
- **是否随软件分发**：否（仅用于构建）
- **许可**：Inno Setup License
- **版权**：Copyright (C) 1997-2026 Jordan Russell；Portions Copyright (C) 2000-2026 Martijn Laan
- **项目地址**：<https://jrsoftware.org/isinfo.php>

### Inno Setup 简体中文翻译（`installer/ChineseSimplified.isl`）

- **用途**：安装向导的简体中文界面语言文件
- **许可**：MIT License
- **来源**：<https://github.com/kira-96/Inno-Setup-Chinese-Simplified-Translation>
- **维护者**：Zhenghan Yang (Kira)
- **版权**：Copyright (c) 2019 - 2020 kirakira
- **许可说明**：该翻译项目仓库采用 MIT License；语言文件头部标注“Translation based on network resource”。原文件头部注释已完整保留，未作改动。

### Pillow（PIL）

- **用途**：仅 `scripts/gen_assets.py` 在生成项目图标时使用
- **是否随软件分发**：否
- **许可**：HPND License（Historical Permission Notice and Disclaimer）
- **项目地址**：<https://python-pillow.org/>

### .NET SDK 与 xUnit

- **用途**：仅用于构建、单元测试和集成测试
- **是否随软件分发**：否
- **许可**：.NET SDK 采用 MIT License；xUnit 采用 Apache License 2.0

## 4. 由用户自行提供的外部工具

以下工具不是 RePKG Studio 的一部分，**不随本项目分发，也不会被本项目自动下载**。用户需要自行从官方渠道获取并遵守其许可条件。

### RePKG

- **用途**：解包 Wallpaper Engine 的 `.pkg` 文件并转换贴图
- **许可**：以 RePKG 上游项目为准
- **项目地址**：<https://github.com/notscuffed/repkg>

### FFmpeg

- **用途**：可选；在导出视频贴图的静态帧时调用
- **许可**：FFmpeg 本身的许可取决于具体构建，可能为 LGPL 或 GPL 等；请参阅 <https://ffmpeg.org/legal.html>
- **项目地址**：<https://ffmpeg.org/>

## 5. 开源许可文本

### MIT License

以下文本适用于 WPF-UI 以及 `installer/ChineseSimplified.isl` 对应的翻译项目（各自版权人见上文）：

```text
MIT License

Copyright (c) <year> <copyright holders>

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
