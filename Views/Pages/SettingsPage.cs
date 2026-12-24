using AwA.Arc;
using AwAUI.UI;
using SasCodeHub.Models;
using SasCodeHub.Services;

namespace SasCodeHub.Views.Pages;

/// <summary>Settings: appearance, accent colour, database files and demo-data maintenance.</summary>
public sealed partial class SettingsPage : Component
{
    private readonly State<bool> _resetOpen = new(false);
    private readonly State<bool> _clearOpen = new(false);

    private static readonly IReadOnlyList<SelectOption> AccentOptions = new SelectOption[]
    {
        new(nameof(ArcAccentPreset.Neutral), "中性灰"),
        new(nameof(ArcAccentPreset.Violet), "紫罗兰"),
        new(nameof(ArcAccentPreset.Blue), "蓝色"),
        new(nameof(ArcAccentPreset.Green), "绿色"),
        new(nameof(ArcAccentPreset.Amber), "琥珀色"),
        new(nameof(ArcAccentPreset.Orange), "橙色"),
        new(nameof(ArcAccentPreset.Coral), "珊瑚色"),
        new(nameof(ArcAccentPreset.Rose), "玫瑰色")
    };

    private static readonly IReadOnlyList<SegmentedOption> AppearanceOptions = new SegmentedOption[]
    {
        new("System", "跟随系统"),
        new("Light", "浅色"),
        new("Dark", "深色")
    };

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _ = store.Revision.Value;
        var appearance = store.Appearance.Value;
        var accent = store.Accent.Value;
        var resetOpen = _resetOpen.Value;
        var clearOpen = _clearOpen.Value;

        DatabaseInfo info;
        try
        {
            info = store.Posts.GetDatabaseInfo();
        }
        catch (Exception)
        {
            info = new DatabaseInfo();
        }

        var sqliteSize = ImageLoader.FormatBytes(info.SqliteBytes);
        var documentSize = ImageLoader.FormatBytes(info.DocumentDbBytes);
        var sqliteSummary = $"{info.SqlitePosts} 条代码记录 · {info.SqliteTagRows} 行标签 · 搜索索引与统计";
        var documentSummary = $"{info.DocumentCount} 份代码文档 · {info.ImageCount} 张图片 · 图片数据 {ImageLoader.FormatBytes(info.ImagePayloadBytes)}";
        var totalSummary = $"两个数据库合计占用 {ImageLoader.FormatBytes(info.SqliteBytes + info.DocumentDbBytes)}";

        var inner = new Div
        {
            Class = "page-inner narrow",
            Children =
            [
                new Div
                {
                    Class = "hero-copy",
                    Children =
                    [
                        Ui.T("PREFERENCES", "eyebrow"),
                        Ui.T("设置", "hero-title"),
                        Ui.T("调整外观，查看 SQLite 目录库与文档库的存储位置，或维护示例数据。", "hero-desc")
                    ]
                },
                BuildAppearancePanel(store, appearance, accent),
                BuildStoragePanel(store, info, sqliteSummary, sqliteSize, documentSummary, documentSize, totalSummary),
                BuildAboutPanel()
            ]
        };

        var root = new Div { Class = "page-scroll", Children = [inner] };
        var wrapper = new Div { Class = "page-host", Children = [root] };
        if (resetOpen)
        {
            wrapper.Children.Add(BuildResetDialog(store));
        }
        if (clearOpen)
        {
            wrapper.Children.Add(BuildClearDialog(store));
        }
        return wrapper;
    }

    private static Node BuildAppearancePanel(AppStore store, string appearance, string accent)
    {
        var modeControl = new SegmentedControl
        {
            Options = AppearanceOptions,
            Value = appearance,
            ValueChanged = value =>
            {
                if (!string.IsNullOrEmpty(value) && !string.Equals(value, store.Appearance.Value, StringComparison.Ordinal))
                {
                    store.SetAppearance(value);
                }
            }
        };

        var accentSelect = new Select
        {
            Options = AccentOptions,
            Value = accent,
            Placeholder = "选择强调色",
            ValueChanged = value =>
            {
                if (!string.IsNullOrEmpty(value) && !string.Equals(value, store.Accent.Value, StringComparison.Ordinal))
                {
                    store.SetAccent(value);
                }
            }
        };

        return new Div
        {
            Class = "panel settings-panel",
            Children =
            [
                new Div
                {
                    Class = "settings-head",
                    Children =
                    [
                        Ui.T("外观", "section-title"),
                        Ui.T("浅色、深色或跟随系统；顶栏的开关也可以随时切换，选择会自动保存。", "muted")
                    ]
                },
                new Div
                {
                    Class = "appearance-row",
                    Children =
                    [
                        new Div
                        {
                            Class = "appearance-cell",
                            Children =
                            [
                                Ui.T("外观模式", "appearance-label"),
                                modeControl
                            ]
                        },
                        new Div
                        {
                            Class = "appearance-cell",
                            Children =
                            [
                                Ui.T("强调色", "appearance-label"),
                                new Div { Class = "accent-select", Children = [accentSelect] }
                            ]
                        }
                    ]
                }
            ]
        };
    }

    private Node BuildStoragePanel(
        AppStore store,
        DatabaseInfo info,
        string sqliteSummary,
        string sqliteSize,
        string documentSummary,
        string documentSize,
        string totalSummary)
    {
        var catalogCard = new Div
        {
            Class = "db-card",
            Children =
            [
                new Div
                {
                    Class = "db-card-head",
                    Children =
                    [
                        new Div { Class = "db-icon accent", Children = [Ui.Icon(ArcIcons.Database, 16)] },
                        Ui.T("SQLite 目录库", "db-title"),
                        Ui.Badge("关系型", BadgeVariant.Accent)
                    ]
                },
                Ui.T(sqliteSummary, "db-desc"),
                Ui.T(info.SqlitePath, "db-path"),
                Ui.T(sqliteSize, "db-size")
            ]
        };

        var documentCard = new Div
        {
            Class = "db-card",
            Children =
            [
                new Div
                {
                    Class = "db-card-head",
                    Children =
                    [
                        new Div { Class = "db-icon success", Children = [Ui.Icon(ArcIcons.Database, 16)] },
                        Ui.T("SQLite 文档库", "db-title"),
                        Ui.Badge("文档型", BadgeVariant.Success)
                    ]
                },
                Ui.T(documentSummary, "db-desc"),
                Ui.T(info.DocumentDbPath, "db-path"),
                Ui.T(documentSize, "db-size")
            ]
        };

        var dataDir = info.DataDirectory;

        return new Div
        {
            Class = "panel settings-panel",
            Children =
            [
                new Div
                {
                    Class = "settings-head",
                    Children =
                    [
                        Ui.T("数据库与存储", "section-title"),
                        Ui.T("目录库负责目录、标签与搜索；文档库负责完整代码文档和输出图片，两个 SQLite 数据库通过同一个代码 ID 关联。", "muted")
                    ]
                },
                new Div
                {
                    Class = "db-grid",
                    Children = [catalogCard, documentCard]
                },
                new Div
                {
                    Class = "folder-row",
                    Children =
                    [
                        Ui.Icon(ArcIcons.FolderOpen, 15),
                        Ui.T(dataDir, "db-path grow")
                    ]
                },
                new Div
                {
                    Class = "settings-foot",
                    Children =
                    [
                        Ui.T(totalSummary, "muted grow"),
                        new Div
                        {
                            Class = "settings-foot-actions",
                            Children =
                            [
                                Ui.Button("打开数据文件夹", ButtonVariant.Secondary, () => _ = OpenDataFolderAsync(dataDir), ArcIcons.FolderOpen, ControlSize.Small, iconSize: 14),
                                Ui.Button("恢复示例数据", ButtonVariant.Secondary, () => _resetOpen.Value = true, ArcIcons.RefreshCw, ControlSize.Small, iconSize: 14),
                                Ui.Button("清空全部数据", ButtonVariant.Danger, () => _clearOpen.Value = true, ArcIcons.Trash2, ControlSize.Small, iconSize: 14)
                            ]
                        }
                    ]
                }
            ]
        };
    }

    private static Node BuildAboutPanel() => new Div
    {
        Class = "panel about-panel",
        Children =
        [
            new Div
            {
                Class = "settings-head",
                Children =
                [
                    Ui.T("关于 SAS Code Hub", "section-title"),
                    Ui.T("一个本地优先的 SAS 代码仓库：上传代码与输出图表，按关键词检索，点击按钮即可放大预览统计结果。", "muted")
                ]
            },
            new Div
            {
                Class = "about-badges",
                Children =
                [
                    Ui.Badge("v0.0.3", BadgeVariant.Accent),
                    Ui.Badge("AwAUI 0.3.11", BadgeVariant.Default),
                    Ui.Badge(".NET 11", BadgeVariant.Default),
                    Ui.Badge("AwA.Arc 0.3.4", BadgeVariant.Default),
                    Ui.Badge("SQLite", BadgeVariant.Success),
                    Ui.Badge("C# 组件", BadgeVariant.Default)
                ]
            },
            Ui.T("所有数据只保存在本机：两个 SQLite 数据库文件位于上面的数据文件夹，不会上传到网络。", "about-note")
        ]
    };

    // ---------------------------------------------------------------- dialogs

    private Node BuildResetDialog(AppStore store)
    {
        var panel = new Div
        {
            Class = "dialog-panel",
            OnClick = e => e.StopPropagation(),
            Children =
            [
                Ui.T("恢复示例数据？", "dialog-title"),
                Ui.T("当前所有代码与图片会被清空，并重新写入 6 篇示例 SAS 代码和 11 张输出图表。此操作无法撤销。", "dialog-desc"),
                new Div
                {
                    Class = "warn-note",
                    Children =
                    [
                        Ui.T("将重新生成 6 篇示例代码与 11 张输出图表", "warn-note-title"),
                        Ui.T("适合首次体验或演示前重置；你自己上传的代码会被删除。", "warn-note-text")
                    ]
                },
                new Div
                {
                    Class = "dialog-actions",
                    Children =
                    [
                        Ui.Button("取消", ButtonVariant.Secondary, () => _resetOpen.Value = false),
                        Ui.Button("恢复示例数据", ButtonVariant.Primary, () =>
                        {
                            _resetOpen.Value = false;
                            store.ResetDemoData();
                        })
                    ]
                }
            ]
        };
        return new Div
        {
            Class = "dialog-scrim",
            Children = [panel],
            OnClick = _ => _resetOpen.Value = false
        };
    }

    private Node BuildClearDialog(AppStore store)
    {
        var panel = new Div
        {
            Class = "dialog-panel",
            OnClick = e => e.StopPropagation(),
            Children =
            [
                Ui.T("清空全部数据？", "dialog-title"),
                Ui.T("目录库中的全部元数据、标签与文档库中的代码文档和输出图片都会被删除，且无法恢复。", "dialog-desc"),
                new Div
                {
                    Class = "warn-note danger",
                    Children =
                    [
                        Ui.T("目录库中的代码目录与文档库中的代码文档、输出图片会被全部删除，应用会变成空仓库。", "warn-note-text danger")
                    ]
                },
                new Div
                {
                    Class = "dialog-actions",
                    Children =
                    [
                        Ui.Button("取消", ButtonVariant.Secondary, () => _clearOpen.Value = false),
                        Ui.Button("清空全部数据", ButtonVariant.Danger, () =>
                        {
                            _clearOpen.Value = false;
                            store.ClearAllData();
                        })
                    ]
                }
            ]
        };
        return new Div
        {
            Class = "dialog-scrim",
            Children = [panel],
            OnClick = _ => _clearOpen.Value = false
        };
    }

    private async Task OpenDataFolderAsync(string directory)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }
            var ok = await Platform.Launcher.RevealAsync(directory);
            if (!ok)
            {
                UiFeedback.Error("无法打开数据文件夹", directory);
            }
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法打开数据文件夹", ex.Message);
        }
    }
}
