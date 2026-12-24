using AwA.Arc;
using AwAUI.UI;
using AwAUI.Platform;
using SasCodeHub.Services;

namespace SasCodeHub.Views;

public sealed class LibraryFilter
{
    public const string AllCategories = "全部分类";

    public State<string> Search { get; } = new(string.Empty);

    public State<string> Category { get; } = new(AllCategories);

    public State<string> Sort { get; } = new(Models.PostSortKeys.Updated);

    public void Clear()
    {
        Search.Value = string.Empty;
        Category.Value = AllCategories;
        Sort.Value = Models.PostSortKeys.Updated;
    }
}

public sealed class ImageDraftItem
{
    public string? Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "image/png";

    public string Caption { get; set; } = string.Empty;

    public byte[] Data { get; set; } = [];
}

public sealed class UploadForm
{
    public bool IsEditMode { get; set; }

    public string? EditingPostId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string Author { get; set; } = "数据分析师";

    public string Category { get; set; } = "统计分析";

    public string TagsText { get; set; } = string.Empty;

    public string FileName { get; set; } = "program.sas";

    public string Code { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public string SasVersion { get; set; } = "SAS 9.4";

    public List<ImageDraftItem> Images { get; } = [];

    public string? TitleError { get; set; }

    public string? SummaryError { get; set; }

    public string? CodeError { get; set; }

    public string? ImagesError { get; set; }

    public string? GeneralError { get; set; }

    /// <summary>Bumped whenever the form's non-reactive fields change and the page should rebuild.</summary>
    public State<int> Version { get; } = new(0);

    /// <summary>Bumped to push <see cref="Code"/> into the editor (import / edit start).</summary>
    public State<int> CodeRevision { get; } = new(0);

    public State<string> CodeStats { get; } = new("0 行 · 0 字符");

    public State<bool> IsBusy { get; } = new(false);

    public void Touch() => Version.Value++;

    public void ClearErrors()
    {
        TitleError = null;
        SummaryError = null;
        CodeError = null;
        ImagesError = null;
        GeneralError = null;
    }

    public void UpdateCodeStats() => CodeStats.Value = $"{PostService.CountLines(Code)} 行 · {Code.Length} 字符";
}

public sealed record PreviewState(Models.PostDetail Detail, int Index);

/// <summary>Application state shared by the shell and every page.</summary>
public sealed class AppStore
{
    public const string LibraryKey = "library";
    public const string FavoritesKey = "favorites";
    public const string UploadKey = "upload";
    public const string SettingsKey = "settings";
    public const string DetailKey = "detail";

    public IPostService Posts { get; } = AppServices.Posts;

    public State<string> Route { get; } = new(LibraryKey);

    public State<string> DetailId { get; } = new(string.Empty);

    public State<Models.PostDetail?> Detail { get; } = new((Models.PostDetail?)null);

    /// <summary>Bumped after any write so badges, lists and settings reload from SQLite.</summary>
    public State<int> Revision { get; } = new(0);

    public State<bool> SidebarCollapsed { get; } = new(false);

    /// <summary>True while the user is dragging a window edge; pages drop heavy image content for those frames.</summary>
    public State<bool> IsResizing { get; } = new(false);

    public State<bool> IsDark { get; } = new(false);

    public State<string> Appearance { get; } = new("System");

    public State<string> Accent { get; } = new("Violet");

    public State<string> PageTitle { get; } = new("代码仓库");

    public State<string> PageSubtitle { get; } = new("搜索、浏览并预览 SAS 代码与输出图表");

    public State<PreviewState?> Preview { get; } = new((PreviewState?)null);

    public ToastStore Toasts { get; } = new();

    public LibraryFilter Library { get; } = new();

    public LibraryFilter Favorites { get; } = new();

    public UploadForm Upload { get; } = new();

    public string ReturnSection { get; private set; } = LibraryKey;

    public string? EditingPostId { get; private set; }

    public void Bump() => Revision.Value++;

    public void Navigate(string key)
    {
        switch (key)
        {
            case LibraryKey:
                ReturnSection = LibraryKey;
                ShowPage(LibraryKey, "代码仓库", "搜索、浏览并预览 SAS 代码与输出图表");
                break;
            case FavoritesKey:
                ReturnSection = FavoritesKey;
                ShowPage(FavoritesKey, "我的收藏", "常用 SAS 程序与图表，集中放在这里");
                break;
            case UploadKey:
                BeginCreate();
                ShowPage(UploadKey, "上传代码", "发布 SAS 代码、分析说明与输出图表");
                break;
            case SettingsKey:
                Bump();
                ShowPage(SettingsKey, "设置", "外观、数据库文件与示例数据");
                break;
        }
    }

    private void ShowPage(string key, string title, string subtitle)
    {
        Preview.Value = null;
        PageTitle.Value = title;
        PageSubtitle.Value = subtitle;
        Route.Value = key;
    }

    public void OpenDetail(string postId, bool openPreview = false)
    {
        var detail = Posts.GetDetail(postId, countView: true);
        if (detail is null)
        {
            UiFeedback.Error("找不到这篇代码", "它可能已被删除。");
            Bump();
            Navigate(ReturnSection);
            return;
        }

        if (Route.Value is LibraryKey or FavoritesKey)
        {
            ReturnSection = Route.Value;
        }
        Preview.Value = null;
        Detail.Value = detail;
        DetailId.Value = postId;
        PageTitle.Value = "代码详情";
        PageSubtitle.Value = detail.Post.Title;
        Route.Value = DetailKey;
        if (openPreview && detail.Images.Count > 0)
        {
            Preview.Value = new PreviewState(detail, 0);
        }
    }

    public void ReloadDetail()
    {
        if (DetailId.Value.Length == 0)
        {
            return;
        }
        var detail = Posts.GetDetail(DetailId.Value, countView: false);
        if (detail is not null)
        {
            Detail.Value = detail;
        }
    }

    public void BackFromDetail() => Navigate(ReturnSection is FavoritesKey ? FavoritesKey : LibraryKey);

    public void RequestPreview(Models.PostDetail detail, int index)
    {
        if (detail.Images.Count == 0)
        {
            return;
        }
        var clamped = Math.Clamp(index, 0, detail.Images.Count - 1);
        Preview.Value = new PreviewState(detail, clamped);
    }

    public void ClosePreview() => Preview.Value = null;

    public void PreviewStep(int delta)
    {
        var current = Preview.Value;
        if (current is null || current.Detail.Images.Count == 0)
        {
            return;
        }
        var count = current.Detail.Images.Count;
        Preview.Value = current with { Index = ((current.Index + delta) % count + count) % count };
    }

    public void ToggleFavorite()
    {
        var detail = Detail.Value;
        if (detail is null)
        {
            return;
        }
        ToggleFavorite(detail.Post.Id, detail.Post.Title);
    }

    public void ToggleFavorite(string postId, string title)
    {
        var favorite = Posts.ToggleFavorite(postId);
        if (DetailId.Value == postId)
        {
            ReloadDetail();
        }
        Bump();
        UiFeedback.Success(
            favorite ? "已加入收藏" : "已取消收藏",
            favorite ? $"《{title}》会出现在“我的收藏”中。" : $"《{title}》已从收藏中移除。");
    }

    public void DeleteCurrent()
    {
        var detail = Detail.Value;
        if (detail is null)
        {
            return;
        }
        var wasFavorite = detail.Post.IsFavorite;
        var title = detail.Post.Title;
        if (!Posts.Delete(detail.Post.Id))
        {
            UiFeedback.Warning("记录已不存在", "这篇代码可能已经被删除。");
        }
        else
        {
            UiFeedback.Success("代码已删除", $"《{title}》的代码与输出图片已从目录库和文档库中移除。");
        }
        Bump();
        Detail.Value = null;
        Navigate(ReturnSection is FavoritesKey && wasFavorite ? FavoritesKey : ReturnSection);
    }

    public void BeginCreate()
    {
        var form = Upload;
        form.IsEditMode = false;
        form.EditingPostId = null;
        EditingPostId = null;
        form.Title = string.Empty;
        form.Summary = string.Empty;
        form.Author = "数据分析师";
        form.Category = "统计分析";
        form.TagsText = string.Empty;
        form.FileName = "program.sas";
        form.Code = string.Empty;
        form.Notes = string.Empty;
        form.SasVersion = "SAS 9.4";
        form.Images.Clear();
        form.ClearErrors();
        form.IsBusy.Value = false;
        form.UpdateCodeStats();
        form.CodeRevision.Value++;
        form.Touch();
    }

    public void BeginEdit(Models.PostDetail detail)
    {
        var post = detail.Post;
        var doc = detail.Document;
        var form = Upload;
        form.IsEditMode = true;
        form.EditingPostId = post.Id;
        EditingPostId = post.Id;
        form.Title = post.Title;
        form.Summary = post.Summary;
        form.Author = post.Author;
        form.Category = post.Category;
        form.TagsText = string.Join(", ", post.Tags);
        form.FileName = string.IsNullOrWhiteSpace(doc.FileName) ? post.FileName : doc.FileName;
        form.Code = doc.Code;
        form.Notes = doc.Notes;
        form.SasVersion = string.IsNullOrWhiteSpace(doc.SasVersion) ? "SAS 9.4" : doc.SasVersion;
        form.Images.Clear();
        foreach (var image in detail.Images)
        {
            form.Images.Add(new ImageDraftItem
            {
                Id = image.Id,
                FileName = image.FileName,
                ContentType = image.ContentType,
                Caption = string.IsNullOrWhiteSpace(image.Caption) ? $"输出图表 {form.Images.Count + 1}" : image.Caption,
                Data = image.Data
            });
        }
        form.ClearErrors();
        form.IsBusy.Value = false;
        form.UpdateCodeStats();
        form.CodeRevision.Value++;
        form.Touch();
        Preview.Value = null;
        PageTitle.Value = "编辑代码";
        PageSubtitle.Value = $"修改《{post.Title}》的代码、信息与输出图片";
        Route.Value = UploadKey;
    }

    public void OnUploadSaved(string postId, bool isNew)
    {
        Upload.IsEditMode = false;
        Upload.EditingPostId = null;
        EditingPostId = null;
        Bump();
        if (isNew)
        {
            ReturnSection = LibraryKey;
        }
        OpenDetail(postId);
        if (isNew)
        {
            UiFeedback.Success("代码已发布", "SAS 代码已写入目录库和文档库。");
        }
        else
        {
            UiFeedback.Success("修改已保存", "代码、说明与输出图片已同步更新。");
        }
    }

    public void OnUploadCancelled()
    {
        if (EditingPostId is { } id)
        {
            EditingPostId = null;
            Upload.IsEditMode = false;
            OpenDetail(id);
        }
        else
        {
            Navigate(ReturnSection);
        }
    }

    public void ResetDemoData()
    {
        try
        {
            Posts.ResetDemoData();
            Bump();
            UiFeedback.Success("示例数据已恢复", "已重新载入 6 篇示例 SAS 代码与 11 张输出图表。");
        }
        catch (Exception ex)
        {
            UiFeedback.Error("恢复示例数据失败", ex.Message);
        }
    }

    public void ClearAllData()
    {
        try
        {
            Posts.ClearAll();
            Bump();
            UiFeedback.Success("数据已清空", "目录库与文档库中的代码、标签和图片已全部移除。");
        }
        catch (Exception ex)
        {
            UiFeedback.Error("清空数据失败", ex.Message);
        }
    }

    // ------------------------------------------------------------- theming

    public void ApplyTheme(string appearance, string? accentHex)
    {
        var dark = appearance switch
        {
            "Dark" => true,
            "Light" => false,
            _ => SystemPrefersDark()
        };
        ArcTheme.Apply(t =>
        {
            t.Appearance(dark ? ArcAppearance.Dark : ArcAppearance.Light);
            t.CornerScale(0.62);
            if (!string.IsNullOrWhiteSpace(accentHex))
            {
                try
                {
                    t.Accent(accentHex);
                }
                catch (Exception)
                {
                    t.Accent(ArcAccentPreset.Violet);
                }
            }
            else
            {
                t.Accent(ArcAccentPreset.Violet);
            }
        });
        Appearance.Value = appearance;
        IsDark.Value = dark;
    }

    public void ToggleTheme()
    {
        var next = IsDark.Value ? "Light" : "Dark";
        Appearance.Value = next;
        ApplyTheme(next, Settings.AppSettings.Current.Accent ?? AccentHex(Accent.Value));
        Settings.AppSettings.Current.Appearance = next;
        Settings.AppSettings.Current.Accent = AccentHex(Accent.Value);
        Settings.AppSettings.Current.Save();
    }

    public void SetAppearance(string appearance)
    {
        ApplyTheme(appearance, AccentHex(Accent.Value));
        Settings.AppSettings.Current.Appearance = appearance;
        Settings.AppSettings.Current.Accent = AccentHex(Accent.Value);
        Settings.AppSettings.Current.Save();
    }

    public void SetAccent(string presetName)
    {
        Accent.Value = presetName;
        var hex = AccentHex(presetName);
        ApplyTheme(Appearance.Value, hex);
        Settings.AppSettings.Current.Appearance = Appearance.Value;
        Settings.AppSettings.Current.Accent = hex;
        Settings.AppSettings.Current.Save();
    }

    public static string AccentHex(string presetName)
    {
        var preset = Enum.TryParse<ArcAccentPreset>(presetName, out var parsed) ? parsed : ArcAccentPreset.Violet;
        return ArcPalette.GetSeed(preset).ToString();
    }

    public static string AccentNameFromSeed(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return ArcAccentPreset.Violet.ToString();
        }
        foreach (var preset in Enum.GetValues<ArcAccentPreset>())
        {
            if (string.Equals(ArcPalette.GetSeed(preset).ToString(), hex, StringComparison.OrdinalIgnoreCase))
            {
                return preset.ToString();
            }
        }
        return ArcAccentPreset.Violet.ToString();
    }

    public static bool SystemPrefersDark()
    {
        try
        {
            var preference = Application.Current?.Platform.Get<IAppearancePreference>();
            return preference?.PrefersDark ?? false;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
