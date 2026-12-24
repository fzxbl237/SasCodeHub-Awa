# SAS Code Hub

一个本地优先的 SAS 代码仓库桌面应用：像管理博客一样管理 SAS 程序，上传代码与运行输出的统计图表，按关键词检索，随时查看高亮源码并放大预览统计结果。

界面基于 AwAUI / AwA.Arc 构建，数据全部保存在本机 SQLite 数据库中，不依赖网络服务。

## 功能特性

- **代码仓库**：卡片式浏览 SAS 代码，支持按标题、标签、作者、摘要和完整 SAS 代码搜索，可按分类筛选并按更新时间、发布时间、浏览量或标题排序。
- **我的收藏**：集中查看已收藏的代码；卡片封面右上角的星标可直接切换收藏，无需进入详情页。
- **代码详情**：查看带行号的 SAS 语法高亮源码、分析说明与输出图表；支持复制代码、导出 `.sas` 文件、编辑和删除。
- **输出图表预览**：全屏画廊预览输出图片，支持键盘 `←` / `→` 切换、`Esc` 关闭。
- **上传与编辑**：导入 `.sas` 代码文件，上传 PNG / JPG / WebP / BMP / GIF 输出图表，或在输出图片面板按 `Ctrl+V` 直接粘贴剪贴板图片；输出图片为可选项，未上传时卡片自动使用默认封面。
- **外观设置**：浅色 / 深色 / 跟随系统主题、强调色切换、窗口位置与侧边栏状态自动保存。
- **数据管理**：查看两个 SQLite 数据库的存储位置，一键打开数据文件夹、恢复示例数据或清空全部数据。

## 技术栈

- .NET 11 / C#
- AwAUI、AwA.Arc（界面组件与代码编辑器）
- AwAUI.Tailwind（由 `Styles/app.css` 编译样式）
- Microsoft.Data.Sqlite（SQLite 存储）
- SkiaSharp（示例图表绘制与图片处理）
- 支持 Native AOT 发布

## 环境要求

- Windows 10 / 11 x64
- [.NET 11 SDK](https://dotnet.microsoft.com/)
- 仅 AOT 发布时需要：Visual Studio 2022 的 MSVC C++ 生成工具与 Windows SDK

## 构建与运行

```bash
# 还原并运行调试版本
dotnet run

# 编译
dotnet build
```

### Native AOT 发布

建议在 Visual Studio 的 **x64 Native Tools Command Prompt for VS 2022**（或已加载 MSVC 环境的终端）中执行，避免系统 PATH 中的其他 `link` 命令干扰链接器：

```bash
dotnet publish -c Release -r win-x64 -p:PublishAot=true -p:SelfContained=true -o publish/win-x64
```

发布产物位于 `publish/win-x64/`。其中 `SasCodeHub.exe` 为主程序，`e_sqlite3.dll` 与 `libSkiaSharp.dll` 为运行依赖，分发时需要与主程序放在同一目录。

## 数据存储

所有数据仅保存在本机：

| 内容 | 默认路径 |
| --- | --- |
| 目录库（元数据、标签、搜索索引） | `%LOCALAPPDATA%\SasCodeHub\data\sas_code_hub.db` |
| 文档库（完整代码、输出图片） | `%LOCALAPPDATA%\SasCodeHub\data\sas_documents.db` |
| 应用设置 | `%APPDATA%\SasCodeHub\settings.json` |

可设置环境变量 `SASCODEHUB_DATA_DIR` 覆盖数据目录，便于测试或便携运行：

```powershell
$env:SASCODEHUB_DATA_DIR = "D:\SasCodeHubData"
dotnet run
```

首次启动会自动写入 6 篇示例 SAS 代码与 11 张输出图表，可在“设置”页恢复示例数据或清空全部数据。

## 项目结构

```text
SasCodeHub-Awa/
├─ Assets/                 # 应用图标、内置关键字表
├─ Data/                   # SQLite 目录库、文档库与路径配置
├─ Models/                 # 代码、文档、筛选等数据模型
├─ Services/               # 仓储服务、示例数据、图片加载与界面反馈
├─ Settings/               # 用户设置与窗口位置持久化
├─ Styles/app.css          # Tailwind 样式与主题样式
├─ Syntax/                 # SAS 词法分析、语法高亮与编辑器集成
├─ Views/                  # 应用外壳、状态存储、页面与预览组件
├─ Program.cs              # 应用入口与主题注册
└─ SasCodeHub.csproj
```
