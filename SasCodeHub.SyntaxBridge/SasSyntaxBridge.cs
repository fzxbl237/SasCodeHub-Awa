using AwA.Arc;
using AwA.Arc.Editor.Languages;
using AwA.Arc.Editor.Standalone;
using AwA.Arc.Editor.Tokens;

namespace SasCodeHub.SyntaxBridge;

/// <summary>One colored span on a line, mapped from the host's lexer to editor token names.</summary>
public readonly record struct SasSyntaxSpan(int Offset, string TokenName, bool Bold);

/// <summary>Supplies per-line syntax spans to the editor tokenizer.</summary>
public interface ISasSyntaxProvider
{
    IReadOnlyList<SasSyntaxSpan> GetSpans(int lineIndex, string line);
}

/// <summary>
/// Registers the SAS language, tokenizer and theme overrides directly against AwA.Arc's internals
/// through its friend-assembly contract, avoiding runtime reflection and Reflection.Emit.
/// </summary>
public static class SasSyntaxBridge
{
    private static readonly (string Token, string Foreground)[] s_lightRules =
    [
        ("keyword", "3578C5"),
        ("sas-section-keyword", "224C7C"),
        ("comment", "647F29"),
        ("sas-macro-keyword-param", "054894"),
        ("sas-cards-data", "AD6531"),
        ("string", "8F4238"),
        ("number", "3C8275"),
    ];

    private static readonly (string Token, string Foreground)[] s_darkRules =
    [
        ("keyword", "4398F9"),
        ("sas-section-keyword", "92C3FC"),
        ("comment", "97C03F"),
        ("sas-macro-keyword-param", "97C6FC"),
        ("sas-cards-data", "FAAA6B"),
        ("string", "F17E70"),
        ("number", "54B6A4"),
    ];

    public static bool Attach(CodeEditor editor, ISasSyntaxProvider provider, out string? error)
    {
        try
        {
            var services = editor.LanguageServices;
            DefineSasThemes(services.ThemeService);
            services.LanguageService.Codec.Register("sas");
            services.LanguageService.RegisterLanguage(new LanguageExtensionPoint("sas")
            {
                Aliases = ["SAS", "sas"],
                Extensions = [".sas"],
                Mimetypes = ["text/x-sas"]
            });
            services.TokenizationRegistry.Register(
                "sas",
                new SasTokenizationSupport(services.LanguageService.Codec, services.ThemeService, provider));
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.ToString();
            return false;
        }
    }

    private static void DefineSasThemes(StandaloneThemeService themeService)
    {
        themeService.DefineTheme("vs", BuildThemeData("vs", s_lightRules));
        themeService.DefineTheme("vs-dark", BuildThemeData("vs-dark", s_darkRules));
    }

    private static StandaloneThemeData BuildThemeData(string baseTheme, (string Token, string Foreground)[] rules)
    {
        var tokenRules = new TokenThemeRule[rules.Length];
        for (var i = 0; i < rules.Length; i++)
        {
            tokenRules[i] = new TokenThemeRule(rules[i].Token) { Foreground = rules[i].Foreground };
        }
        return new StandaloneThemeData(
            baseTheme,
            true,
            tokenRules,
            new Dictionary<string, string>(StringComparer.Ordinal));
    }

    private sealed class SasState(int index) : IState
    {
        public int Index { get; } = index;

        IState IState.Clone() => new SasState(Index);

        bool IState.Equals(IState other) => other is SasState state && state.Index == Index;
    }

    private sealed class SasTokenizationSupport : ITokenizationSupport
    {
        private readonly LanguageId _languageId;
        private readonly StandaloneThemeService _themeService;
        private readonly ISasSyntaxProvider _provider;

        public SasTokenizationSupport(LanguageIdCodec codec, StandaloneThemeService themeService, ISasSyntaxProvider provider)
        {
            _languageId = codec.EncodeLanguageId("sas");
            _themeService = themeService;
            _provider = provider;
        }

        public IState GetInitialState() => new SasState(0);

        public TokenizationResult Tokenize(string line, bool hasEOL, IState state)
        {
            var index = state is SasState current ? current.Index : 0;
            var spans = _provider.GetSpans(index, line ?? string.Empty);
            var tokens = new List<Token>(spans.Count);
            foreach (var span in spans)
            {
                tokens.Add(new Token(span.Offset, span.TokenName, "sas"));
            }
            return new TokenizationResult(tokens, new SasState(index + 1));
        }

        public EncodedTokenizationResult TokenizeEncoded(string line, bool hasEOL, IState state)
        {
            var index = state is SasState current ? current.Index : 0;
            var spans = _provider.GetSpans(index, line ?? string.Empty);
            var theme = _themeService.GetColorTheme().TokenTheme;
            var encoded = new List<uint>(spans.Count * 2);
            var defaultMetadata = BuildMetadata(theme, string.Empty, bold: false);
            var lastOffset = -1;
            foreach (var span in spans)
            {
                if (span.Offset == lastOffset)
                {
                    continue;
                }
                lastOffset = span.Offset;
                encoded.Add((uint)span.Offset);
                encoded.Add(span.TokenName.Length == 0 && !span.Bold
                    ? defaultMetadata
                    : BuildMetadata(theme, span.TokenName, span.Bold));
            }
            if (encoded.Count == 0)
            {
                encoded.Add(0);
                encoded.Add(defaultMetadata);
            }
            return new EncodedTokenizationResult(encoded.ToArray(), new SasState(index + 1));
        }

        private uint BuildMetadata(TokenTheme theme, string name, bool bold)
        {
            var metadata = theme.Match(_languageId, name);
            // MetadataConsts masks are already positioned; only values (language id, standard token type, bold) get shifted.
            metadata &= ~MetadataConsts.LanguageIdMask;
            metadata &= ~MetadataConsts.TokenTypeMask;
            metadata &= ~MetadataConsts.FontStyleMask;
            metadata |= (uint)((int)_languageId & (int)MetadataConsts.LanguageIdMask) << MetadataConsts.LanguageIdOffset;
            var standard = name switch
            {
                "comment" => 1u,
                "string" => 2u,
                _ => 0u
            };
            metadata |= standard << MetadataConsts.TokenTypeOffset;
            if (bold)
            {
                metadata |= MetadataConsts.BoldMask;
            }
            return metadata;
        }
    }
}
