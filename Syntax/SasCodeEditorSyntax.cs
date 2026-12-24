using AwA.Arc;
using SasCodeHub.SyntaxBridge;

namespace SasCodeHub.Syntax;

/// <summary>
/// Hooks the SAS lexer into the AwA.Arc code editor's tokenization pipeline through
/// <see cref="SasSyntaxBridge"/>, which binds directly to the editor's internal language APIs.
/// </summary>
public static class SasCodeEditorSyntax
{
    private static readonly SasLexer s_lexer = new(SasKeywordData.Load());

    /// <summary>Registers the "sas" language and its tokenizer on <paramref name="editor"/> and switches it to it.</summary>
    public static bool Attach(CodeEditor editor)
    {
        try
        {
            var host = new SasTokenizationHost(editor);
            if (!SasSyntaxBridge.Attach(editor, host, out var error))
            {
                Log("attach failed: " + error);
                return false;
            }
            var existingReady = editor.OnReady;
            editor.OnReady = readyEditor =>
            {
                try
                {
                    SasFolding.Install(readyEditor);
                }
                catch (Exception ex)
                {
                    Log("install folding failed: " + ex);
                }
                existingReady?.Invoke(readyEditor);
            };
            editor.LanguageId = "sas";
            return true;
        }
        catch (Exception ex)
        {
            Log("attach threw: " + ex);
            return false;
        }
    }

    internal static void Log(string message)
    {
        try
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "sas_awa_syntax.log"), $"[{DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch (Exception)
        {
        }
    }

    /// <summary>Holds one editor's tokenization state and caches the document tokenization between edits.</summary>
    public sealed class SasTokenizationHost : ISasSyntaxProvider
    {
        private readonly CodeEditor _editor;
        private string? _cachedText;
        private SasDocument? _cachedDocument;
        private readonly Lock _gate = new();

        public SasTokenizationHost(CodeEditor editor) => _editor = editor;

        public CodeEditor Editor => _editor;

        public SasDocument GetDocument(string? fallbackLine)
        {
            string text;
            try
            {
                text = _editor.GetText() ?? string.Empty;
            }
            catch (Exception)
            {
                text = fallbackLine ?? string.Empty;
            }

            lock (_gate)
            {
                if (_cachedDocument is not null && string.Equals(_cachedText, text, StringComparison.Ordinal))
                {
                    return _cachedDocument;
                }
                var document = s_lexer.Tokenize(text);
                _cachedText = text;
                _cachedDocument = document;
                return document;
            }
        }

        public IReadOnlyList<SasSyntaxSpan> GetSpans(int lineIndex, string line)
        {
            var result = new List<SasSyntaxSpan>();
            var document = GetDocument(line);
            SasTokenSpan[] spans;
            if (lineIndex >= 0 && lineIndex < document.Lines.Count)
            {
                spans = document.Lines[lineIndex];
            }
            else
            {
                // Fallback for a detached line: tokenize the line on its own.
                var single = s_lexer.Tokenize(line ?? string.Empty);
                spans = single.Lines.Count > 0 ? single.Lines[0] : [];
            }

            var lineLength = line?.Length ?? 0;
            var position = 0;
            foreach (var span in spans)
            {
                var start = Math.Clamp(span.Start, 0, Math.Max(0, lineLength));
                var end = Math.Clamp(span.Start + span.Length, start, Math.Max(0, lineLength));
                if (span.Type is SasTokenType.Text or SasTokenType.Separator)
                {
                    continue;
                }
                var (name, bold) = MapToken(span.Type);
                if (start > position)
                {
                    result.Add(new SasSyntaxSpan(position, string.Empty, false));
                }
                if (start >= position)
                {
                    result.Add(new SasSyntaxSpan(start, name, bold));
                }
                position = Math.Max(position, end);
            }
            if (position < lineLength || result.Count == 0)
            {
                result.Add(new SasSyntaxSpan(Math.Min(position, lineLength), string.Empty, false));
            }
            return result;
        }

        private static (string Name, bool Bold) MapToken(SasTokenType type) => type switch
        {
            SasTokenType.Keyword => ("keyword", false),
            SasTokenType.SectionKeyword => ("sas-section-keyword", true),
            SasTokenType.ProcName => ("sas-section-keyword", true),
            SasTokenType.Comment => ("comment", false),
            SasTokenType.MacroComment => ("comment", false),
            SasTokenType.MacroKeyword => ("keyword", false),
            SasTokenType.MacroRef => (string.Empty, true),
            SasTokenType.MacroSectionKeyword => (string.Empty, true),
            SasTokenType.MacroKeywordParam => ("sas-macro-keyword-param", false),
            SasTokenType.CardsData => ("sas-cards-data", false),
            SasTokenType.String => ("string", false),
            SasTokenType.Date => ("number", true),
            SasTokenType.Time => ("number", true),
            SasTokenType.DateTime => ("number", true),
            SasTokenType.Bitmask => ("number", true),
            SasTokenType.NameLiteral => ("string", true),
            SasTokenType.HexLiteral => ("number", true),
            SasTokenType.Numeric => ("number", true),
            SasTokenType.Format => ("number", false),
            SasTokenType.EmbeddedCode => (string.Empty, false),
            _ => (string.Empty, false)
        };
    }
}
