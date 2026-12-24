using AwA.Arc;
using AwA.Arc.Editor;
using AwA.Arc.Editor.Model;
using AwA.Arc.Editor.ViewModel;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;

namespace SasCodeHub.SyntaxBridge;

/// <summary>Semantic folding for SAS blocks (proc/data steps, macro definitions and do loops).</summary>
public static class SasFolding
{
    public static void Install(CodeEditor editor)
    {
        if (editor.Gutter.Get(SasFoldingController.ColumnId) is not null)
        {
            return;
        }
        // The built-in folding contribution folds by indentation only, so disable it and fold by SAS keywords instead.
        editor.GetContribution<FoldingController>(FoldingController.Id)?.Dispose();
        _ = new SasFoldingController(editor);
    }
}

internal sealed class SasFoldingController
{
    public const string ColumnId = "sas.folding";

    private const int MaxScanLines = 10000;

    private readonly CodeEditor _editor;
    private readonly CodeEditorGutterColumn _column;
    private readonly object _hiddenAreasOwner = new();
    private readonly IDisposable _lineStyle;
    private readonly IDisposable _afterStyle;
    private readonly List<FoldRange> _ranges = [];
    private readonly HashSet<int> _collapsedStarts = [];
    private string[] _decorationIds = [];
    private bool _hasHiddenAreas;

    private sealed class FoldRange(int startLine, int endLine)
    {
        public int StartLine { get; } = startLine;

        public int EndLine { get; } = endLine;

        public bool IsCollapsed { get; set; }
    }

    private enum BlockKind
    {
        Step,
        Macro,
        Do,
        MacroDo
    }

    private readonly record struct Frame(BlockKind Kind, int StartLine);

    public SasFoldingController(CodeEditor editor)
    {
        _editor = editor;
        _lineStyle = editor.DecorationStyles.Register("sas-folded-line", new CodeEditorDecorationStyle
        {
            Background = CodeEditorThemeColor.FoldBackground
        });
        _afterStyle = editor.DecorationStyles.Register("sas-folded-after", new CodeEditorDecorationStyle
        {
            ContentText = "···",
            ContentMarginEm = 0.35,
            Background = CodeEditorThemeColor.InlayHintBackground,
            Foreground = CodeEditorThemeColor.InlayHintForeground
        });
        _column = new CodeEditorGutterColumn(ColumnId, CodeEditorGutter.FoldingOrder, 16.0, isVisible: false)
        {
            Draw = DrawChevron,
            PointerPressed = OnGutterClick,
            IsInteractive = IsFoldableLine
        };
        editor.Gutter.Add(_column);
        editor.DidChangeModelContent += OnContentChanged;
        RecomputeRanges();
    }

    private void OnContentChanged(ModelContentChangedEvent _)
    {
        RecomputeRanges();
    }

    private void RecomputeRanges()
    {
        if (_editor.Model.IsDisposed())
        {
            return;
        }

        _collapsedStarts.Clear();
        foreach (var range in _ranges)
        {
            if (range.IsCollapsed)
            {
                _collapsedStarts.Add(range.StartLine);
            }
        }
        _ranges.Clear();
        foreach (var (start, end) in ComputeRanges(_editor.Model))
        {
            _ranges.Add(new FoldRange(start, end) { IsCollapsed = _collapsedStarts.Contains(start) });
        }
        _ranges.Sort((a, b) => a.StartLine.CompareTo(b.StartLine));

        var hasRanges = _ranges.Count > 0;
        if (_column.IsVisible != hasRanges)
        {
            _column.IsVisible = hasRanges;
        }
        ApplyCollapsedAreas();
        _column.Invalidate();
    }

    private FoldRange? FindRange(int line)
    {
        foreach (var range in _ranges)
        {
            if (range.StartLine == line)
            {
                return range;
            }
        }
        return null;
    }

    private void ApplyCollapsedAreas()
    {
        var viewModel = _editor.ViewModel;
        if (viewModel is null)
        {
            return;
        }
        var model = _editor.Model;
        var hidden = new List<TextRange>();
        var decorations = new List<ModelDeltaDecoration>();
        foreach (var range in _ranges)
        {
            if (!range.IsCollapsed)
            {
                continue;
            }
            hidden.Add(new TextRange(range.StartLine + 1, 1, range.EndLine, model.GetLineMaxColumn(range.EndLine)));
            var maxColumn = model.GetLineMaxColumn(range.StartLine);
            decorations.Add(new ModelDeltaDecoration(
                new TextRange(range.StartLine, 1, range.StartLine, maxColumn),
                new ModelDecorationOptions("sas-folded")
                {
                    IsWholeLine = true,
                    ClassName = "sas-folded-line",
                    AfterContentClassName = "sas-folded-after"
                }));
        }

        if (hidden.Count == 0 && _decorationIds.Length == 0 && !_hasHiddenAreas)
        {
            return;
        }

        viewModel.SetHiddenAreas(hidden, _hiddenAreasOwner, forceUpdate: false);
        _hasHiddenAreas = hidden.Count > 0;
        _decorationIds = model.DeltaDecorations(_decorationIds, decorations, 0).ToArray();
    }

    private void DrawChevron(DrawingContext dc, CodeEditorGutterLine line)
    {
        if (!line.IsFirstOfModelLine)
        {
            return;
        }
        var range = FindRange(line.ModelLineNumber);
        if (range is null)
        {
            return;
        }

        var bounds = line.Bounds;
        var cx = bounds.X + bounds.Width * 0.5f;
        var cy = bounds.Y + bounds.Height * 0.5f;
        var path = new PathBuilder();
        if (range.IsCollapsed)
        {
            path.MoveTo(new Point(cx - 2.5f, cy - 3.5f));
            path.LineTo(new Point(cx + 2.5f, cy));
            path.LineTo(new Point(cx - 2.5f, cy + 3.5f));
        }
        else
        {
            path.MoveTo(new Point(cx - 3.5f, cy - 2f));
            path.LineTo(new Point(cx, cy + 2.5f));
            path.LineTo(new Point(cx + 3.5f, cy - 2f));
        }
        dc.StrokePath(
            path.ToPath(),
            _editor.Surface.Palette.GutterGlyph,
            new Stroke(1.3f, (StrokeCap)1, (StrokeJoin)1, 4f, null, 0f));
    }

    private bool IsFoldableLine(int modelLine, bool isFirstOfModelLine) =>
        isFirstOfModelLine && FindRange(modelLine) is not null;

    private bool OnGutterClick(CodeEditorGutterPointerEvent e)
    {
        if (!e.IsFirstOfModelLine)
        {
            return false;
        }
        var range = FindRange(e.ModelLineNumber);
        if (range is null)
        {
            return false;
        }
        range.IsCollapsed = !range.IsCollapsed;
        ApplyCollapsedAreas();
        _column.Invalidate();
        return true;
    }

    private static List<(int Start, int End)> ComputeRanges(TextModel model)
    {
        var ranges = new List<(int Start, int End)>();
        var frames = new List<Frame>();
        var lineCount = Math.Min(model.GetLineCount(), MaxScanLines);
        var atStatementStart = true;
        var inBlockComment = false;
        var quote = '\0';
        var skipToSemicolon = false;
        var lastWord = string.Empty;
        var lastContentLine = 0;

        for (var lineNumber = 1; lineNumber <= lineCount; lineNumber++)
        {
            var span = model.GetLineContentSpan(lineNumber);
            var hasContent = false;
            for (var k = 0; k < span.Length; k++)
            {
                if (!char.IsWhiteSpace(span[k]))
                {
                    hasContent = true;
                    break;
                }
            }
            if (hasContent)
            {
                lastContentLine = lineNumber;
            }

            var i = 0;
            while (i < span.Length)
            {
                var c = span[i];
                if (inBlockComment)
                {
                    if (c == '*' && i + 1 < span.Length && span[i + 1] == '/')
                    {
                        inBlockComment = false;
                        i += 2;
                    }
                    else
                    {
                        i++;
                    }
                    continue;
                }
                if (quote != '\0')
                {
                    if (c == quote)
                    {
                        if (i + 1 < span.Length && span[i + 1] == quote)
                        {
                            i += 2;
                            continue;
                        }
                        quote = '\0';
                    }
                    i++;
                    continue;
                }
                if (skipToSemicolon)
                {
                    if (c == ';')
                    {
                        skipToSemicolon = false;
                        atStatementStart = true;
                        lastWord = string.Empty;
                    }
                    i++;
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }
                if (c == '/' && i + 1 < span.Length && span[i + 1] == '*')
                {
                    inBlockComment = true;
                    i += 2;
                    continue;
                }
                if (c == '%' && i + 1 < span.Length && span[i + 1] == '*')
                {
                    skipToSemicolon = true;
                    i += 2;
                    continue;
                }
                if (c == '*' && atStatementStart)
                {
                    skipToSemicolon = true;
                    i++;
                    continue;
                }
                if (c == '\'' || c == '"')
                {
                    quote = c;
                    i++;
                    continue;
                }
                if (c == ';')
                {
                    atStatementStart = true;
                    lastWord = string.Empty;
                    i++;
                    continue;
                }
                if (c == '%')
                {
                    i++;
                    var wordStart = i;
                    while (i < span.Length && IsWordPart(span[i]))
                    {
                        i++;
                    }
                    if (i == wordStart)
                    {
                        atStatementStart = false;
                        continue;
                    }
                    var directive = "%" + span[wordStart..i].ToString().ToLowerInvariant();
                    ProcessWord(directive, atStatementStart, lastWord, lineNumber, frames, ranges);
                    lastWord = directive;
                    atStatementStart = false;
                    continue;
                }
                if (c == '&')
                {
                    i++;
                    while (i < span.Length && (IsWordPart(span[i]) || span[i] == '&'))
                    {
                        i++;
                    }
                    atStatementStart = false;
                    continue;
                }
                if (IsWordStart(c))
                {
                    var wordStart = i;
                    i++;
                    while (i < span.Length && IsWordPart(span[i]))
                    {
                        i++;
                    }
                    var word = span[wordStart..i].ToString().ToLowerInvariant();
                    ProcessWord(word, atStatementStart, lastWord, lineNumber, frames, ranges);
                    lastWord = word;
                    atStatementStart = false;
                    continue;
                }
                atStatementStart = false;
                i++;
            }
        }

        while (frames.Count > 0)
        {
            var frame = frames[^1];
            frames.RemoveAt(frames.Count - 1);
            AddRange(frame.StartLine, lastContentLine, ranges);
        }
        return ranges;
    }

    private static void ProcessWord(
        string word,
        bool isFirstOfStatement,
        string lastWord,
        int line,
        List<Frame> frames,
        List<(int Start, int End)> ranges)
    {
        switch (word)
        {
            case "proc":
            case "data":
                if (isFirstOfStatement)
                {
                    CloseStepsAndDos(frames, line - 1, ranges);
                    frames.Add(new Frame(BlockKind.Step, line));
                }
                break;
            case "%macro":
                if (isFirstOfStatement)
                {
                    frames.Add(new Frame(BlockKind.Macro, line));
                }
                break;
            case "%mend":
                CloseKind(frames, BlockKind.Macro, line, ranges);
                break;
            case "do":
                if (isFirstOfStatement || lastWord is "then" or "else")
                {
                    frames.Add(new Frame(BlockKind.Do, line));
                }
                break;
            case "%do":
                frames.Add(new Frame(BlockKind.MacroDo, line));
                break;
            case "end":
                if (isFirstOfStatement)
                {
                    CloseTopIf(frames, BlockKind.Do, line, ranges);
                }
                break;
            case "%end":
                CloseTopIf(frames, BlockKind.MacroDo, line, ranges);
                break;
            case "run":
            case "quit":
                if (isFirstOfStatement)
                {
                    CloseKind(frames, BlockKind.Step, line, ranges);
                }
                break;
        }
    }

    private static void CloseStepsAndDos(List<Frame> frames, int endLine, List<(int Start, int End)> ranges)
    {
        while (frames.Count > 0)
        {
            var top = frames[^1];
            if (top.Kind is not (BlockKind.Step or BlockKind.Do))
            {
                break;
            }
            frames.RemoveAt(frames.Count - 1);
            AddRange(top.StartLine, endLine, ranges);
        }
    }

    private static void CloseTopIf(List<Frame> frames, BlockKind kind, int line, List<(int Start, int End)> ranges)
    {
        if (frames.Count == 0 || frames[^1].Kind != kind)
        {
            return;
        }
        var frame = frames[^1];
        frames.RemoveAt(frames.Count - 1);
        AddRange(frame.StartLine, line, ranges);
    }

    private static void CloseKind(List<Frame> frames, BlockKind kind, int line, List<(int Start, int End)> ranges)
    {
        var index = -1;
        for (var i = frames.Count - 1; i >= 0; i--)
        {
            if (frames[i].Kind == kind)
            {
                index = i;
                break;
            }
        }
        if (index < 0)
        {
            return;
        }
        for (var i = frames.Count - 1; i > index; i--)
        {
            AddRange(frames[i].StartLine, line - 1, ranges);
        }
        var block = frames[index];
        frames.RemoveRange(index, frames.Count - index);
        AddRange(block.StartLine, line, ranges);
    }

    private static void AddRange(int startLine, int endLine, List<(int Start, int End)> ranges)
    {
        if (startLine > 0 && endLine > startLine)
        {
            ranges.Add((startLine, endLine));
        }
    }

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c == '_';
}
