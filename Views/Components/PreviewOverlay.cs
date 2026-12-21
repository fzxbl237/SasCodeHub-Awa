using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Services;

namespace SasCodeHub.Views.Components;

/// <summary>Full-window lightbox for a post's output images.</summary>
public sealed partial class PreviewOverlay : Component
{
    protected override Node Build()
    {
        var store = Use<AppStore>();
        var state = store.Preview.Value;
        if (state is null || state.Detail.Images.Count == 0)
        {
            return new Div { Class = "none" };
        }

        var detail = state.Detail;
        var images = detail.Images;
        var index = Math.Clamp(state.Index, 0, images.Count - 1);
        var current = images[index];
        var count = images.Count;
        var hasMultiple = count > 1;
        var caption = string.IsNullOrWhiteSpace(current.Caption) ? $"输出图表 {index + 1}" : current.Caption;

        var closeButton = new Div
        {
            Class = "icon-btn",
            Children = [Ui.Icon(ArcIcons.X, 17)],
            OnClick = _ => store.ClosePreview()
        };
        closeButton.Attributes["aria-label"] = "关闭预览";

        var stage = new Div { Class = "preview-stage" };
        stage.Children.Add(new Image
        {
            Source = ImageSource.FromBytes(current.Data, $"preview:{current.Id}:{current.Data.Length}"),
            Alt = caption,
            Class = "preview-image"
        });
        if (hasMultiple)
        {
            var prev = new Div
            {
                Class = "preview-nav preview-prev",
                Children = [Ui.Icon(ArcIcons.ChevronLeft, 20)],
                OnClick = _ => store.PreviewStep(-1)
            };
            prev.Attributes["aria-label"] = "上一张";
            var next = new Div
            {
                Class = "preview-nav preview-next",
                Children = [Ui.Icon(ArcIcons.ChevronRight, 20)],
                OnClick = _ => store.PreviewStep(1)
            };
            next.Attributes["aria-label"] = "下一张";
            stage.Children.Add(prev);
            stage.Children.Add(next);
        }

        var thumbs = new Div { Class = "preview-thumbs" };
        for (var i = 0; i < count; i++)
        {
            var item = images[i];
            var itemIndex = i;
            var thumb = new Div
            {
                Class = i == index ? "preview-thumb selected" : "preview-thumb",
                Children =
                [
                    new Div
                    {
                        Class = "preview-thumb-frame",
                        Children =
                        [
                            new Image
                            {
                                Source = ImageSource.FromBytes(item.Data, $"thumb:{item.Id}:{item.Data.Length}"),
                                Class = "preview-thumb-img"
                            }
                        ]
                    }
                ],
                OnClick = _ => store.RequestPreview(detail, itemIndex)
            };
            thumb.Attributes["aria-label"] = string.IsNullOrWhiteSpace(item.Caption) ? $"输出图表 {i + 1}" : item.Caption;
            thumbs.Children.Add(thumb);
        }

        var foot = new Div
        {
            Class = "preview-foot",
            Children =
            [
                new Div
                {
                    Class = "preview-caption-col",
                    Children =
                    [
                        new Div
                        {
                            Class = "col",
                            Children =
                            [
                                Ui.T(caption, "preview-caption"),
                                Ui.T($"{current.FileName} · {ImageLoader.FormatBytes(current.Data.Length)}", "preview-meta")
                            ]
                        },
                        thumbs
                    ]
                },
                new Div
                {
                    Class = "preview-actions",
                    Children = Ui.Clean(
                        hasMultiple ? Ui.Button("上一张", ButtonVariant.Secondary, () => store.PreviewStep(-1), size: ControlSize.Small) : null,
                        hasMultiple ? Ui.Button("下一张", ButtonVariant.Secondary, () => store.PreviewStep(1), size: ControlSize.Small) : null,
                        Ui.Button("关闭预览", ButtonVariant.Primary, store.ClosePreview, size: ControlSize.Small))
                }
            ]
        };

        var card = new Div
        {
            Class = "preview-card",
            Children =
            [
                new Div
                {
                    Class = "preview-head",
                    Children =
                    [
                        new Div
                        {
                            Class = "preview-titles",
                            Children =
                            [
                                Ui.T(detail.Post.Title, "preview-title"),
                                Ui.T("输出图片预览 · 使用 ← → 切换，Esc 关闭", "preview-sub")
                            ]
                        },
                        Ui.Badge($"{index + 1} / {count}", BadgeVariant.Accent),
                        closeButton
                    ]
                },
                stage,
                foot
            ],
            OnClick = e => e.StopPropagation()
        };

        return new Div
        {
            Class = "overlay-scrim",
            Children = [card],
            OnClick = _ => store.ClosePreview()
        };
    }
}
