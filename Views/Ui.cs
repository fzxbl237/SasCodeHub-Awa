using AwA.Arc;
using AwAUI.UI;
using AwAUI.Platform;
using SvgDocument = AwAUI.Svg.SvgDocument;

namespace SasCodeHub.Views;

/// <summary>Small builders that keep the page code compact.</summary>
public static class Ui
{
    private static readonly Lazy<SvgDocument> s_starFilled = new(static () =>
    {
        var path = ArcIcons.GetPathData(ArcIcons.Star) ?? string.Empty;
        return SvgDocument.Parse(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"currentColor\" stroke=\"currentColor\" stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"" + path + "\"/></svg>");
    });

    public static SvgDocument StarIcon(bool filled) => filled ? s_starFilled.Value : ArcIcons.Star;

    public static Svg Icon(SvgDocument? doc, double size = 15, string? cls = null) =>
        new(doc) { Width = (float)size, Height = (float)size, Class = cls is null ? "icon" : "icon " + cls };

    public static Text T(string? text, string? cls = null) => new(text ?? string.Empty) { Class = cls };

    public static Div Box(string cls, params Node?[] children) => new()
    {
        Class = cls,
        Children = Clean(children)
    };

    public static Div Row(string cls, params Node?[] children) => Box(cls, children);

    public static NodeList Clean(params Node?[] children)
    {
        var list = new NodeList();
        foreach (var child in children)
        {
            if (child is not null)
            {
                list.Add(child);
            }
        }
        return list;
    }

    public static AwA.Arc.Button Button(
        string? label,
        ButtonVariant variant,
        Action onClick,
        SvgDocument? icon = null,
        ControlSize size = ControlSize.Medium,
        bool disabled = false,
        string? cls = null,
        string? ariaLabel = null,
        double iconSize = 15,
        bool stopPropagation = false)
    {
        var children = new NodeList();
        if (icon is not null)
        {
            children.Add(Icon(icon, iconSize));
        }
        if (!string.IsNullOrEmpty(label))
        {
            children.Add(T(label));
        }
        var button = new AwA.Arc.Button
        {
            Variant = variant,
            Size = size,
            Disabled = disabled,
            Children = children,
            OnClick = e =>
            {
                if (stopPropagation)
                {
                    e.StopPropagation();
                }
                if (!disabled)
                {
                    onClick();
                }
            }
        };
        if (cls is not null)
        {
            button.Class = cls;
        }
        return button;
    }

    public static Div Avatar(string name, bool small = true)
    {
        var initials = Initials(name);
        return new Div
        {
            Class = small ? "avatar avatar-sm" : "avatar avatar-md",
            Children = [T(initials)]
        };
    }

    public static string Initials(string? name)
    {
        var value = (name ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return "?";
        }
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && char.IsAsciiLetter(parts[0][0]))
        {
            return string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[1][0]));
        }
        return value.Length >= 2 ? value[..2] : value;
    }

    public static AwA.Arc.Badge Badge(string? text, BadgeVariant variant = BadgeVariant.Default, bool dot = false) =>
        new() { Variant = variant, ShowDot = dot, Children = [T(text)] };

    public static string MetaLine(string category, string author) => $"{category} · {author}";

    /// <summary>Default cover shown on cards (and in the upload preview) when a post has no output images.</summary>
    public static Div DefaultCover(string? fileName, double iconSize = 28) => new()
    {
        Class = "cover-default",
        Children =
        [
            new Div { Class = "cover-default-icon", Children = [Icon(ArcIcons.SquareCode, iconSize)] },
            T("SAS CODE", "cover-default-label"),
            T(string.IsNullOrWhiteSpace(fileName) ? "program.sas" : fileName, "cover-default-file")
        ]
    };
}
