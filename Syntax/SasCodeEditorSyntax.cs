using System.Reflection;
using System.Reflection.Emit;
using AwA.Arc;

namespace SasCodeHub.Syntax;

/// <summary>
/// Hooks the SAS lexer into the AwA.Arc code editor's tokenization pipeline.
/// The editor's language types are internal, so a tiny proxy type implementing <c>ITokenizationSupport</c>
/// is emitted at runtime into a dynamic assembly that bypasses visibility checks, and every call is
/// forwarded to <see cref="SasSyntaxRuntime"/> which produces Monaco-style encoded tokens from <see cref="SasLexer"/>.
/// </summary>
public static class SasCodeEditorSyntax
{
    private static readonly Lazy<SasSyntaxRuntime.ProxyFactory> s_factory = new(static () => new SasSyntaxRuntime.ProxyFactory());

    /// <summary>Registers the "sas" language and its tokenizer on <paramref name="editor"/> and switches it to it.</summary>
    public static bool Attach(CodeEditor editor)
    {
        try
        {
            var host = new SasTokenizationHost(editor);
            var factory = s_factory.Value;
            if (!SasSyntaxRuntime.RegisterThemes(editor))
            {
                Log("theme registration failed");
            }
            if (!factory.TryAttach(editor, host, out var error))
            {
                Log("attach failed: " + error);
                return false;
            }
            var existingReady = editor.OnReady;
            editor.OnReady = readyEditor =>
            {
                HideFoldingGutter(readyEditor);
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

    // The built-in folding contribution always reserves a 16px gutter column after the line numbers,
    // which leaves a blank gap and pushes line numbers away from the code when nothing is foldable.
    private static void HideFoldingGutter(CodeEditor editor)
    {
        try
        {
            var gutter = typeof(CodeEditor).GetProperty("Gutter", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(editor);
            var column = gutter?.GetType().GetMethod("Get", BindingFlags.Instance | BindingFlags.Public)?.Invoke(gutter, new object[] { "folding" });
            var isVisible = column?.GetType().GetProperty("IsVisible", BindingFlags.Instance | BindingFlags.Public);
            if (isVisible is not null && isVisible.CanWrite)
            {
                isVisible.SetValue(column, false);
            }
        }
        catch (Exception ex)
        {
            Log("hide folding gutter failed: " + ex);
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
    public sealed class SasTokenizationHost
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
                var document = SasSyntaxRuntime.Lexer.Tokenize(text);
                _cachedText = text;
                _cachedDocument = document;
                return document;
            }
        }
    }
}

/// <summary>Tokenization callback target invoked from the emitted proxy.</summary>
public static class SasSyntaxRuntime
{
    internal static readonly SasLexer Lexer = new(SasKeywordData.Load());

    private static readonly object s_sync = new();
    private static Type? s_tokenType;
    private static Type? s_tokenizationResultType;
    private static Type? s_encodedResultType;
    private static Type? s_metadataType;
    private static Type? s_themeDataType;
    private static Type? s_tokenThemeRuleType;
    private static uint s_languageIdMask;
    private static uint s_tokenTypeMask;
    private static uint s_fontStyleMask;
    private static uint s_boldMask;
    private static int s_languageIdOffset;
    private static int s_tokenTypeOffset;
    private static int s_fontStyleOffset;

    // Cached per tokenization session: theme metadata lookups are keyed by the theme instance so a theme switch refreshes them.
    private static readonly Dictionary<(object Theme, string Token), uint> s_themeCache = new();
    private static readonly object s_themeLock = new();

    internal static void EnsureMetadataTypes(Type tokenizationSupportType)
    {
        if (s_tokenType is not null)
        {
            return;
        }
        lock (s_sync)
        {
            if (s_tokenType is not null)
            {
                return;
            }
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Concat(new[] { tokenizationSupportType.Assembly })
                .Distinct()
                .ToArray();
            foreach (var assembly in assemblies)
            {
                if (s_tokenType is null)
                {
                    s_tokenType = assembly.GetType("AwA.Arc.Editor.Languages.Token");
                }
                if (s_tokenizationResultType is null)
                {
                    s_tokenizationResultType = assembly.GetType("AwA.Arc.Editor.Languages.TokenizationResult");
                }
                if (s_encodedResultType is null)
                {
                    s_encodedResultType = assembly.GetType("AwA.Arc.Editor.Languages.EncodedTokenizationResult");
                }
                if (s_metadataType is null)
                {
                    s_metadataType = assembly.GetType("AwA.Arc.Editor.Tokens.MetadataConsts");
                }
                if (s_themeDataType is null)
                {
                    s_themeDataType = assembly.GetType("AwA.Arc.Editor.Standalone.StandaloneThemeData");
                }
                if (s_tokenThemeRuleType is null)
                {
                    s_tokenThemeRuleType = assembly.GetType("AwA.Arc.Editor.Languages.TokenThemeRule");
                }
            }
            if (s_tokenType is null || s_tokenizationResultType is null || s_encodedResultType is null || s_metadataType is null ||
                s_themeDataType is null || s_tokenThemeRuleType is null)
            {
                throw new InvalidOperationException(
                    $"SAS syntax types not found: token={s_tokenType}, result={s_tokenizationResultType}, encoded={s_encodedResultType}, metadata={s_metadataType}, theme={s_themeDataType}, rule={s_tokenThemeRuleType}");
            }
            s_languageIdMask = GetConst("LanguageIdMask");
            s_tokenTypeMask = GetConst("TokenTypeMask");
            s_fontStyleMask = GetConst("FontStyleMask");
            s_boldMask = GetConst("BoldMask");
            s_languageIdOffset = GetOffset("LanguageIdOffset");
            s_tokenTypeOffset = GetOffset("TokenTypeOffset");
            s_fontStyleOffset = GetOffset("FontStyleOffset");
        }
    }

    private static uint GetConst(string name) => (uint)s_metadataType!.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    private static int GetOffset(string name) => (int)s_metadataType!.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    // SAS syntax palette (matches the original Avalonia app's SasEditorTheme / sas-light-color-theme).
    private static readonly (string Token, string Foreground)[] s_sasLightRules =
    [
        ("keyword", "3578C5"),
        ("sas-section-keyword", "224C7C"),
        ("comment", "647F29"),
        ("sas-macro-keyword-param", "054894"),
        ("sas-cards-data", "AD6531"),
        ("string", "8F4238"),
        ("number", "3C8275"),
    ];

    private static readonly (string Token, string Foreground)[] s_sasDarkRules =
    [
        ("keyword", "4398F9"),
        ("sas-section-keyword", "92C3FC"),
        ("comment", "97C03F"),
        ("sas-macro-keyword-param", "97C6FC"),
        ("sas-cards-data", "FAAA6B"),
        ("string", "F17E70"),
        ("number", "54B6A4"),
    ];

    /// <summary>Overrides the editor's built-in "vs"/"vs-dark" themes with the SAS syntax palette.</summary>
    internal static bool RegisterThemes(CodeEditor editor)
    {
        try
        {
            var services = ProxyFactory.GetLanguageServices(editor);
            var themeService = services.GetType().GetProperty("ThemeService")!.GetValue(services)!;
            return RegisterThemes(themeService);
        }
        catch (Exception ex)
        {
            SasCodeEditorSyntax.Log("theme service lookup exception: " + ex);
            return false;
        }
    }

    internal static bool RegisterThemes(object themeService)
    {
        try
        {
            var themeServiceType = themeService.GetType();
            EnsureThemeTypes(themeServiceType.Assembly);
            var defineTheme = themeServiceType.GetMethod("DefineTheme", new[] { typeof(string), s_themeDataType! })!;
            defineTheme.Invoke(themeService, new[] { (object)"vs", BuildThemeData("vs", s_sasLightRules) });
            defineTheme.Invoke(themeService, new[] { (object)"vs-dark", BuildThemeData("vs-dark", s_sasDarkRules) });
            return true;
        }
        catch (Exception ex)
        {
            SasCodeEditorSyntax.Log("theme registration exception: " + ex);
            return false;
        }
    }

    private static void EnsureThemeTypes(Assembly anchor)
    {
        if (s_themeDataType is not null && s_tokenThemeRuleType is not null)
        {
            return;
        }
        lock (s_sync)
        {
            if (s_themeDataType is not null && s_tokenThemeRuleType is not null)
            {
                return;
            }
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Concat(new[] { anchor }).Distinct())
            {
                s_themeDataType ??= assembly.GetType("AwA.Arc.Editor.Standalone.StandaloneThemeData");
                s_tokenThemeRuleType ??= assembly.GetType("AwA.Arc.Editor.Languages.TokenThemeRule");
            }
            if (s_themeDataType is null || s_tokenThemeRuleType is null)
            {
                throw new InvalidOperationException($"SAS theme types not found: theme={s_themeDataType}, rule={s_tokenThemeRuleType}");
            }
        }
    }

    private static object BuildThemeData(string baseTheme, (string Token, string Foreground)[] rules)
    {
        var ruleType = s_tokenThemeRuleType!;
        var listType = typeof(List<>).MakeGenericType(ruleType);
        var rulesList = (System.Collections.IList)Activator.CreateInstance(listType)!;
        var foregroundProperty = ruleType.GetProperty("Foreground")!;
        foreach (var (token, foreground) in rules)
        {
            var rule = Activator.CreateInstance(ruleType, token)!;
            foregroundProperty.SetValue(rule, foreground);
            rulesList.Add(rule);
        }
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        return Activator.CreateInstance(s_themeDataType!, baseTheme, true, rulesList, colors)!;
    }

    internal static Type TokenType => s_tokenType!;
    internal static Type TokenizationResultType => s_tokenizationResultType!;
    internal static Type EncodedResultType => s_encodedResultType!;

    /// <summary>Called by the emitted proxy: tokenizes one line into a plain <c>TokenizationResult</c>.</summary>
    public static object TokenizeLine(object hostObject, string line, bool hasEol, int lineIndex)
    {
        var host = (SasCodeEditorSyntax.SasTokenizationHost)hostObject;
        var session = TokenizationSession.Create(host);
        var spans = session.SpansFor(lineIndex, line);
        var tokenType = s_tokenType!;
        var listType = typeof(List<>).MakeGenericType(tokenType);
        var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
        var ctor = tokenType.GetConstructor(new[] { typeof(int), typeof(string), typeof(string) })!;
        foreach (var (offset, name, _) in spans)
        {
            list.Add(ctor.Invoke(new object[] { offset, name, "sas" }));
        }
        var resultCtor = s_tokenizationResultType!.GetConstructors()[0];
        return resultCtor.Invoke(new object[] { list, session.CreateState(lineIndex + 1) });
    }

    /// <summary>Called by the emitted proxy: tokenizes one line into Monaco-style encoded tokens.</summary>
    public static object TokenizeEncodedLine(object hostObject, string line, bool hasEol, int lineIndex)
    {
        var host = (SasCodeEditorSyntax.SasTokenizationHost)hostObject;
        var session = TokenizationSession.Create(host);
        var spans = session.SpansFor(lineIndex, line);
        var encoded = new List<uint>(spans.Count * 2);
        var defaultMetadata = session.Metadata(string.Empty, bold: false);
        var lastOffset = -1;
        foreach (var (offset, name, bold) in spans)
        {
            if (offset == lastOffset)
            {
                continue;
            }
            lastOffset = offset;
            encoded.Add((uint)offset);
            encoded.Add(name.Length == 0 && !bold ? defaultMetadata : session.Metadata(name, bold));
        }
        if (encoded.Count == 0)
        {
            encoded.Add(0);
            encoded.Add(defaultMetadata);
        }
        var resultCtor = s_encodedResultType!.GetConstructors()[0];
        return resultCtor.Invoke(new object[] { encoded.ToArray(), session.CreateState(lineIndex + 1) });
    }

    private sealed class TokenizationSession
    {
        private readonly SasCodeEditorSyntax.SasTokenizationHost _host;
        private object? _langId;
        private object? _tokenTheme;

        private TokenizationSession(SasCodeEditorSyntax.SasTokenizationHost host) => _host = host;

        public static TokenizationSession Create(SasCodeEditorSyntax.SasTokenizationHost host) => new(host);

        public object CreateState(int lineIndex) => Activator.CreateInstance(ProxyFactory.StateType!, lineIndex)!;

        public List<(int Offset, string Name, bool Bold)> SpansFor(int lineIndex, string line)
        {
            var result = new List<(int Offset, string Name, bool Bold)>();
            var document = _host.GetDocument(line);
            SasTokenSpan[] spans;
            if (lineIndex >= 0 && lineIndex < document.Lines.Count)
            {
                spans = document.Lines[lineIndex];
            }
            else
            {
                // Fallback for a detached line: tokenize the line on its own.
                var single = Lexer.Tokenize(line ?? string.Empty);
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
                    result.Add((position, string.Empty, false));
                }
                if (start >= position)
                {
                    result.Add((start, name, bold));
                }
                position = Math.Max(position, end);
            }
            if (position < lineLength || result.Count == 0)
            {
                result.Add((Math.Min(position, lineLength), string.Empty, false));
            }
            return result;
        }

        public uint Metadata(string name, bool bold)
        {
            EnsureTheme();
            uint metadata;
            lock (s_themeLock)
            {
                var key = (_tokenTheme!, name);
                if (!s_themeCache.TryGetValue(key, out metadata))
                {
                    metadata = MatchTheme(name);
                    s_themeCache[key] = metadata;
                }
            }
            // MetadataConsts masks are already positioned; only values (language id, standard token type, bold) get shifted.
            metadata &= ~s_languageIdMask;
            metadata &= ~s_tokenTypeMask;
            metadata &= ~s_fontStyleMask;
            var langId = LanguageIdValue();
            metadata |= (uint)(langId & (int)s_languageIdMask) << s_languageIdOffset;
            var standard = name switch
            {
                "comment" => 1u,
                "string" => 2u,
                _ => 0u
            };
            metadata |= standard << s_tokenTypeOffset;
            if (bold)
            {
                metadata |= s_boldMask;
            }
            return metadata;
        }

        private void EnsureTheme()
        {
            if (_tokenTheme is not null)
            {
                return;
            }
            var services = ProxyFactory.GetLanguageServices(_host.Editor);
            var servicesType = services.GetType();
            var themeService = servicesType.GetProperty("ThemeService")!.GetValue(services)!;
            var theme = themeService.GetType().GetMethod("GetColorTheme")!.Invoke(themeService, null)!;
            _tokenTheme = theme.GetType().GetProperty("TokenTheme")!.GetValue(theme)!;
            var langService = servicesType.GetProperty("LanguageService")!.GetValue(services)!;
            var codec = langService.GetType().GetProperty("Codec")!.GetValue(langService)!;
            _langId = codec.GetType().GetMethod("EncodeLanguageId", new[] { typeof(string) })!.Invoke(codec, new object[] { "sas" });
        }

        private uint MatchTheme(string name)
        {
            var match = _tokenTheme!.GetType().GetMethod("Match", new[] { _langId!.GetType(), typeof(string) })!;
            var value = (uint)match.Invoke(_tokenTheme, new[] { _langId, name })!;
            return value;
        }

        private int LanguageIdValue()
        {
            var langId = _langId!;
            var type = langId.GetType();
            var valueField = type.GetField("Value", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                             ?? type.GetField("_value", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (valueField is not null)
            {
                return Convert.ToInt32(valueField.GetValue(langId));
            }
            try
            {
                return Convert.ToInt32(langId);
            }
            catch (Exception)
            {
                return 0;
            }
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

    /// <summary>Emits and caches the proxy type implementing the editor's internal tokenization interface.</summary>
    internal sealed class ProxyFactory
    {
        internal static Type? StateType { get; private set; }

        public string ProxyTypeName => _proxyType?.FullName ?? "<null>";

        private readonly Type? _supportInterface;
        private readonly Type? _proxyType;
        private readonly FieldInfo? _hostField;
        private readonly string? _error;

        public ProxyFactory()
        {
            try
            {
                var supportType = FindType("AwA.Arc.Editor.Languages.ITokenizationSupport");
                var stateInterface = FindType("AwA.Arc.Editor.Languages.IState");
                if (supportType is null || stateInterface is null)
                {
                    _error = $"ITokenizationSupport/IState not found (support={supportType}, state={stateInterface})";
                    return;
                }
                EnsureMetadataTypes(supportType);
                _supportInterface = supportType;

                var assemblyName = new AssemblyName("SasCodeHub.SasSyntax.Dynamic");
                var assembly = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
                var module = assembly.DefineDynamicModule("Main");

                // IgnoresAccessChecksTo lets the emitted type implement the editor's internal interface.
                var ignoreAttrType = module.DefineType(
                    "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute",
                    TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
                    typeof(Attribute));
                var nameField = ignoreAttrType.DefineField("_assemblyName", typeof(string), FieldAttributes.Private | FieldAttributes.InitOnly);
                var ctor = ignoreAttrType.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(string) });
                var ctorIl = ctor.GetILGenerator();
                ctorIl.Emit(OpCodes.Ldarg_0);
                ctorIl.Emit(OpCodes.Call, typeof(Attribute).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes)!);
                ctorIl.Emit(OpCodes.Ldarg_0);
                ctorIl.Emit(OpCodes.Ldarg_1);
                ctorIl.Emit(OpCodes.Stfld, nameField);
                ctorIl.Emit(OpCodes.Ret);
                var getter = ignoreAttrType.DefineMethod("get_AssemblyName", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.SpecialName, typeof(string), Type.EmptyTypes);
                var getterIl = getter.GetILGenerator();
                getterIl.Emit(OpCodes.Ldarg_0);
                getterIl.Emit(OpCodes.Ldfld, nameField);
                getterIl.Emit(OpCodes.Ret);
                var ignoreType = ignoreAttrType.CreateType()!;
                var ignoreCtor = ignoreType.GetConstructor(new[] { typeof(string) })!;
                foreach (var target in new[] { "AwA.Arc.Monarch", "AwA.Arc.Editor", "AwA.Arc.Editor.Controls" })
                {
                    try
                    {
                        assembly.SetCustomAttribute(new CustomAttributeBuilder(ignoreCtor, new object[] { target }));
                    }
                    catch (Exception)
                    {
                    }
                }

                // SasState : IState
                var stateBuilder = module.DefineType("SasSyntaxState", TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed, typeof(object), new[] { stateInterface });
                var indexField = stateBuilder.DefineField("Index", typeof(int), FieldAttributes.Public);
                var stateCtor = stateBuilder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(int) });
                var stateCtorIl = stateCtor.GetILGenerator();
                stateCtorIl.Emit(OpCodes.Ldarg_0);
                stateCtorIl.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
                stateCtorIl.Emit(OpCodes.Ldarg_0);
                stateCtorIl.Emit(OpCodes.Ldarg_1);
                stateCtorIl.Emit(OpCodes.Stfld, indexField);
                stateCtorIl.Emit(OpCodes.Ret);

                var cloneMethod = stateBuilder.DefineMethod("Clone", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Final, stateInterface, Type.EmptyTypes);
                var cloneIl = cloneMethod.GetILGenerator();
                cloneIl.Emit(OpCodes.Ldarg_0);
                cloneIl.Emit(OpCodes.Ldfld, indexField);
                cloneIl.Emit(OpCodes.Newobj, stateCtor);
                cloneIl.Emit(OpCodes.Ret);

                var equalsMethod = stateBuilder.DefineMethod("Equals", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Final, typeof(bool), new[] { stateInterface });
                var equalsIl = equalsMethod.GetILGenerator();
                var notEqual = equalsIl.DefineLabel();
                equalsIl.Emit(OpCodes.Ldarg_1);
                equalsIl.Emit(OpCodes.Isinst, stateBuilder);
                equalsIl.Emit(OpCodes.Dup);
                equalsIl.Emit(OpCodes.Brfalse, notEqual);
                equalsIl.Emit(OpCodes.Ldfld, indexField);
                equalsIl.Emit(OpCodes.Ldarg_0);
                equalsIl.Emit(OpCodes.Ldfld, indexField);
                equalsIl.Emit(OpCodes.Ceq);
                equalsIl.Emit(OpCodes.Ret);
                equalsIl.MarkLabel(notEqual);
                equalsIl.Emit(OpCodes.Pop);
                equalsIl.Emit(OpCodes.Ldc_I4_0);
                equalsIl.Emit(OpCodes.Ret);

                StateType = stateBuilder.CreateType()!;

                // Proxy : ITokenizationSupport
                var proxyBuilder = module.DefineType("SasSyntaxTokenizationSupport", TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed, typeof(object), new[] { supportType });
                var hostField = proxyBuilder.DefineField("Host", typeof(object), FieldAttributes.Public);
                var proxyCtor = proxyBuilder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
                var proxyCtorIl = proxyCtor.GetILGenerator();
                proxyCtorIl.Emit(OpCodes.Ldarg_0);
                proxyCtorIl.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
                proxyCtorIl.Emit(OpCodes.Ret);

                // GetInitialState()
                var getInitial = proxyBuilder.DefineMethod("GetInitialState", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Final, stateInterface, Type.EmptyTypes);
                var initialIl = getInitial.GetILGenerator();
                initialIl.Emit(OpCodes.Ldc_I4_0);
                initialIl.Emit(OpCodes.Newobj, stateCtor);
                initialIl.Emit(OpCodes.Ret);

                // Tokenize(string, bool, IState)
                var tokenizeResultType = TokenizationResultType;
                var tokenize = proxyBuilder.DefineMethod("Tokenize", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Final, tokenizeResultType, new[] { typeof(string), typeof(bool), stateInterface });
                var tokenizeIl = tokenize.GetILGenerator();
                EmitForward(tokenizeIl, hostField, StateType, "TokenizeLine", tokenizeResultType);

                // TokenizeEncoded(string, bool, IState)
                var encodedResultType = EncodedResultType;
                var tokenizeEncoded = proxyBuilder.DefineMethod("TokenizeEncoded", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Final, encodedResultType, new[] { typeof(string), typeof(bool), stateInterface });
                var encodedIl = tokenizeEncoded.GetILGenerator();
                EmitForward(encodedIl, hostField, StateType, "TokenizeEncodedLine", encodedResultType);

                _proxyType = proxyBuilder.CreateType()!;
                _hostField = _proxyType.GetField("Host")!;
            }
            catch (Exception ex)
            {
                _error = ex.ToString();
                SasCodeEditorSyntax.Log("proxy build failed: " + _error);
            }
        }

        private static void EmitForward(ILGenerator il, FieldInfo hostField, Type stateType, string runtimeMethod, Type resultType)
        {
            var indexField = stateType.GetField("Index")!;
            var runtime = typeof(SasSyntaxRuntime).GetMethod(runtimeMethod, BindingFlags.Public | BindingFlags.Static)!;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, hostField);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Castclass, stateType);
            il.Emit(OpCodes.Ldfld, indexField);
            il.Emit(OpCodes.Call, runtime);
            il.Emit(OpCodes.Castclass, resultType);
            il.Emit(OpCodes.Ret);
        }

        private static Type? FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName, throwOnError: false);
                if (type is not null)
                {
                    return type;
                }
            }
            return null;
        }

        internal static object GetLanguageServices(CodeEditor editor)
        {
            var property = typeof(CodeEditor).GetProperty("LanguageServices", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            return property.GetValue(editor)!;
        }

        public bool TryAttach(CodeEditor editor, SasCodeEditorSyntax.SasTokenizationHost host, out string? error)
        {
            error = _error;
            if (_proxyType is null || _supportInterface is null)
            {
                return false;
            }
            try
            {
                var services = GetLanguageServices(editor);
                var servicesType = services.GetType();
                var langService = servicesType.GetProperty("LanguageService")!.GetValue(services)!;
                var codec = langService.GetType().GetProperty("Codec")!.GetValue(langService)!;
                codec.GetType().GetMethod("Register", new[] { typeof(string) })!.Invoke(codec, new object[] { "sas" });

                var registerLanguage = langService.GetType().GetMethod("RegisterLanguage")!;
                var extensionType = registerLanguage.GetParameters()[0].ParameterType;
                var extension = Activator.CreateInstance(extensionType, "sas")!;
                SetProperty(extensionType, extension, "Aliases", new[] { "SAS", "sas" });
                SetProperty(extensionType, extension, "Extensions", new[] { ".sas" });
                SetProperty(extensionType, extension, "Mimetypes", new[] { "text/x-sas" });
                registerLanguage.Invoke(langService, new[] { extension });

                var registry = servicesType.GetProperty("TokenizationRegistry")!.GetValue(services)!;
                var register = registry.GetType().GetMethods().FirstOrDefault(m => m.Name == "Register" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string));
                if (register is null)
                {
                    error = "TokenizationRegistry.Register not found";
                    return false;
                }
                var proxy = Activator.CreateInstance(_proxyType)!;
                _hostField!.SetValue(proxy, host);
                register.Invoke(registry, new[] { (object)"sas", proxy });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.ToString();
                SasCodeEditorSyntax.Log("attach exception: " + error);
                return false;
            }
        }

        private static void SetProperty(Type type, object instance, string name, object value)
        {
            try
            {
                type.GetProperty(name)?.SetValue(instance, value);
            }
            catch (Exception)
            {
            }
        }
    }
}
