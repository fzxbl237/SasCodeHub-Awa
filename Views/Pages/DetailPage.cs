using System.Text;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Models;
using SasCodeHub.Services;
using SasCodeHub.Syntax;

namespace SasCodeHub.Views.Pages;

/// <summary>The detail page: metadata, SAS source, output gallery and actions for one post.</summary>
public sealed partial class DetailPage : Component
{
    private readonly State<bool> _deleteOpen = new(false);

    protected override Node Build()
    {
        var store = Use<AppStore>();
        var detail = store.Detail.Value;
        if (detail is null)
        {
            return new Div
            {
                Class = "page-scroll",
                Children = [new Div { Class = "page-inner", Children = [Ui.T("找不到这篇代码。", "muted")] }]
            };
        }

        var post = detail.Post;
        var doc = detail.Document;
        var images = detail.Images;
        var fileName = string.IsNullOrWhiteSpace(doc.FileName) ? post.FileName : doc.FileName;
        var code = doc.Code;
        var notes = doc.Notes;
        var sasVersion = string.IsNullOrWhiteSpace(doc.SasVersion) ? "SAS 9.4" : doc.SasVersion;
        var codeHeight = Math.Clamp(post.LineCount * 22 + 40, 240, 660);
        var updatedText = post.UpdatedAt.ToString("yyyy-MM-dd HH:mm");
        var createdText = post.CreatedAt.ToString("yyyy-MM-dd");
        var metaText = $"{post.Author} · 更新于 {updatedText}";
        var revisionText = $"第 {Math.Max(1, doc.Revision)} 版";
        var statsText = $"{post.Views} 次浏览 · {post.LineCount} 行代码 · {images.Count} 张输出";
        var cover = images.Count > 0 ? images[0] : null;
        var coverCaption = cover is null
            ? "暂无输出图片"
            : string.IsNullOrWhiteSpace(cover.Caption) ? "输出图表 1" : cover.Caption;
        var coverMeta = cover is null ? string.Empty : $"{cover.FileName} · {ImageLoader.FormatBytes(cover.Data.Length)}";
        var previewLabel = $"预览输出（{images.Count}）";
        var isFavorite = post.IsFavorite;
        var isResizing = store.IsResizing.Value;

        var inner = new Div { Class = "page-inner" };
        inner.Children.Add(new Div
        {
            Class = "back-row",
            Children = [Ui.Button("返回代码列表", ButtonVariant.Ghost, store.BackFromDetail, ArcIcons.ArrowLeft, ControlSize.Small, iconSize: 15)]
        });
        inner.Children.Add(BuildHeader(store, detail, post, fileName, images.Count, revisionText, metaText, statsText, previewLabel, isFavorite));
        inner.Children.Add(BuildBody(store, detail, post, doc, code, notes, fileName, sasVersion, createdText, updatedText, statsText, codeHeight, coverCaption, coverMeta, isResizing));

        var root = new Div
        {
            Class = "page-scroll",
            Children = [inner]
        };

        // The scroll area fills the page; the confirmation dialog sits above it as an absolutely positioned overlay.
        var wrapper = new Div
        {
            Class = "page-host",
            Children = [root]
        };
        if (_deleteOpen.Value)
        {
            wrapper.Children.Add(BuildDeleteDialog(store, detail, post, statsText));
        }
        return wrapper;
    }

    private Node BuildHeader(
        AppStore store,
        PostDetail detail,
        CodePost post,
        string fileName,
        int imageCount,
        string revisionText,
        string metaText,
        string statsText,
        string previewLabel,
        bool isFavorite)
    {
        var badges = new Div { Class = "badge-row" };
        badges.Children.Add(Ui.Badge(post.Category, BadgeVariant.Accent));
        badges.Children.Add(Ui.Badge(revisionText, BadgeVariant.Secondary));
        if (isFavorite)
        {
            badges.Children.Add(Ui.Badge("已收藏", BadgeVariant.Warning));
        }

        var meta = new Div
        {
            Class = "detail-meta",
            Children =
            [
                Ui.Avatar(post.Author, small: false),
                Ui.T(metaText),
                Ui.T("·", "dot"),
                Ui.T(statsText)
            ]
        };

        var tags = new Div { Class = "tag-row" };
        foreach (var tag in post.Tags)
        {
            tags.Children.Add(Ui.Badge(tag, BadgeVariant.Outline));
        }

        var favoriteChildren = new NodeList();
        favoriteChildren.Add(Ui.Icon(Ui.StarIcon(isFavorite), 15));
        favoriteChildren.Add(Ui.T(isFavorite ? "已收藏" : "收藏"));

        var actions = new Div
        {
            Class = "action-row",
            Children =
            [
                Ui.Button(previewLabel, ButtonVariant.Primary, () => store.RequestPreview(detail, 0), ArcIcons.Image, ControlSize.Medium, disabled: imageCount == 0, iconSize: 16),
                Ui.Button("编辑", ButtonVariant.Secondary, () => store.BeginEdit(detail), ArcIcons.Pencil, ControlSize.Medium, iconSize: 15),
                Ui.Button("复制代码", ButtonVariant.Secondary, () => _ = CopyCodeAsync(detail.Document.Code, fileName), ArcIcons.Copy, ControlSize.Medium, iconSize: 15),
                new AwA.Arc.Button
                {
                    Variant = ButtonVariant.Secondary,
                    Size = ControlSize.Medium,
                    Children = favoriteChildren,
                    OnClick = _ => store.ToggleFavorite()
                },
                Ui.Button("导出 .sas", ButtonVariant.Secondary, () => _ = ExportCodeAsync(fileName, detail.Document.Code), ArcIcons.Download, ControlSize.Medium, iconSize: 15),
                Ui.Button("删除", ButtonVariant.Danger, () => _deleteOpen.Value = true, ArcIcons.Trash2, ControlSize.Medium, iconSize: 15)
            ]
        };

        return new Div
        {
            Class = "detail-header",
            Children =
            [
                badges,
                Ui.T(post.Title, "detail-title"),
                Ui.T(post.Summary, "detail-summary"),
                meta,
                tags,
                actions
            ]
        };
    }

    private Node BuildBody(
        AppStore store,
        PostDetail detail,
        CodePost post,
        CodeDocument doc,
        string code,
        string notes,
        string fileName,
        string sasVersion,
        string createdText,
        string updatedText,
        string statsText,
        double codeHeight,
        string coverCaption,
        string coverMeta,
        bool isResizing)
    {
        var images = detail.Images;

        // ---- left column: code and notes
        var codeHead = new Div
        {
            Class = "code-head",
            Children =
            [
                new Div
                {
                    Class = "code-file",
                    Children =
                    [
                        Ui.Icon(ArcIcons.SquareCode, 15),
                        Ui.T(fileName, "code-file-name"),
                        Ui.Badge("SAS", BadgeVariant.Secondary)
                    ]
                },
                Ui.Button("复制代码", ButtonVariant.Ghost, () => _ = CopyCodeAsync(code, fileName), ArcIcons.Copy, ControlSize.Small, iconSize: 14)
            ]
        };

        var editor = new CodeEditor
        {
            Key = "detail-editor:" + post.Id,
            Text = code,
            LanguageId = "sas",
            IsReadOnly = true,
            ShowLineNumbers = true,
            WordWrap = false,
            ShowMinimap = false,
            Borderless = true,
            FontSize = 13,
            LineHeightPx = 22,
            FontFamily = ["Cascadia Mono", "Microsoft YaHei", "Consolas"],
            InlineStyle = $"height: {codeHeight:0}px; width: 100%;"
        };

        // Register the SAS tokenizer before the editor mounts so its initial language sync resolves "sas".
        SasCodeEditorSyntax.Attach(editor);

        var codePanel = new Div
        {
            Class = "panel code-panel",
            Children =
            [
                codeHead,
                new Div { Class = "code-host", Children = [editor] }
            ]
        };

        var notesPanel = new Div
        {
            Class = "panel notes-panel",
            Children =
            [
                Ui.T("分析说明", "eyebrow"),
                Ui.T(string.IsNullOrWhiteSpace(notes) ? "这篇代码还没有补充分析说明。" : notes, "notes-text")
            ]
        };

        var leftCol = new Div { Class = "detail-col", Children = [codePanel, notesPanel] };

        // ---- right column: gallery, metadata, related
        var galleryChildren = new NodeList
        {
            new Div
            {
                Class = "gallery-head",
                Children =
                [
                    Ui.T("输出图表", "section-title"),
                    Ui.T(statsText, "gallery-stats")
                ]
            }
        };

        if (images.Count > 0)
        {
            var cover = images[0];
            var coverChildren = new NodeList();
            if (!isResizing)
            {
                coverChildren.Add(new Image
                {
                    Source = ImageSource.FromBytes(cover.Data, $"detail-cover:{cover.Id}:{cover.Data.Length}"),
                    Alt = coverCaption,
                    Class = "media-cover-img"
                });
            }
            coverChildren.Add(new Div
            {
                Class = "media-zoom",
                Children = [Ui.Icon(ArcIcons.Maximize2, 13), Ui.T("点击放大")]
            });
            var coverNode = new Div
            {
                Class = "media-cover",
                Children = coverChildren,
                OnClick = _ => store.RequestPreview(detail, 0)
            };
            galleryChildren.Add(coverNode);
            galleryChildren.Add(new Div
            {
                Class = "media-caption",
                Children =
                [
                    Ui.T(coverCaption, "media-caption-title"),
                    Ui.T(coverMeta, "media-caption-meta")
                ]
            });

            var thumbs = new Div { Class = "thumb-row" };
            for (var i = 0; i < images.Count; i++)
            {
                var image = images[i];
                var index = i;
                var caption = string.IsNullOrWhiteSpace(image.Caption) ? $"输出图表 {i + 1}" : image.Caption;
                var thumbChildren = new NodeList();
                if (!isResizing)
                {
                    thumbChildren.Add(new Image
                    {
                        Source = ImageSource.FromBytes(image.Data, $"detail-thumb:{image.Id}:{image.Data.Length}"),
                        Alt = caption,
                        Class = "thumb-img"
                    });
                }
                var thumb = new Div
                {
                    Class = "thumb-btn",
                    Children =
                    [
                        new Div
                        {
                            Class = "thumb-frame",
                            Children = thumbChildren
                        }
                    ],
                    OnClick = _ => store.RequestPreview(detail, index)
                };
                thumbs.Children.Add(thumb);
            }
            galleryChildren.Add(thumbs);
        }
        else
        {
            galleryChildren.Add(new Div
            {
                Class = "empty-box",
                Children =
                [
                    new Div { Class = "empty-icon", Children = [Ui.Icon(ArcIcons.Image, 22)] },
                    Ui.T("还没有输出图片", "empty-title"),
                    Ui.T("编辑这篇代码，上传 SAS 运行输出的图表。", "empty-desc")
                ]
            });
        }

        var galleryPanel = new Div { Class = "panel gallery-panel", Children = galleryChildren };

        var infoPanel = new Div
        {
            Class = "panel info-panel",
            Children =
            [
                Ui.T("代码信息", "section-title"),
                InfoGrid(
                    ("作者", post.Author),
                    ("分类", post.Category),
                    ("文件名称", fileName),
                    ("SAS 版本", sasVersion),
                    ("代码行数", post.LineCount.ToString()),
                    ("创建时间", createdText),
                    ("最近更新", updatedText),
                    ("浏览次数", post.Views.ToString()))
            ]
        };

        var rightChildren = new NodeList { galleryPanel, infoPanel };

        var related = store.Posts.GetRelated(post.Id, 3);
        if (related.Count > 0)
        {
            var relatedPanel = new Div { Class = "panel related-panel" };
            relatedPanel.Children.Add(Ui.T("相关代码", "section-title"));
            foreach (var item in related)
            {
                relatedPanel.Children.Add(new Div
                {
                    Class = "related-item",
                    Children =
                    [
                        new Div
                        {
                            Class = "related-text",
                            Children =
                            [
                                Ui.T(item.Title, "related-title"),
                                Ui.T($"{item.Category} · {item.ImageCount} 张输出 · {item.Views} 次浏览", "related-meta")
                            ]
                        },
                        Ui.Icon(ArcIcons.ChevronRight, 16)
                    ],
                    OnClick = _ => store.OpenDetail(item.Id)
                });
            }
            rightChildren.Add(relatedPanel);
        }

        var rightCol = new Div { Class = "detail-col", Children = rightChildren };

        return new Div
        {
            Class = "detail-body",
            Children = [leftCol, rightCol]
        };
    }

    private static Node InfoGrid(params (string Label, string Value)[] rows)
    {
        var grid = new Div { Class = "info-grid" };
        foreach (var (label, value) in rows)
        {
            grid.Children.Add(Ui.T(label, "info-label"));
            grid.Children.Add(Ui.T(value, "info-value"));
        }
        return grid;
    }

    private Node BuildDeleteDialog(AppStore store, PostDetail detail, CodePost post, string statsText)
    {
        return new Div
        {
            Class = "dialog-scrim",
            Children =
            [
                new Div
                {
                    Class = "dialog-panel",
                    Children =
                    [
                        Ui.T("删除这篇代码？", "dialog-title"),
                        Ui.T($"《{post.Title}》的完整 SAS 代码与 {detail.Images.Count} 张输出图片将同时从目录库和文档库中移除，此操作无法撤销。", "dialog-desc"),
                        new Div
                        {
                            Class = "danger-note",
                            Children =
                            [
                                new Div
                                {
                                    Class = "col",
                                    Children =
                                    [
                                        Ui.T(post.Title, "warn-note-title"),
                                        Ui.T(statsText, "warn-note-text")
                                    ]
                                }
                            ]
                        },
                        new Div
                        {
                            Class = "dialog-actions",
                            Children =
                            [
                                Ui.Button("取消", ButtonVariant.Secondary, () => _deleteOpen.Value = false),
                                Ui.Button("删除代码与图片", ButtonVariant.Danger, () =>
                                {
                                    _deleteOpen.Value = false;
                                    store.DeleteCurrent();
                                })
                            ]
                        }
                    ],
                    OnClick = e => e.StopPropagation()
                }
            ],
            OnClick = _ => _deleteOpen.Value = false
        };
    }

    private async Task CopyCodeAsync(string code, string fileName)
    {
        try
        {
            await Platform.Clipboard.SetTextAsync(code);
            UiFeedback.Success("代码已复制", $"{fileName} 已复制到剪贴板。");
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法访问剪贴板", ex.Message);
        }
    }

    private async Task ExportCodeAsync(string fileName, string code)
    {
        try
        {
            var options = new FilePickerOptions
            {
                Title = "导出 SAS 代码",
                SuggestedFileName = fileName,
                DefaultExtension = "sas"
            };
            var sasType = new FilePickerFileType("SAS 程序");
            sasType.Patterns.Add("*.sas");
            options.FileTypes.Add(sasType);

            var result = await Platform.Files.PickSaveFileAsync(options);
            if (result.Status != PickerStatus.Ok || result.Value is null)
            {
                return;
            }
            await using var stream = await result.Value.OpenWriteAsync();
            stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(code);
            UiFeedback.Success("已导出 SAS 文件", $"{fileName} 已保存到 {result.Value.Name}。");
        }
        catch (Exception ex)
        {
            UiFeedback.Error("导出失败", ex.Message);
        }
    }
}
