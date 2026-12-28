# Kinetik Notes 简体中文版

[English](README.md) · **简体中文**

> **社区维护版本说明**：本项目是 [WastedDesigner/KinetikNotes](https://github.com/WastedDesigner/KinetikNotes) 的社区维护分支，增加了完整的简体中文界面、中文安装程序与中文文档。**它不是上游官方发行版**；原项目的品牌、作者署名与版权归原作者所有。

## 项目介绍

Kinetik Notes 是一款免费、开源的 Windows 10 / 11 桌面便签应用。每张便签都是你指定文件夹中的一个 Markdown 文件，每张便签都是独立的小窗口，可以自由拖动、吸附对齐、折叠、置顶、锁定、设置提醒，或关联到某个应用 / 网页窗口后仅在对应窗口位于前台时显示。

它无需账号、没有云端依赖，也没有遥测。你可以直接把它指向 Obsidian 笔记库，便签会随文件改动实时更新。界面沿用 Kinetik Stats 的 Signal 与 Runner 主题：凝练的字体、细线条和单一的主色色块。

主要功能：

- 一张便签对应一个 Markdown 文件，支持外部编辑器实时同步
- 直接在便签上勾选任务（`- [ ]`），支持 Markdown 标题、列表、引用、代码、链接、`#标签` 和图片
- 颜色、背景底色、每张便签独立字体、不透明度、阴影、吸附、编组、折叠、锁定、窗口置顶
- 停靠屏幕边缘：收起为边缘标签，悬停展开，点击保持展开
- 提醒（单次 / 每天 / 工作日 / 每周 / 每月）、稍后提醒、到期弹窗；“提醒前隐藏”
- 将便签关联到应用或网页窗口标题
- 笔记库（搜索、筛选、文件夹、标签、逐条便签设置）
- 快速新建便签（`Ctrl+Alt+Space`，支持 `@14:30`、`@明天 9:15` 提醒）
- 系统托盘图标、全局快捷键、随 Windows 启动
- 安全写入：文件被其他程序修改时保留冲突副本，替换和被删除的版本保存在 `.kinetik-recovery` 文件夹

## 与上游项目的关系

| 项目 | 说明 |
|---|---|
| 上游仓库 | [WastedDesigner/KinetikNotes](https://github.com/WastedDesigner/KinetikNotes) |
| 原作者 | Akila Sella Hennedige（WastedDesigner） |
| 本 Fork | [Sn1derhere/KinetikNotes](https://github.com/Sn1derhere/KinetikNotes) |
| 基线版本 | 上游 `main` 分支 `a6ef2f9`（版本号 3.2.0，2026-12-19） |
| 本发行版 | `3.2.0-zhcn.1`（预发布标识 `-zhcn.1`，便于与上游官方版本区分） |
| 许可证 | GPL-3.0-or-later，完整保留上游提交历史与 `LICENSE` |

本分支的全部汉化改动都独立于上游核心业务逻辑：笔记文件格式、front matter 字段、配置文件结构和内部存储值保持与原版完全一致，因此可以与上游版本共用笔记文件夹和配置（但两者使用相同的全局快捷键与单实例互斥锁，请不要同时运行）。本分支不会主动向上游提交 PR，除非获得维护者或用户的明确许可。

## 中文版新增功能

- **完整简体中文界面**：主界面、便签窗口、笔记库、设置页、系统托盘菜单、右键菜单、文字格式菜单、工具提示、提醒弹窗、关联窗口对话框、确认框、错误提示、空状态提示及安装程序界面。
- **语言选择**：在“设置 → 语言”中提供“跟随系统”“简体中文”“English”三个选项；切换后**立即生效，无需重启**，已打开的笔记库、便签、快速便签和提醒弹窗都会即时更新文本。
- **默认跟随 Windows 显示语言**：系统为简体中文（`zh-CN`、`zh-SG`、`zh-Hans` 等）时自动使用中文；其他语言（包括繁体中文 `zh-TW` / `zh-HK` 等不受支持的语言）回退为英文。
- **语言偏好持久化**：保存在 `%APPDATA%\KinetikNotes\settings.json` 的 `language` 字段；旧版配置文件没有该字段时自动按“跟随系统”处理，不影响已有笔记与设置。
- **缺失翻译回退**：任一条目在某个语言中缺失或为空时自动回退到英文，再缺失时才回退到键名；两套语言资源都经过自动化校验。
- **中文本地化细节**：中文日期与星期格式（如“12月11日 周五”）、快速提醒支持 `@明天 9:15`、首次启动的中文欢迎便签与默认模板、中文字体回退（Microsoft YaHei UI / Microsoft YaHei），英文界面的字体与排版保持不变。
- **中文安装程序**：基于 Inno Setup 提供 Windows x64 安装包（开始菜单快捷方式、可选桌面图标、安装向导中文/英文自适应、卸载入口），同时继续提供原版便携 ZIP。
- **轻量实现**：不引入任何新的第三方运行时或 NuGet 依赖；语言资源以 JSON 内嵌在单文件 exe 中，不会产生额外的语言 DLL 或资源文件。

## 下载与安装

前往本 Fork 的 [Releases](https://github.com/Sn1derhere/KinetikNotes/releases) 页面下载最新汉化预发布版（`v3.2.0-zhcn.1`）：

| 产物 | 说明 |
|---|---|
| `KinetikNotes-3.2.0-zhcn.1-win-x64-setup.exe` | Windows x64 安装包（Inno Setup） |
| `KinetikNotes-3.2.0-zhcn.1-win-x64-portable.zip` | Windows x64 便携版（沿用上游 ZIP 打包方式） |
| `SHA256SUMS.txt` 及对应的 `.sha256` 文件 | 发行产物的 SHA-256 校验值 |

### 运行要求

- Windows 10 或 Windows 11（64 位，x64）
- [.NET 10 Desktop Runtime（x64）](https://dotnet.microsoft.com/download/dotnet/10.0)（与上游要求一致；安装程序会检测，未安装时会提示并打开官方下载页面）

### 安装包安装

1. 运行 `KinetikNotes-3.2.0-zhcn.1-win-x64-setup.exe`。
2. 按向导选择安装位置（默认按当前用户安装到 `%LOCALAPPDATA%\Programs\Kinetik Notes`，无需管理员权限；也可以在向导中选择为所有用户安装）。
3. 可选创建桌面快捷方式；完成后可从开始菜单或桌面启动。
4. 卸载可通过“Windows 设置 → 应用”或开始菜单中的卸载快捷方式完成。**卸载不会删除你的便签、笔记文件夹或 `%APPDATA%\KinetikNotes` 中的设置。**

### 便携版运行

1. 解压 `KinetikNotes-3.2.0-zhcn.1-win-x64-portable.zip` 到任意目录。
2. 直接运行 `KinetikNotes.exe`。

### 校验下载文件

在 PowerShell 中核对哈希值：

```powershell
Get-FileHash .\KinetikNotes-3.2.0-zhcn.1-win-x64-setup.exe -Algorithm SHA256
Get-FileHash .\KinetikNotes-3.2.0-zhcn.1-win-x64-portable.zip -Algorithm SHA256
```

也可以将 `SHA256SUMS.txt` 中的值与实际输出比对。

> **关于代码签名**：本社区发行版未购买商业代码签名证书，Windows SmartScreen 可能提示“未知发布者”。请仅从本仓库的 Releases 页面下载，并核对 SHA-256 后运行。

## 语言切换方式

1. 按 `Ctrl+Alt+L` 打开笔记库（或右键托盘图标 → “笔记库”）。
2. 点击左下角“设置”。
3. 在“语言”一栏选择：
   - **跟随系统**：使用 Windows 显示语言；简体中文系统显示中文，其他语言回退英文。首次安装默认使用此项。
   - **简体中文**：始终显示简体中文。
   - **English**：始终显示英文。
4. 选择后界面立即更新，无需重启；设置会写入 `%APPDATA%\KinetikNotes\settings.json`，重启后保持。

说明：

- 语言偏好只影响界面显示，不会修改便签正文、便签标题或 Markdown 内容。
- 系统原生文件选择框、消息框按钮及系统颜色选择器由 Windows 自行绘制，其文字跟随 Windows 系统语言。
- 繁体中文（`zh-TW` / `zh-HK` / `zh-MO` / `zh-Hant`）不在简体中文支持范围内，会按设计回退为英文。

## 常用快捷键

### 全局快捷键

| 快捷键 | 功能 |
|---|---|
| `Ctrl+Alt+N` | 显示或隐藏全部便签（已到期的提醒便签仍会保持显示） |
| `Ctrl+Alt+Space` | 快速新建便签 |
| `Ctrl+Alt+L` | 打开笔记库 |

在“设置 → 快捷键与启动”中可以单独关闭上述快捷键或开启“随 Windows 启动”。全局快捷键由系统注册，如果组合已被其他程序占用，托盘提示会显示被占用的组合。

### 快速新建便签

- 第一行自动作为标题，其余内容为正文，支持 Markdown。
- 支持提醒语法：`@14:30`、`@明天`、`@明天 9:15`、`@tomorrow 9:15`、`@2026-12-11 14:30`。
- `Ctrl+Enter` 保存；未输入内容时失焦会自动关闭。

### 便签与编辑

| 快捷键 / 操作 | 功能 |
|---|---|
| `Enter` / `F2` / 双击便签 | 进入原地编辑 |
| `Esc` | 编辑时结束并保存；阅读时从桌面隐藏便签 |
| `Ctrl+S` | 立即保存正在编辑的便签 |
| `Ctrl+V` | 粘贴文本；剪贴板为图片或文件时直接作为附件插入 |
| `Ctrl+B` / `Ctrl+I` | 粗体 / 斜体 |
| `Ctrl+K` | 插入链接 |
| `Ctrl+Shift+C` / `Ctrl+Shift+L` / `Ctrl+Shift+N` | 待办清单 / 无序列表 / 有序列表 |
| `Ctrl+Shift+X` / `Ctrl+Shift+H` | 删除线 / 高亮 |
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` / `Ctrl+0` | 一 / 二 / 三级标题 / 正文 |
| `Ctrl+]` / `Ctrl+[` | 增加 / 减少缩进 |
| 右键便签正文 | 列表工具、文字样式、插入日期时间 / 链接 / 图片或文件 / 分隔线 |
| 拖动到屏幕边缘或右键 →“停靠屏幕边缘” | 停靠与取消停靠 |
| 双击标题栏 | 折叠 / 展开（停靠时展开/收起） |

### 笔记库

| 快捷键 | 功能 |
|---|---|
| `Ctrl+F` | 聚焦搜索框 |
| `Ctrl+N` | 新建便签 |
| `Esc` | 清空搜索框 |

## 本地构建方式

### 环境要求

- Windows 10 / 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- 可选：[Inno Setup 6.3+](https://jrsoftware.org/isdl.php)（仅构建安装包时需要）

### 运行测试

```powershell
dotnet run --project tests/Core.Tests -c Release
```

测试包含核心存储与格式化逻辑，以及语言资源完整性检查：JSON 合法性、重复键、两套语言键集合一致、空翻译、占位符一致性、未翻译条目、源码中的 `Loc.T` / `Loc.FormatDate` 引用、“动态键族”完整性、系统语言识别、回退链、实时切换事件、日期格式和旧配置兼容性。

### 编译与单文件发布

```powershell
dotnet build KinetikNotes.csproj -c Release
dotnet publish KinetikNotes.csproj -c Release -p:PublishSingleFile=true -p:DebugType=none -o .
```

发布后在仓库根目录得到 `KinetikNotes.exe`。项目只依赖框架自带的 WPF / Windows Forms 与原有的 [AvalonEdit](https://github.com/icsharpcode/AvalonEdit)（MIT），本次汉化没有新增 NuGet 包或运行时。

### 界面自检

```powershell
# 完整界面自检（英文启动 → 设置页按钮切换 → 中文 → 重启校验），截图保存在 C:\Temp\kn-check\shots
.\KinetikNotes.exe --self-test C:\Temp\kn-check en-US
.\KinetikNotes.exe --self-test C:\Temp\kn-check --resume

# 不依赖真实按键注册的全局快捷键消息路径检查（即使已有其他实例占用快捷键也可运行）
.\KinetikNotes.exe --self-test C:\Temp\kn-hotkeys --hotkey-messages

# 真实按键注入检查：需要交互式桌面，并先关闭所有占用相同快捷键的 Kinetik Notes 实例
.\KinetikNotes.exe --self-test C:\Temp\kn-hotkeys --hotkeys
```

`--self-test` 使用独立的临时数据和单实例互斥锁，不会读写你真实的便签与设置。

### 生成发行包

```powershell
# 仅生成便携 ZIP（沿用上游 package.ps1，扩展了归档文件名与中文文档）
powershell -ExecutionPolicy Bypass -File package.ps1 -App KinetikNotes -ArchiveName KinetikNotes-3.2.0-zhcn.1-win-x64-portable.zip

# 完整发行流程：核心测试 → 单文件发布 → 界面自检 → 便携 ZIP → Inno Setup 安装包 → SHA-256
powershell -ExecutionPolicy Bypass -File build-release.ps1
```

`build-release.ps1` 会把便携 ZIP、安装包、各自的 `.sha256`、`SHA256SUMS.txt` 与 `release-manifest.json` 放入 `dist/`。可用 `-SkipTests`、`-SkipSelfTest`、`-SkipInstaller` 跳过相应步骤；如果 `dotnet` 或 `ISCC.exe` 不在默认位置，可设置环境变量 `DOTNET_EXE` / `ISCC_EXE`。

### 语言资源位置

- `src/Core/Localization.cs`：`Loc` 轻量本地化服务（回退链、语言解析、日期格式、切换事件）。
- `src/Core/Locales/en-US.json`：英文语言资源（回退基准）。
- `src/Core/Locales/zh-CN.json`：简体中文语言资源。
- 两个 JSON 文件以 `EmbeddedResource` 编译进程序集；`src/App/SettingsView.cs` 中的“语言”分区负责切换。

## 上游版本同步方式

本仓库已配置两个远程仓库：`origin` 指向 `Sn1derhere/KinetikNotes`，`upstream` 指向 `WastedDesigner/KinetikNotes`。

```powershell
# 1. 获取上游最新代码与标签
git fetch upstream --tags

# 2. 在开发分支（或新同步分支）合并上游 main
git switch feat/zh-cn-localization
git merge upstream/main

# 3. 解决冲突后运行完整验证
dotnet run --project tests/Core.Tests -c Release
dotnet build KinetikNotes.csproj -c Release
```

同步时请重点检查：

1. **新增或改动的界面文本**：在 `en-US.json` 与 `zh-CN.json` 中同步添加对应键。若只在英文资源中新增，中文界面会回退显示英文，测试仍会通过但应补齐翻译；若键集合不一致、占位符不一致、重复或空翻译，测试会直接失败并列出键名。
2. **内部存储值不要翻译**：便签 front matter 字段（`color`、`bg`、`ontop`、`repeat` 等）及其取值（如 `weekly`、`left`）必须保持英文；只翻译显示层。颜色、屏幕边缘、重复规则、过滤器和主题通过 `Colour.*`、`Edge.*`、`Repeat.*`、`Library.Filter.*`、`Theme.*` 等动态键族映射，测试会检查这些键族是否完整。
3. **硬编码文本扫描**：所有面向用户的文本都应通过 `Loc.T` / `Loc.TOr` 获取；新增的源码字面量引用会被测试校验，未使用的多余键也会被报告。
4. **版本号**：上游升级后同步修改 `KinetikNotes.csproj` 的 `Version` / `InformationalVersion`、`src/App/App.xaml.cs` 的 `Version`，以及 `build-release.ps1` 推导出的产物名；汉化预发布标识沿用 `-zhcn.N`（例如 `3.3.0-zhcn.1`），并更新发行说明。
5. **安装器文件列表**：如果新增了文档或发行说明文件，记得同步更新 `installer/KinetikNotes.iss` 的 `[Files]` 与 `package.ps1`。

GitHub Actions 工作流（`.github/workflows/build.yml`）会在推送和 PR 时自动运行核心测试、构建、界面自检，并用 Inno Setup 生成便携包与安装包作为构建产物，便于在同步上游后第一时间发现回归。

## 许可证与版权说明

- 本项目沿用上游的 **GNU General Public License v3.0 or later**（`GPL-3.0-or-later`），完整许可证见仓库根目录的 [`LICENSE`](LICENSE)。
- 原项目版权：Copyright © 2026 Akila Sella Hennedige（WastedDesigner）。
- 本仓库中的简体中文本地化、安装程序与相关文档为社区贡献，遵循同一 GPL-3.0-or-later 许可证；本发行版已通过版本后缀 `-zhcn.1`、README 与“关于”页面明确标注为修改后的社区版本，并非上游官方发行版。
- 安装程序使用 [Inno Setup](https://jrsoftware.org/isinfo.php) 构建；`installer/ChineseSimplified.isl` 来自 Inno Setup 官方仓库的简体中文翻译文件，其原作者与维护者信息保留在文件头注释中。
- 便签编辑器使用 [AvalonEdit](https://github.com/icsharpcode/AvalonEdit)（MIT 许可证）。

本项目按“现状”提供，不附带任何明示或暗示的担保。问题反馈请前往 [本 Fork 的 Issues](https://github.com/Sn1derhere/KinetikNotes/issues)；与上游通用功能相关的讨论也欢迎反馈给上游项目。
