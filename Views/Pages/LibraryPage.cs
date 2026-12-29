using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Models;
using SasCodeHub.Services;

namespace SasCodeHub.Views.Pages;

/// <summary>The library page; the same component powers "代码仓库" and "我的收藏" with different filters.</summary>
public sealed partial class LibraryPage : Component
{
    private readonly ScrollController _scroll = new();
    private PostQuery? _lastQuery;

    public bool FavoritesOnly { get; set; }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        var filter = FavoritesOnly ? store.Favorites : store.Library;
        _ = store.Revision.Value;

        var posts = store.Posts;
        var stats = posts.GetStats();
        var search = filter.Search.Value;
        var category = filter.Category.Value;
        var sort = filter.Sort.Value;

        var categoryNames = new List<string> { LibraryFilter.AllCategories };
        categoryNames.AddRange(stats.Categories.Select(c => c.Name));
        if (!categoryNames.Contains(category))
        {
            category = LibraryFilter.AllCategories;
        }

        var query = new PostQuery(search, category, sort, FavoritesOnly);
        if (_lastQuery != query)
        {
            _lastQuery = query;
            _scroll.JumpTo(0, 0);
        }
        var cards = posts.GetCards(query, includeCovers: false);
        var sortLabel = SortOptions.FirstOrDefault(o => o.Value == sort)?.Label ?? "最近更新";

        var hasActiveFilters = !string.IsNullOrWhiteSpace(search)
                               || category != LibraryFilter.AllCategories
                               || sort != PostSortKeys.Updated;

        string resultSummary;
        string emptyTitle;
        string emptyDescription;
        var term = search.Trim();
        if (term.Length > 0)
        {
            resultSummary = FavoritesOnly
                ? $"在收藏中找到 {cards.Count} 篇与“{term}”相关的代码"
                : $"找到 {cards.Count} 篇与“{term}”相关的代码，结果同时匹配标题、标签、摘要与 SAS 代码";
            emptyTitle = "没有匹配的 SAS 代码";
            emptyDescription = "试试更短的关键词，例如“生存分析”“PROC SQL”“森林图”，或清除分类筛选后再搜索。";
        }
        else if (FavoritesOnly)
        {
            resultSummary = $"已收藏 {cards.Count} 篇代码";
            emptyTitle = "还没有收藏代码";
            emptyDescription = "在代码详情页点击“收藏”，常用程序就会出现在这里，方便随时查阅。";
        }
        else
        {
            resultSummary = $"共 {cards.Count} 篇代码 · 按{sortLabel}排序";
            emptyTitle = "还没有 SAS 代码";
            emptyDescription = "上传第一份 SAS 程序与输出图表，开始建立团队代码库。";
        }

        var inner = new Div { Class = "page-inner" };
        inner.Children.Add(BuildHero(store));
        if (!FavoritesOnly)
        {
            inner.Children.Add(BuildMetrics(stats));
        }
        inner.Children.Add(BuildFilters(store, filter, search, category, sort, stats, categoryNames, resultSummary, hasActiveFilters));
        if (cards.Count == 0)
        {
            inner.Children.Add(BuildEmpty(store, emptyTitle, emptyDescription, hasActiveFilters));
        }
        else
        {
            inner.Children.Add(new LibraryCardGrid { Cards = cards, Scroller = _scroll });
            inner.Children.Add(Ui.T("提示：搜索会同时匹配标题、标签、作者、摘要和完整 SAS 代码，例如搜索“PROC SQL”或“风险表”。", "tip-line"));
        }

        return new Div
        {
            Class = "page-scroll",
            ScrollController = _scroll,
            Children = [inner]
        };
    }

    private static readonly IReadOnlyList<SelectOption> SortOptions =
    [
        new(PostSortKeys.Updated, "最近更新", null, null, true),
        new(PostSortKeys.Newest, "最新发布", null, null, true),
        new(PostSortKeys.Views, "浏览最多", null, null, true),
        new(PostSortKeys.Title, "标题 A–Z", null, null, true)
    ];

    private Node BuildHero(AppStore store)
    {
        var copy = new Div
        {
            Class = "hero-copy",
            Children =
            [
                Ui.T(FavoritesOnly ? "FAVORITES" : "SAS CODE LIBRARY", "eyebrow"),
                Ui.T(FavoritesOnly ? "我的收藏" : "SAS 代码仓库", "hero-title"),
                Ui.T(
                    FavoritesOnly
                        ? "把常用的 SAS 程序收进来，随时查看代码与输出图表。"
                        : "像博客一样管理 SAS 程序：上传代码与输出图表，按关键词搜索，一键预览统计结果。",
                    "hero-desc")
            ]
        };

        return new Div
        {
            Class = "hero-row",
            Children =
            [
                copy,
                new Div
                {
                    Class = "hero-action",
                    Children =
                    [
                        Ui.Button("上传代码", ButtonVariant.Primary, () => store.Navigate(AppStore.UploadKey), ArcIcons.Plus, ControlSize.Large, iconSize: 17),
                        Ui.T("支持导入 .sas 文件 · 输出图片保存在文档库", "muted-sm")
                    ]
                }
            ]
        };
    }

    private static Node BuildMetrics(LibraryStats stats)
    {
        return new Div
        {
            Class = "metrics-grid",
            Children =
            [
                MetricCard("代码总数", stats.TotalPosts.ToString(), $"已发布代码 · 本周新增 {stats.PostsThisWeek} 篇"),
                MetricCard("输出图表", stats.TotalImages.ToString(), "张输出图表（文档库）"),
                MetricCard("收藏", stats.TotalFavorites.ToString(), "篇已收藏"),
                MetricCard("浏览次数", stats.TotalViews.ToString(), "累计浏览次数")
            ]
        };
    }

    private static Node MetricCard(string label, string value, string context) => new Div
    {
        Class = "metric-card",
        Children =
        [
            Ui.T(label, "metric-label"),
            Ui.T(value, "metric-value"),
            Ui.T(context, "metric-context")
        ]
    };

    private static Node BuildFilters(
        AppStore store,
        LibraryFilter filter,
        string search,
        string category,
        string sort,
        LibraryStats stats,
        IReadOnlyList<string> categoryNames,
        string resultSummary,
        bool hasActiveFilters)
    {
        var categoryOptions = new List<SelectOption>();
        foreach (var name in categoryNames)
        {
            var label = name == LibraryFilter.AllCategories
                ? name
                : $"{name}（{stats.Categories.First(c => c.Name == name).Count}）";
            categoryOptions.Add(new SelectOption(name, label, null, null, true));
        }

        var searchField = new SearchField
        {
            Class = "filter-search",
            Value = search,
            Placeholder = "搜索标题、标签、作者或 SAS 代码，例如：PROC LIFETEST、生存分析、森林图",
            ValueChanged = value => filter.Search.Value = value ?? string.Empty
        };

        var categorySelect = new Select
        {
            Class = "filter-category",
            Options = categoryOptions,
            Value = category,
            Placeholder = "全部分类",
            ValueChanged = value =>
            {
                if (!string.IsNullOrEmpty(value))
                {
                    filter.Category.Value = value;
                }
            }
        };

        var sortSelect = new Select
        {
            Class = "filter-sort",
            Options = SortOptions,
            Value = sort,
            Placeholder = "排序方式",
            ValueChanged = value =>
            {
                if (!string.IsNullOrEmpty(value))
                {
                    filter.Sort.Value = value;
                }
            }
        };

        var summaryRow = new Div
        {
            Class = "filter-summary-row",
            Children =
            [
                Ui.T(resultSummary, "filter-summary"),
                hasActiveFilters
                    ? Ui.Button("清除筛选", ButtonVariant.Ghost, filter.Clear, size: ControlSize.Small)
                    : null
            ]
        };

        return new Div
        {
            Class = "panel filter-panel",
            Children =
            [
                new Div
                {
                    Class = "filter-row",
                    Children = [searchField, categorySelect, sortSelect]
                },
                summaryRow
            ]
        };
    }

    private Node BuildEmpty(AppStore store, string title, string description, bool hasActiveFilters)
    {
        var filter = FavoritesOnly ? store.Favorites : store.Library;
        var actions = new Div
        {
            Class = "empty-actions",
            Children = Ui.Clean(
                Ui.Button(FavoritesOnly ? "上传新代码" : "上传第一份代码", ButtonVariant.Primary, () => store.Navigate(AppStore.UploadKey)),
                hasActiveFilters ? Ui.Button("清除筛选", ButtonVariant.Secondary, filter.Clear) : null)
        };
        return new Div
        {
            Class = "panel",
            Children =
            [
                new Div
                {
                    Class = "empty-box",
                    Children =
                    [
                        new Div { Class = "empty-icon", Children = [Ui.Icon(ArcIcons.Search, 22)] },
                        Ui.T(title, "empty-title"),
                        Ui.T(description, "empty-desc"),
                        actions
                    ]
                }
            ]
        };
    }
}

/// <summary>Virtualize rows within the page scroller so the header and filters scroll with the cards.</summary>
internal sealed partial class LibraryCardGrid : Component
{
    private const int MinWidth = 320;
    private const int CardHeight = 412;
    private const int Gap = 16;
    private const int Stride = CardHeight + Gap;
    private readonly Ref<Element> _canvas = new();
    private int _columns = 1;
    private int _firstRow;
    private int _endRow;
    private double _canvasTop;

    public IReadOnlyList<PostCard> Cards { get; set; } = [];
    public ScrollController Scroller { get; set; } = null!;

    protected override void OnMount()
    {
        Scroller.Scrolled += OnScroll;
        Root!.LayoutCompleted += OnLayout;
    }

    protected override void OnUnmount()
    {
        Scroller.Scrolled -= OnScroll;
        if (Root is { } root)
        {
            root.LayoutCompleted -= OnLayout;
        }
    }

    private void OnLayout(UIRoot root)
    {
        if (_canvas.Current is not { } canvas || Scroller.Element is not { } page)
        {
            return;
        }
        var bounds = canvas.GetBoundingClientRect();
        _canvasTop = bounds.Y - page.GetBoundingClientRect().Y + Scroller.OffsetY;
        UpdateRange(VirtualizingUniformWrapPanel.ComputeColumns(bounds.Width, MinWidth, Gap));
    }

    private void OnScroll(ScrollEvent e) => UpdateRange(_columns);

    private void UpdateRange(int columns)
    {
        var top = Scroller.OffsetY - _canvasTop;
        var bottom = top + Scroller.ViewportSize.Height;
        // Keep one extra row on each side. Scroll within the same range needs no rebuild.
        var first = Math.Max(0, (int)Math.Floor(top / Stride) - 1);
        var end = Math.Max(0, (int)Math.Ceiling(bottom / Stride) + 1);
        if ((_columns, _firstRow, _endRow) == (columns, first, end))
        {
            return;
        }
        (_columns, _firstRow, _endRow) = (columns, first, end);
        InvalidateFromLayout();
    }

    protected override Node Build()
    {
        var rows = (Cards.Count + _columns - 1) / _columns;
        var height = Math.Max(0, rows * Stride - Gap);
        // After filtering or widening the window, never let an old offset extend the new canvas.
        var firstRow = Math.Min(_firstRow, Math.Max(0, rows - 1));
        var grid = new Div
        {
            Class = "cards-grid",
            Style = $"top: {firstRow * Stride}px; grid-template-columns: repeat({_columns}, minmax(0, 1fr)); grid-auto-rows: {CardHeight}px; gap: {Gap}px;"
        };
        var end = Math.Min(Cards.Count, _endRow * _columns);
        for (var i = firstRow * _columns; i < end; i++)
        {
            var card = Cards[i];
            grid.Children.Add(new LibraryCard { Key = $"{card.Post.Id}:{card.Post.UpdatedAt.Ticks}", Card = card });
        }
        return new Div
        {
            Ref = _canvas,
            Style = $"position: relative; flex-shrink: 0; width: 100%; height: {height}px;",
            Children = [grid]
        };
    }
}

internal sealed partial class LibraryCard : Component
{
    private ImageSource? _cover;

    public PostCard Card { get; set; } = null!;

    protected override Node Build()
    {
        var store = Use<AppStore>();
        var isResizing = store.IsResizing.Value;
        var post = Card.Post;
        var updatedText = ImageLoader.RelativeTime(post.UpdatedAt, DateTime.Now);
        var summary = post.Summary;
        var shortSummary = summary.Length <= 46 ? summary : summary[..45].TrimEnd('，', '。', '、', ' ') + "…";

        var coverChildren = new NodeList();
        var hasCover = Card.HasCover;
        if (hasCover && !isResizing && _cover is null && store.Posts.GetCover(post.Id) is { Length: > 0 } cover)
        {
            _cover = ImageSource.FromBytes(cover, $"cover:{post.Id}:{cover.Length}:{post.UpdatedAt.Ticks}");
        }
        if (!isResizing && _cover is not null)
        {
            coverChildren.Add(new Image
            {
                Source = _cover,
                Alt = post.Title,
                Class = "card-cover-img"
            });
        }
        else if (!hasCover)
        {
            coverChildren.Add(Ui.DefaultCover(post.FileName));
        }
        coverChildren.Add(new Div
        {
            Class = post.IsFavorite ? "cover-fav" : "cover-fav cover-fav-off",
            Children = [Ui.Icon(Ui.StarIcon(post.IsFavorite), 14)],
            OnClick = e =>
            {
                e.StopPropagation();
                store.ToggleFavorite(post.Id, post.Title);
            }
        });
        coverChildren.Add(new Div
        {
            Class = "cover-count",
            Children =
            [
                Ui.Icon(post.ImageCount > 0 ? ArcIcons.Image : ArcIcons.SquareCode, 13),
                Ui.T(post.ImageCount > 0 ? $"{post.ImageCount} 张输出" : "默认封面")
            ]
        });

        return new Div
        {
            Class = "post-card",
            OnClick = _ => store.OpenDetail(post.Id),
            Children =
            [
                new Div { Class = hasCover && isResizing ? "card-cover placeholder" : "card-cover", Children = coverChildren },
                new Div
                {
                    Class = "card-body",
                    Children =
                    [
                        Ui.T(post.Title, "card-title"),
                        Ui.T(shortSummary, "card-desc"),
                        new Div
                        {
                            Class = "card-footer",
                            Children =
                            [
                                new Div
                                {
                                    Class = "card-byline",
                                    Children =
                                    [
                                        Ui.Avatar(post.Author, small: false),
                                        new Div
                                        {
                                            Class = "card-byline-text",
                                            Children =
                                            [
                                                Ui.T($"{post.Category} · {post.Author}", "card-meta"),
                                                Ui.T(updatedText, "card-status")
                                            ]
                                        }
                                    ]
                                },
                                new Div
                                {
                                    Class = "card-actions",
                                    Children =
                                    [
                                        Ui.Button("查看代码", ButtonVariant.Secondary, () => store.OpenDetail(post.Id), size: ControlSize.Small, stopPropagation: true),
                                        Ui.Button(null, ButtonVariant.Secondary, () => store.OpenDetail(post.Id, openPreview: true), ArcIcons.Image, ControlSize.Small, disabled: post.ImageCount == 0, ariaLabel: "预览输出图片", iconSize: 15, stopPropagation: true)
                                    ]
                                }
                            ]
                        }
                    ]
                }
            ]
        };
    }
}
