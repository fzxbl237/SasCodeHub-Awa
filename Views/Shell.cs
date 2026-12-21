using System.Reflection;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Services;
using SasCodeHub.Settings;
using SasCodeHub.Views.Components;
using SasCodeHub.Views.Pages;
using SvgDocument = AwAUI.Svg.SvgDocument;

namespace SasCodeHub.Views;

/// <summary>Root component: custom title bar, sidebar navigation, top bar, the current page, the preview overlay and toasts.</summary>
public sealed partial class Shell : Component
{
    private static readonly ImageSource AppIcon = LoadAppIcon();

    private readonly AppStore _store = new();
    private readonly State<bool> _maximized = new(false);

    private static ImageSource LoadAppIcon()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SasCodeHub.Assets.app.png");
            if (stream is not null)
            {
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                return ImageSource.FromBytes(buffer.ToArray(), "sas-app-icon");
            }
        }
        catch (Exception)
        {
        }
        return ImageSource.FromResource("SasCodeHub.Assets.app.png");
    }

    protected override void OnMount()
    {
        var settings = AppSettings.Current;
        _store.SidebarCollapsed.Value = settings.IsSidebarCollapsed;
        _store.Appearance.Value = string.IsNullOrWhiteSpace(settings.Appearance) ? "System" : settings.Appearance;
        _store.Accent.Value = AppStore.AccentNameFromSeed(settings.Accent);
        _store.ApplyTheme(_store.Appearance.Value, settings.Accent);
        if (Root is { } root)
        {
            ArcTheme.Attach(root);
            root.Input.PreviewKeyDown += OnGlobalKeyDown;
        }
        if (HostWindow is { } window)
        {
            if (settings.Window is { Width: > 0, Height: > 0 } saved)
            {
                // Position / size are applied before the native window shows; maximize + on-screen clamping
                // are re-applied once the window is opened (the platform ignores the startup state).
                var state = saved.IsMaximized ? WindowState.Maximized : WindowState.Normal;
                window.ApplyPlacement(ClampToWorkArea(window, saved, state));
                _maximized.Value = state == WindowState.Maximized;
                window.Opened += OnWindowOpened;
            }
            else
            {
                _maximized.Value = window.WindowState == WindowState.Maximized;
            }
            window.StateChanged += OnWindowStateChanged;
            window.Closed += OnWindowClosed;
        }
        UiFeedback.Requested += OnToastRequested;
    }

    protected override void OnUnmount()
    {
        UiFeedback.Requested -= OnToastRequested;
        if (Root is { } root)
        {
            root.Input.PreviewKeyDown -= OnGlobalKeyDown;
        }
        if (HostWindow is { } window)
        {
            window.Opened -= OnWindowOpened;
            window.StateChanged -= OnWindowStateChanged;
            window.Closed -= OnWindowClosed;
        }
    }

    private void OnWindowOpened(Window window)
    {
        window.Opened -= OnWindowOpened;
        if (AppSettings.Current.Window is not { Width: > 0, Height: > 0 } saved)
        {
            return;
        }
        var state = saved.IsMaximized ? WindowState.Maximized : WindowState.Normal;
        window.ApplyPlacement(ClampToWorkArea(window, saved, state));
        _maximized.Value = state == WindowState.Maximized;
    }

    /// <summary>Builds the saved placement, nudged so the window's top-left stays inside the primary work area.</summary>
    private static AwAUI.UI.WindowPlacement ClampToWorkArea(Window window, SasCodeHub.Settings.WindowPlacement saved, WindowState state)
    {
        var x = saved.X;
        var y = saved.Y;
        if (window.Screens?.Primary is { } screen)
        {
            var area = screen.WorkingArea;
            double minX = area.X, minY = area.Y, maxX = area.Right, maxY = area.Bottom;
            x = (int)Math.Clamp(x, minX, Math.Max(minX, maxX - saved.Width));
            y = (int)Math.Clamp(y, minY, Math.Max(minY, maxY - saved.Height));
        }
        return new AwAUI.UI.WindowPlacement(
            new AwAUI.Point(x, y),
            new AwAUI.Size((float)saved.Width, (float)saved.Height),
            state);
    }

    private void OnWindowStateChanged(Window window) =>
        _maximized.Value = window.WindowState == WindowState.Maximized;

    private void OnWindowClosed(Window window)
    {
        try
        {
            var placement = window.GetPlacement();
            AppSettings.Current.Window = new SasCodeHub.Settings.WindowPlacement
            {
                X = (int)placement.Position.X,
                Y = (int)placement.Position.Y,
                Width = placement.Size.Width,
                Height = placement.Size.Height,
                IsMaximized = placement.State == WindowState.Maximized
            };
            AppSettings.Current.Save();
        }
        catch (Exception)
        {
        }
    }

    private void OnGlobalKeyDown(KeyEvent e)
    {
        if (_store.Preview.Value is null)
        {
            return;
        }
        switch (e.Key)
        {
            case "Escape":
                _store.ClosePreview();
                e.PreventDefault();
                break;
            case "ArrowLeft":
                _store.PreviewStep(-1);
                e.PreventDefault();
                break;
            case "ArrowRight":
                _store.PreviewStep(1);
                e.PreventDefault();
                break;
        }
    }

    private void OnToastRequested(string title, string? description, UiToastKind kind)
    {
        var tone = kind switch
        {
            UiToastKind.Success => ToastTone.Success,
            UiToastKind.Warning => ToastTone.Warning,
            UiToastKind.Error => ToastTone.Danger,
            _ => ToastTone.Info
        };
        _store.Toasts.Show(new ToastOptions
        {
            Title = title,
            Description = description,
            Tone = tone,
            DurationMs = 3800,
            Dismissible = true
        });
    }

    protected override Node Build()
    {
        var route = _store.Route.Value;
        Node page = route switch
        {
            AppStore.FavoritesKey => new LibraryPage { FavoritesOnly = true, Key = "page:favorites" },
            AppStore.UploadKey => new UploadPage { Key = "page:upload" },
            AppStore.SettingsKey => new SettingsPage { Key = "page:settings" },
            AppStore.DetailKey => new DetailPage { Key = "page:detail:" + _store.DetailId.Value },
            _ => new LibraryPage { FavoritesOnly = false, Key = "page:library" }
        };

        var root = new Div
        {
            Class = "app-root",
            Children =
            [
                BuildTitleBar(),
                new Div
                {
                    Class = "shell-body",
                    Children =
                    [
                        BuildSidebar(route),
                        new Div
                        {
                            Class = "main-col",
                            Children =
                            [
                                BuildTopBar(),
                                new Div { Class = "page-host", Children = [page] }
                            ]
                        }
                    ]
                },
                new PreviewOverlay(),
                new ToastStack { Store = _store.Toasts, Position = ToastPosition.BottomRight, VisibleToasts = 4 }
            ]
        };
        return Provide(_store, root);
    }

    private Node BuildTitleBar()
    {
        var caption = new Div
        {
            Class = "titlebar-caption",
            Children =
            [
                new Image { Source = AppIcon, Class = "titlebar-icon" },
                Ui.T("SAS Code Hub", "titlebar-title")
            ]
        };
        caption.Attributes["data-window-region"] = "caption";

        var minimize = CaptionButton(ArcIcons.Minus, 14, "minimize", "最小化", () => HostWindow?.Minimize());
        var maximize = CaptionButton(_maximized.Value ? ArcIcons.Shrink : ArcIcons.Square, _maximized.Value ? 13 : 12, "maximize", "最大化或还原", () => HostWindow?.ToggleMaximize());
        var close = CaptionButton(ArcIcons.X, 15, "close", "关闭", () => HostWindow?.Close(), " caption-close");

        return new Div
        {
            Class = "titlebar",
            Children = [caption, minimize, maximize, close]
        };
    }

    private static Div CaptionButton(SvgDocument doc, double size, string region, string label, Action onClick, string extraClass = "")
    {
        var button = new Div
        {
            Class = "caption-btn" + extraClass,
            Children = [Ui.Icon(doc, size)],
            OnClick = _ => onClick()
        };
        button.Attributes["data-window-region"] = region;
        button.Attributes["aria-label"] = label;
        return button;
    }

    private Node BuildSidebar(string route)
    {
        var collapsed = _store.SidebarCollapsed.Value;
        // Touch the revision so the badges refresh after every write.
        _ = _store.Revision.Value;
        var stats = _store.Posts.GetStats();
        var libraryBadge = stats.TotalPosts > 0 ? stats.TotalPosts.ToString() : null;
        var favoritesBadge = stats.TotalFavorites > 0 ? stats.TotalFavorites.ToString() : null;

        var sidebar = new Div
        {
            Class = collapsed ? "sidebar collapsed" : "sidebar",
            Children =
            [
                new Div
                {
                    Class = "sidebar-brand",
                    Children =
                    [
                        new Div { Class = "brand-badge", Children = [Ui.Icon(ArcIcons.Code, 17)] },
                        new Div
                        {
                            Class = "brand-text",
                            Children =
                            [
                                Ui.T("SAS Code Hub", "brand-title"),
                                Ui.T("代码与输出图表仓库", "brand-sub")
                            ]
                        }
                    ]
                },
                Ui.T("工作台", "nav-section"),
                NavItem(AppStore.LibraryKey, "代码仓库", ArcIcons.BookOpen, route == AppStore.LibraryKey, libraryBadge),
                NavItem(AppStore.FavoritesKey, "我的收藏", ArcIcons.Star, route == AppStore.FavoritesKey, favoritesBadge),
                Ui.T("发布", "nav-section"),
                NavItem(AppStore.UploadKey, "上传代码", ArcIcons.Upload, route == AppStore.UploadKey, null),
                Ui.T("系统", "nav-section"),
                NavItem(AppStore.SettingsKey, "设置", ArcIcons.Settings, route == AppStore.SettingsKey, null),
                new Div { Class = "sidebar-spacer" },
                new Div
                {
                    Class = "sidebar-footer",
                    Children =
                    [
                        Ui.Avatar("数析", small: false),
                        new Div
                        {
                            Class = "footer-text",
                            Children =
                            [
                                Ui.T("数据分析团队", "footer-title"),
                                Ui.T("本地工作区 · 双数据库", "footer-sub")
                            ]
                        }
                    ]
                }
            ]
        };
        return sidebar;
    }

    private Node NavItem(string key, string label, SvgDocument icon, bool active, string? badge)
    {
        var children = new NodeList
        {
            Ui.Icon(icon, 17),
            Ui.T(label, "nav-label")
        };
        if (!string.IsNullOrEmpty(badge))
        {
            children.Add(Ui.T(badge, "nav-badge"));
        }
        return new Div
        {
            Class = active ? "nav-item active" : "nav-item",
            Children = children,
            OnClick = _ => _store.Navigate(key)
        };
    }

    private Node BuildTopBar()
    {
        var toggle = new Div
        {
            Class = "icon-btn",
            Children = [Ui.Icon(ArcIcons.PanelLeft, 17)],
            OnClick = _ => ToggleSidebar()
        };
        toggle.Attributes["aria-label"] = "切换侧边栏";

        var themeButton = new Div
        {
            Class = "icon-btn",
            Children = [Ui.Icon(_store.IsDark.Value ? ArcIcons.Sun : ArcIcons.Moon, 17)],
            OnClick = _ => _store.ToggleTheme()
        };
        themeButton.Attributes["aria-label"] = "切换主题";

        return new Div
        {
            Class = "topbar",
            Children =
            [
                toggle,
                new Div
                {
                    Class = "topbar-titles",
                    Children =
                    [
                        Ui.T(_store.PageTitle.Value, "topbar-title"),
                        Ui.T(_store.PageSubtitle.Value, "topbar-subtitle")
                    ]
                },
                new Div
                {
                    Class = "sqlite-badge",
                    Children =
                    [
                        Ui.Icon(ArcIcons.Database, 14),
                        Ui.T("SQLite")
                    ]
                },
                themeButton
            ]
        };
    }

    private void ToggleSidebar()
    {
        var collapsed = !_store.SidebarCollapsed.Value;
        _store.SidebarCollapsed.Value = collapsed;
        AppSettings.Current.IsSidebarCollapsed = collapsed;
        AppSettings.Current.Save();
    }
}
