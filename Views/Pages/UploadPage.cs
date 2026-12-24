using System.Text;
using AwA.Arc;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Models;
using SasCodeHub.Services;
using SasCodeHub.Syntax;
using Input = AwA.Arc.Input;

namespace SasCodeHub.Views.Pages;

/// <summary>The publish / edit page: metadata form, SAS code editor, output image staging and the sticky action bar.</summary>
public sealed partial class UploadPage : Component
{
    private static readonly IReadOnlyList<SelectOption> CategoryOptions = new SelectOption[]
    {
        new("统计分析", "统计分析"),
        new("生存分析", "生存分析"),
        new("回归建模", "回归建模"),
        new("临床试验", "临床试验"),
        new("统计建模", "统计建模"),
        new("数据可视化", "数据可视化"),
        new("肿瘤分析", "肿瘤分析"),
        new("数据清洗", "数据清洗"),
        new("宏与自动化", "宏与自动化")
    };

    private const string ImagesHint =
        "支持 PNG、JPG、WebP、BMP 或 GIF，单张不超过 8 MB，最多 8 张。可按 Ctrl+V 直接粘贴剪贴板图片；第一张图片作为卡片封面，不上传时使用默认封面。";

    private const string CodePlaceholderText =
        "在这里粘贴 SAS 程序，例如：\n\nproc lifetest data=adtte plots=(survival(atrisk=0 to 36 by 6));\n    time aval * cnsr(1);\n    strata trt / test=logrank;\nrun;";

    private const string TagHint = "用逗号分隔，最多 8 个标签，例如：生存分析, PROC LIFETEST, 风险表";

    // The code editor is only re-created when the form pushes a new code revision (create / edit / import).
    // Every build hands the editor the current form.Code: after a user edit the mounted editor's last prop text
    // already equals form.Code, so prop adoption is a no-op; after an import / edit load the new text is applied.
    private int _lastCodeRevision = -1;
    private AppStore? _store;

    protected override void OnMount()
    {
        if (Root is { } root)
        {
            root.Input.PreviewKeyDown += OnPreviewKeyDown;
        }
    }

    protected override void OnUnmount()
    {
        if (Root is { } root)
        {
            root.Input.PreviewKeyDown -= OnPreviewKeyDown;
        }
    }

    protected override Node Build()
    {
        var store = Use<AppStore>();
        _store = store;
        var form = store.Upload;

        var revision = form.CodeRevision.Value;
        _ = form.Version.Value;
        _ = form.CodeStats.Value;
        var isBusy = form.IsBusy.Value;

        var editMode = form.IsEditMode;
        var heading = editMode ? "编辑 SAS 代码" : "上传 SAS 代码";
        var description = editMode
            ? "修改代码、说明或输出图片；保存后会同时更新目录库中的索引与文档库中的文档。"
            : "填写代码信息，粘贴或导入 SAS 程序，按需上传运行输出的统计图表。";
        var submitLabel = editMode ? "保存修改" : "发布代码";

        var inner = new Div { Class = "page-inner upload-inner" };
        inner.Children.Add(new Div
        {
            Class = "upload-head",
            Children =
            [
                Ui.T("PUBLISH", "eyebrow"),
                Ui.T(heading, "hero-title"),
                Ui.T(description, "hero-desc")
            ]
        });

        if (!string.IsNullOrEmpty(form.GeneralError))
        {
            inner.Children.Add(new Div
            {
                Class = "error-box",
                Children =
                [
                    Ui.Icon(ArcIcons.CircleAlert, 17),
                    Ui.T(form.GeneralError, "grow")
                ]
            });
        }

        var left = new Div
        {
            Class = "stack-16",
            Children =
            [
                BuildInfoPanel(form),
                BuildCodePanel(form, revision)
            ]
        };

        var right = new Div
        {
            Class = "stack-16",
            Children =
            [
                BuildImagesPanel(form),
                BuildStorageNote()
            ]
        };

        inner.Children.Add(new Div
        {
            Class = "upload-grid",
            Children = [left, right]
        });

        return new Div
        {
            Class = "upload-layout",
            Children =
            [
                new Div { Class = "upload-scroll", Children = [inner] },
                BuildActionBar(store, form, isBusy, submitLabel)
            ]
        };
    }

    // ------------------------------------------------------------- left column

    private static Node BuildInfoPanel(UploadForm form)
    {
        var titleInput = new Input
        {
            Value = form.Title,
            Placeholder = "例如：Kaplan-Meier 生存曲线与风险表",
            Invalid = !string.IsNullOrEmpty(form.TitleError),
            Rest = MaxLength(80),
            ValueChanged = value =>
            {
                form.Title = value ?? string.Empty;
                if (!string.IsNullOrEmpty(form.TitleError) && form.Title.Trim().Length >= 2)
                {
                    form.TitleError = null;
                    form.Touch();
                }
            }
        };

        var authorInput = new Input
        {
            Value = form.Author,
            Placeholder = "你的名字或团队",
            Rest = MaxLength(30),
            ValueChanged = value => form.Author = value ?? string.Empty
        };

        var categorySelect = new Select
        {
            Options = CategoryOptions,
            Value = form.Category,
            Placeholder = "选择分类",
            ValueChanged = value =>
            {
                if (!string.IsNullOrEmpty(value))
                {
                    form.Category = value;
                }
            }
        };

        var tagsInput = new Input
        {
            Value = form.TagsText,
            Placeholder = "生存分析, PROC LIFETEST, 风险表",
            ValueChanged = value => form.TagsText = value ?? string.Empty
        };

        var summaryInput = new Textarea
        {
            Value = form.Summary,
            Placeholder = "用一两句话说明这段 SAS 代码解决什么问题、输出什么结果。",
            Rows = 4,
            MaxLength = 240,
            Invalid = !string.IsNullOrEmpty(form.SummaryError),
            ValueChanged = value =>
            {
                form.Summary = value ?? string.Empty;
                if (!string.IsNullOrEmpty(form.SummaryError) && form.Summary.Trim().Length >= 4)
                {
                    form.SummaryError = null;
                    form.Touch();
                }
            }
        };

        return new Div
        {
            Class = "panel form-panel",
            Children =
            [
                new Div
                {
                    Class = "form-title",
                    Children =
                    [
                        Ui.T("基本信息", "section-title"),
                        Ui.T("这些字段会写入 SQLite，并用于搜索、分类和排序。", "muted")
                    ]
                },
                new Div
                {
                    Class = "form-grid",
                    Children =
                    [
                        FormField("标题", "form-span", titleInput, error: form.TitleError),
                        FormField("作者", null, authorInput),
                        FormField("分类", null, categorySelect),
                        FormField("标签", "form-span", tagsInput, description: TagHint),
                        FormField("摘要", "form-span", summaryInput, error: form.SummaryError)
                    ]
                }
            ]
        };
    }

    private Node BuildCodePanel(UploadForm form, int revision)
    {
        var isNewEditor = revision != _lastCodeRevision;
        _lastCodeRevision = revision;

        var editor = new CodeEditor
        {
            Key = "upload-editor:" + revision,
            Text = form.Code,
            LanguageId = "sas",
            IsReadOnly = false,
            ShowLineNumbers = true,
            WordWrap = false,
            ShowMinimap = false,
            Borderless = true,
            FontSize = 13,
            LineHeightPx = 22,
            FontFamily = ["Cascadia Mono", "Microsoft YaHei", "Consolas"],
            InlineStyle = "height: 430px; width: 100%;",
            OnTextChanged = text => OnCodeChanged(form, text)
        };
        if (isNewEditor)
        {
            // Register the SAS tokenizer before the editor mounts so its initial language sync resolves "sas".
            SasCodeEditorSyntax.Attach(editor);
        }

        var codeBoxChildren = new NodeList { editor };
        if (form.Code.Length == 0)
        {
            codeBoxChildren.Add(new Div
            {
                Class = "code-placeholder",
                Children = [Ui.T(CodePlaceholderText)]
            });
        }

        var stackChildren = new NodeList
        {
            new Div { Class = "code-box", Children = codeBoxChildren }
        };
        if (!string.IsNullOrEmpty(form.CodeError))
        {
            stackChildren.Add(Ui.T(form.CodeError, "code-error"));
        }

        return new Div
        {
            Class = "panel form-panel",
            Children =
            [
                new Div
                {
                    Class = "form-panel-head",
                    Children =
                    [
                        new Div
                        {
                            Class = "form-title",
                            Children =
                            [
                                Ui.T("SAS 代码", "section-title"),
                                Ui.T("粘贴代码或导入 .sas 文件；发布后保存在文档库的代码文档中。", "muted")
                            ]
                        },
                        Ui.Button("导入 .sas 文件", ButtonVariant.Secondary, () => _ = PickCodeAsync(form), ArcIcons.Upload, ControlSize.Small, iconSize: 14)
                    ]
                },
                new Div { Class = "code-stack", Children = stackChildren },
                new Div
                {
                    Class = "code-foot",
                    Children =
                    [
                        Ui.T("支持 PROC、DATA 步、宏与 ODS 语句；最多 30 万个字符。", "hint-xs"),
                        Ui.T(form.CodeStats.Value, "code-stats")
                    ]
                }
            ]
        };
    }

    // ------------------------------------------------------------ right column

    private Node BuildImagesPanel(UploadForm form)
    {
        var children = new NodeList
        {
            new Div
            {
                Class = "form-panel-head",
                Children =
                [
                    new Div
                    {
                        Class = "form-title",
                        Children =
                        [
                            Ui.T("输出图片（可选）", "section-title"),
                            Ui.T(ImagesHint, "muted")
                        ]
                    },
                    Ui.Badge($"{form.Images.Count} / {PostService.MaxImages}", BadgeVariant.Accent)
                ]
            },
            new Div
            {
                Class = "picker-box",
                Children =
                [
                    new Div { Class = "picker-icon", Children = [Ui.Icon(ArcIcons.CloudUpload, 21)] },
                    Ui.T("添加 SAS 运行输出的图表", "picker-title"),
                    Ui.T("选择 PNG、JPG、WebP、BMP 或 GIF 文件，或按 Ctrl+V 粘贴", "picker-sub"),
                    Ui.Button("选择图片", ButtonVariant.Secondary, () => _ = PickImagesAsync(form), ArcIcons.Image, ControlSize.Small, cls: "picker-btn", iconSize: 14)
                ]
            }
        };

        if (form.Images.Count == 0)
        {
            children.Add(new Div
            {
                Class = "default-cover-note",
                Children =
                [
                    new Div { Class = "draft-cover", Children = [Ui.DefaultCover(form.FileName, 18)] },
                    new Div
                    {
                        Class = "default-cover-text",
                        Children =
                        [
                            Ui.T("未上传图片时使用默认封面", "default-cover-title"),
                            Ui.T("卡片会展示带文件名与代码图标的默认封面，之后可随时编辑补充输出图片。", "muted-sm")
                        ]
                    }
                ]
            });
        }

        if (!string.IsNullOrEmpty(form.ImagesError))
        {
            children.Add(new Div
            {
                Class = "error-box",
                Children =
                [
                    Ui.Icon(ArcIcons.CircleAlert, 15),
                    Ui.T(form.ImagesError, "grow")
                ]
            });
        }

        if (form.Images.Count > 0)
        {
            var list = new Div { Class = "draft-list" };
            for (var i = 0; i < form.Images.Count; i++)
            {
                list.Children.Add(BuildDraftItem(form, form.Images[i], i));
            }
            children.Add(list);
        }

        return new Div { Class = "panel form-panel", Children = children };
    }

    private Node BuildDraftItem(UploadForm form, ImageDraftItem item, int index)
    {
        var isCover = index == 0;
        var coverKey = $"draft:{item.FileName}:{item.Data.Length}:{index}";
        var coverChildren = new NodeList
        {
            new Image
            {
                Source = ImageSource.FromBytes(item.Data, coverKey),
                Class = "draft-cover-img"
            }
        };
        if (isCover)
        {
            coverChildren.Add(new Div
            {
                Class = "draft-cover-badge",
                Children = [Ui.T("封面")]
            });
        }

        var removeButton = new Div
        {
            Class = "icon-btn small danger",
            Children = [Ui.Icon(ArcIcons.Trash2, 14)],
            OnClick = _ => RemoveImage(form, item)
        };
        removeButton.Attributes["aria-label"] = "移除这张图片";

        var captionInput = new Input
        {
            Value = item.Caption,
            Placeholder = "图片说明，例如：试验组 vs 对照组生存曲线",
            Size = ControlSize.Small,
            Rest = MaxLength(80),
            ValueChanged = value => item.Caption = value ?? string.Empty
        };

        var bottomChildren = new NodeList
        {
            Ui.T($"{item.FileName} · {ImageLoader.FormatBytes(item.Data.Length)}", "draft-meta")
        };
        if (!isCover)
        {
            bottomChildren.Add(Ui.Button("设为封面", ButtonVariant.Ghost, () => SetCover(form, item), size: ControlSize.Small));
        }

        return new Div
        {
            Class = "draft-item",
            Children =
            [
                new Div { Class = "draft-cover", Children = coverChildren },
                new Div
                {
                    Class = "draft-info",
                    Children =
                    [
                        new Div
                        {
                            Class = "draft-top",
                            Children =
                            [
                                Ui.T(item.FileName, "draft-name"),
                                removeButton
                            ]
                        },
                        captionInput,
                        new Div { Class = "draft-bottom", Children = bottomChildren }
                    ]
                }
            ]
        };
    }

    private static Node BuildStorageNote() => new Div
    {
        Class = "panel storage-note",
        Children =
        [
            new Div
            {
                Class = "storage-note-head",
                Children =
                [
                    Ui.Icon(ArcIcons.Database, 16, "accent-icon"),
                    Ui.T("双数据库如何分工", "section-title-sm")
                ]
            },
            Ui.T("目录库保存标题、摘要、作者、分类、标签、收藏、浏览量与搜索索引；文档库以文档形式保存完整 SAS 源码、分析说明和输出图片的二进制内容。", "muted notes-line"),
            Ui.T("保存或删除时两边同步更新，详情页会把它们重新组合成一篇完整的代码。", "muted-sm notes-line")
        ]
    };

    private Node BuildActionBar(AppStore store, UploadForm form, bool isBusy, string submitLabel)
    {
        var submit = new AwA.Arc.Button
        {
            Variant = ButtonVariant.Primary,
            Size = ControlSize.Medium,
            IsLoading = isBusy,
            Disabled = isBusy,
            Children = new NodeList
            {
                Ui.Icon(ArcIcons.Upload, 16),
                Ui.T(submitLabel)
            },
            OnClick = _ =>
            {
                if (!isBusy)
                {
                    Submit(store);
                }
            }
        };

        return new Div
        {
            Class = "upload-bar",
            Children =
            [
                Ui.T("发布前会校验标题、摘要和 SAS 代码；输出图片可选，未上传时卡片会使用默认封面。", "upload-bar-hint"),
                new Div
                {
                    Class = "upload-bar-actions",
                    Children =
                    [
                        Ui.Button("取消", ButtonVariant.Secondary, store.OnUploadCancelled),
                        submit
                    ]
                }
            ]
        };
    }

    // --------------------------------------------------------------- form ops

    private static Field FormField(string label, string? cls, Node control, string? error = null, string? description = null) =>
        new()
        {
            Label = label,
            ErrorMessage = error,
            Description = description,
            Children = new NodeList { control },
            Class = cls
        };

    private static AttributeDictionary MaxLength(int max) => new() { { "maxlength", max.ToString() } };

    private static void OnCodeChanged(UploadForm form, string? text)
    {
        var value = text ?? string.Empty;
        if (string.Equals(form.Code, value, StringComparison.Ordinal))
        {
            return;
        }
        form.Code = value;
        form.UpdateCodeStats();
        if (!string.IsNullOrEmpty(form.CodeError) && !string.IsNullOrWhiteSpace(value))
        {
            form.CodeError = null;
        }
        form.Touch();
    }

    private static bool AddImage(UploadForm form, byte[] data, string fileName, string contentType)
    {
        if (form.Images.Count >= PostService.MaxImages)
        {
            form.ImagesError = $"最多上传 {PostService.MaxImages} 张输出图片，请先移除一张再添加。";
            return false;
        }
        if (data.Length == 0)
        {
            form.ImagesError = $"图片“{fileName}”是空文件，请重新选择。";
            return false;
        }
        if (data.Length > PostService.MaxImageBytes)
        {
            form.ImagesError = $"图片“{fileName}”大小为 {ImageLoader.FormatBytes(data.Length)}，超过 8 MB 限制，请压缩后再上传。";
            return false;
        }
        if (!ImageLoader.IsValidImage(data))
        {
            form.ImagesError = $"无法读取图片“{fileName}”，请确认它是有效的 PNG、JPG、WebP、BMP 或 GIF 文件。";
            return false;
        }

        form.Images.Add(new ImageDraftItem
        {
            FileName = Path.GetFileName(fileName),
            ContentType = contentType,
            Caption = $"输出图表 {form.Images.Count + 1}",
            Data = data
        });
        form.ImagesError = null;
        return true;
    }

    private static void RemoveImage(UploadForm form, ImageDraftItem item)
    {
        if (form.Images.Remove(item))
        {
            form.ImagesError = null;
            form.Touch();
        }
    }

    private static void SetCover(UploadForm form, ImageDraftItem item)
    {
        var index = form.Images.IndexOf(item);
        if (index <= 0)
        {
            return;
        }
        form.Images.RemoveAt(index);
        form.Images.Insert(0, item);
        form.Touch();
    }

    private static void AddCodeFile(UploadForm form, string fileName, string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            form.CodeError = "导入的文件没有内容，请选择包含 SAS 代码的 .sas 文件。";
            form.Touch();
            return;
        }
        form.FileName = PostService.NormalizeFileName(fileName, "program");
        form.Code = content.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (string.IsNullOrWhiteSpace(form.Title))
        {
            var name = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Replace('-', ' ').Trim();
            if (name.Length >= 2)
            {
                form.Title = char.ToUpperInvariant(name[0]) + name[1..];
            }
        }
        form.CodeError = null;
        form.UpdateCodeStats();
        form.CodeRevision.Value++;
        form.Touch();
        UiFeedback.Info("已导入 SAS 文件", $"{form.FileName} · {PostService.CountLines(form.Code)} 行代码");
    }

    private void OnPreviewKeyDown(KeyEvent e)
    {
        if (!e.HasPrimaryModifier || (e.PhysicalKey != PhysicalKey.KeyV && !string.Equals(e.Key, "v", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }
        if (_store is not { } store || store.Preview.Value is not null || store.Route.Value != AppStore.UploadKey)
        {
            return;
        }
        var form = store.Upload;
        if (form.IsBusy.Value)
        {
            return;
        }

        try
        {
            var clipboard = Platform.Clipboard;
            var imageTask = clipboard.GetImageAsync();
            if (imageTask.IsCompletedSuccessfully)
            {
                var bitmap = imageTask.Result;
                if (bitmap is not null)
                {
                    // 剪贴板同时带文本且焦点在输入框/代码编辑器时，保留常规文本粘贴。
                    if (e.Target is InputElement && HasClipboardText(clipboard))
                    {
                        bitmap.Dispose();
                        return;
                    }
                    e.PreventDefault();
                    e.StopPropagation();
                    AddPastedBitmap(form, bitmap);
                    return;
                }
            }
            else
            {
                return;
            }

            var filesTask = clipboard.GetFilesAsync();
            if (!filesTask.IsCompletedSuccessfully)
            {
                return;
            }
            var imageFiles = new List<StorageFile>();
            foreach (var file in filesTask.Result ?? Array.Empty<StorageFile>())
            {
                if (IsImageFile(file.Name))
                {
                    imageFiles.Add(file);
                }
            }
            if (imageFiles.Count == 0)
            {
                return;
            }
            if (e.Target is InputElement && HasClipboardText(clipboard))
            {
                return;
            }
            e.PreventDefault();
            e.StopPropagation();
            _ = AddPastedFilesAsync(form, imageFiles);
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法访问剪贴板", ex.Message);
        }
    }

    private static bool HasClipboardText(Clipboard clipboard)
    {
        try
        {
            var task = clipboard.GetTextAsync();
            return task.IsCompletedSuccessfully && !string.IsNullOrWhiteSpace(task.Result);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsImageFile(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() is
        ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif";

    private static void AddPastedBitmap(UploadForm form, Bitmap bitmap)
    {
        try
        {
            var bytes = PngCodec.Encode(bitmap);
            var name = $"粘贴图片-{DateTime.Now:yyyyMMdd-HHmmss}.png";
            if (AddImage(form, bytes, name, "image/png"))
            {
                UiFeedback.Success("已粘贴图片", $"{name} · {ImageLoader.FormatBytes(bytes.Length)}");
            }
            form.Touch();
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    private static async Task AddPastedFilesAsync(UploadForm form, IReadOnlyList<StorageFile> files)
    {
        try
        {
            var added = 0;
            foreach (var file in files)
            {
                using var stream = await file.OpenReadAsync();
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer);
                if (AddImage(form, buffer.ToArray(), file.Name, ContentTypeOf(file.Name)))
                {
                    added++;
                }
            }
            form.Touch();
            if (added > 0)
            {
                UiFeedback.Success("已粘贴图片", $"从剪贴板添加了 {added} 张图片。");
            }
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法读取粘贴的图片", ex.Message);
        }
    }

    private async Task PickImagesAsync(UploadForm form)
    {
        try
        {
            var options = new FilePickerOptions { Title = "选择 SAS 输出图片", AllowMultiple = true };
            var imageType = new FilePickerFileType("图片文件");
            foreach (var pattern in new[] { "*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp", "*.gif" })
            {
                imageType.Patterns.Add(pattern);
            }
            foreach (var mime in new[] { "image/png", "image/jpeg", "image/webp", "image/bmp", "image/gif" })
            {
                imageType.MimeTypes.Add(mime);
            }
            options.FileTypes.Add(imageType);

            var result = await Platform.Files.PickFilesAsync(options);
            if (!result.IsOk || result.Value is null)
            {
                if (result.Status == PickerStatus.Failed)
                {
                    UiFeedback.Error("无法读取图片", result.Error?.Message);
                }
                return;
            }

            foreach (var file in result.Value)
            {
                using var stream = await file.OpenReadAsync();
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer);
                AddImage(form, buffer.ToArray(), file.Name, ContentTypeOf(file.Name));
            }
            form.Touch();
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法读取图片", ex.Message);
        }
    }

    private async Task PickCodeAsync(UploadForm form)
    {
        try
        {
            var options = new FilePickerOptions { Title = "导入 SAS 代码文件", AllowMultiple = false };
            var sasType = new FilePickerFileType("SAS 程序");
            sasType.Patterns.Add("*.sas");
            options.FileTypes.Add(sasType);
            var textType = new FilePickerFileType("文本文件");
            textType.Patterns.Add("*.txt");
            options.FileTypes.Add(textType);

            var result = await Platform.Files.PickFilesAsync(options);
            if (!result.IsOk || result.Value is null || result.Value.Count == 0)
            {
                if (result.Status == PickerStatus.Failed)
                {
                    UiFeedback.Error("无法导入代码文件", result.Error?.Message);
                }
                return;
            }

            var file = result.Value[0];
            string text;
            using (var stream = await file.OpenReadAsync())
            using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                text = await reader.ReadToEndAsync();
            }
            AddCodeFile(form, file.Name, text);
        }
        catch (Exception ex)
        {
            UiFeedback.Error("无法导入代码文件", ex.Message);
        }
    }

    private static string ContentTypeOf(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".gif" => "image/gif",
        _ => "image/png"
    };

    // ------------------------------------------------------------- validation

    private static bool Validate(UploadForm form)
    {
        form.ClearErrors();
        var title = form.Title.Trim();
        var summary = form.Summary.Trim();
        if (title.Length is < 2 or > 80)
        {
            form.TitleError = title.Length == 0 ? "请填写标题，例如“Kaplan-Meier 生存曲线与风险表”。" : "标题需要 2 到 80 个字符。";
        }
        if (summary.Length is < 4 or > 240)
        {
            form.SummaryError = summary.Length == 0 ? "请用一两句话说明这段代码解决什么问题。" : "摘要需要 4 到 240 个字符。";
        }
        if (string.IsNullOrWhiteSpace(form.Code))
        {
            form.CodeError = "请粘贴 SAS 代码，或点击“导入 .sas 文件”。";
        }
        if (form.Images.Count > PostService.MaxImages)
        {
            form.ImagesError = $"最多上传 {PostService.MaxImages} 张输出图片。";
        }
        if (PostService.ParseTags(form.TagsText).Any(t => t.Length > 20))
        {
            form.GeneralError = "单个标签不能超过 20 个字符。";
        }
        form.Touch();
        return string.IsNullOrEmpty(form.TitleError)
               && string.IsNullOrEmpty(form.SummaryError)
               && string.IsNullOrEmpty(form.CodeError)
               && string.IsNullOrEmpty(form.ImagesError)
               && string.IsNullOrEmpty(form.GeneralError);
    }

    private void Submit(AppStore store)
    {
        var form = store.Upload;
        if (form.IsBusy.Value || !Validate(form))
        {
            return;
        }

        form.IsBusy.Value = true;
        try
        {
            var draft = new PostDraft
            {
                Id = form.EditingPostId,
                Title = form.Title,
                Summary = form.Summary,
                Author = form.Author,
                Category = form.Category,
                Tags = PostService.ParseTags(form.TagsText),
                FileName = form.FileName,
                Code = form.Code,
                Notes = form.Notes,
                SasVersion = form.SasVersion,
                Images = form.Images.Select(i => new ImageDraft
                {
                    Id = i.Id,
                    FileName = i.FileName,
                    ContentType = i.ContentType,
                    Caption = i.Caption.Trim(),
                    Data = i.Data
                }).ToList()
            };

            if (form.IsEditMode && form.EditingPostId is { } id)
            {
                store.Posts.Update(id, draft);
                store.OnUploadSaved(id, false);
            }
            else
            {
                var created = store.Posts.Create(draft);
                store.OnUploadSaved(created.Id, true);
            }
        }
        catch (PostValidationException ex)
        {
            form.GeneralError = string.Join(" ", ex.Errors);
            UiFeedback.Error("保存失败，请检查表单", ex.Errors.FirstOrDefault());
            form.Touch();
        }
        catch (Exception ex)
        {
            form.GeneralError = $"保存失败：{ex.Message}";
            UiFeedback.Error("保存失败", ex.Message);
            form.Touch();
        }
        finally
        {
            form.IsBusy.Value = false;
        }
    }
}
