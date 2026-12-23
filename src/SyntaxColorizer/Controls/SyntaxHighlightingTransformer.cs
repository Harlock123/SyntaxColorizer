using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using SyntaxColorizer.Themes;
using SyntaxColorizer.Tokenization;

namespace SyntaxColorizer.Controls;

/// <summary>
/// A document colorizing transformer that applies syntax highlighting using our tokenizers.
/// </summary>
public class SyntaxHighlightingTransformer : DocumentColorizingTransformer
{
    private SyntaxLanguage _language = SyntaxLanguage.None;
    private SyntaxTheme _theme = BuiltInThemes.Default;
    private ITextSourceVersion? _cachedVersion;
    private List<Token>? _cachedTokens;

    /// <summary>
    /// Gets or sets the programming language for syntax highlighting.
    /// </summary>
    public SyntaxLanguage Language
    {
        get => _language;
        set
        {
            if (_language != value)
            {
                _language = value;
                InvalidateCache();
            }
        }
    }

    /// <summary>
    /// Gets or sets the syntax highlighting theme.
    /// </summary>
    public SyntaxTheme Theme
    {
        get => _theme;
        set
        {
            if (_theme != value)
            {
                _theme = value;
                // No need to invalidate cache, just need to re-render
            }
        }
    }

    /// <summary>
    /// Invalidates the token cache, forcing re-tokenization on next render.
    /// </summary>
    public void InvalidateCache()
    {
        _cachedVersion = null;
        _cachedTokens = null;
    }

    /// <inheritdoc/>
    protected override void ColorizeLine(DocumentLine line)
    {
        if (_language == SyntaxLanguage.None)
            return;

        var tokenizer = TokenizerFactory.GetTokenizer(_language);
        if (tokenizer == null)
            return;

        // Tokenize the whole document once per version of it. The version is checked rather than the
        // text, so drawing a line doesn't build or compare the whole document.
        var document = CurrentContext.Document;
        var version = document.Version;

        if (_cachedTokens == null || version == null || !ReferenceEquals(version, _cachedVersion))
        {
            try
            {
                _cachedTokens = tokenizer.Tokenize(document.Text).ToList();
                _cachedVersion = version;
            }
            catch
            {
                // If tokenization fails, skip highlighting
                return;
            }
        }

        var tokens = _cachedTokens;
        var lineStartOffset = line.Offset;
        var lineEndOffset = line.EndOffset;

        // Tokens come in document order, so find the first one that reaches this line instead of
        // walking every token in the document for every line drawn.
        for (var i = FirstTokenEndingAfter(tokens, lineStartOffset); i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.StartIndex >= lineEndOffset)
                break;

            // Calculate the portion of the token that's on this line
            var startInLine = Math.Max(token.StartIndex, lineStartOffset);
            var endInLine = Math.Min(token.EndIndex, lineEndOffset);

            if (startInLine >= endInLine)
                continue;

            var style = _theme.GetStyle(token.Type);

            try
            {
                ChangeLinePart(startInLine, endInLine, element =>
                {
                    if (style.Foreground != null)
                    {
                        element.TextRunProperties.SetForegroundBrush(style.Foreground);
                    }

                    if (style.Background != null)
                    {
                        element.TextRunProperties.SetBackgroundBrush(style.Background);
                    }

                    if (style.FontWeight != FontWeight.Normal)
                    {
                        element.TextRunProperties.SetTypeface(new Typeface(
                            element.TextRunProperties.Typeface.FontFamily,
                            style.FontStyle,
                            style.FontWeight));
                    }
                    else if (style.FontStyle != FontStyle.Normal)
                    {
                        element.TextRunProperties.SetTypeface(new Typeface(
                            element.TextRunProperties.Typeface.FontFamily,
                            style.FontStyle,
                            element.TextRunProperties.Typeface.Weight));
                    }

                    if (style.IsUnderline)
                    {
                        element.TextRunProperties.SetTextDecorations(TextDecorations.Underline);
                    }
                });
            }
            catch
            {
                // Ignore any errors during colorization
            }
        }
    }

    /// <summary>The index of the first token that ends after <paramref name="offset"/>, or the count if none do.</summary>
    private static int FirstTokenEndingAfter(List<Token> tokens, int offset)
    {
        int low = 0, high = tokens.Count;
        while (low < high)
        {
            var mid = (low + high) >>> 1;
            if (tokens[mid].EndIndex <= offset)
                low = mid + 1;
            else
                high = mid;
        }
        return low;
    }
}
