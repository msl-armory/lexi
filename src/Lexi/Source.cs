using System.Diagnostics;

namespace Lexi;

/// <summary>Source text and the current offset.</summary>
[DebuggerDisplay("Offset = {Offset}")]
public readonly ref struct Source
{
    private readonly ReadOnlySpan<char> text;

    /// <summary>Initializes the source at <paramref name="offset"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="offset">The offset; a negative value clamps to zero.</param>
    public Source(ReadOnlySpan<char> text, int offset)
    {
        this.text = text;
        Offset = Math.Clamp(offset, 0, int.MaxValue);
    }

    /// <summary>Initializes the source at offset zero.</summary>
    /// <param name="text">The text.</param>
    public Source(ReadOnlySpan<char> text)
        : this(text, 0)
    {
    }

    /// <summary>Initializes the source at <paramref name="offset"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="offset">The offset; a negative value clamps to zero.</param>
    public Source(string text, int offset)
        : this((text ?? throw new ArgumentNullException(nameof(text))).AsSpan(), offset)
    {
    }

    /// <summary>Initializes the source at offset zero.</summary>
    /// <param name="text">The text.</param>
    public Source(string text)
        : this(text, 0)
    {
    }

    /// <summary>The current offset.</summary>
    public int Offset { get; }

    /// <summary>The source text.</summary>
    public ReadOnlySpan<char> Span => text;

    /// <summary>True when the offset is at or past the end.</summary>
    public bool IsEndOfSource => Offset >= text.Length;

    /// <summary>Gets the one-based line and column at an absolute offset.</summary>
    /// <param name="offset">A zero-based offset, clamped to the start or end of the text.</param>
    /// <returns>The line and column in UTF-16 code units. CR, LF and CRLF each start a new line.</returns>
    public (int Line, int Column) GetLineColumn(int offset)
    {
        var end = Math.Clamp(offset, 0, text.Length);
        var line = 1;
        var start = 0;
        while (text[start..end].IndexOfAny('\r', '\n') is var next && next >= 0)
        {
            start += next + 1;
            if (text[start - 1] == '\r' && start < end && text[start] == '\n')
            {
                start++;
            }

            line++;
        }

        return (line, end - start + 1);
    }

    /// <summary>The text from the offset on.</summary>
    public string Remaining() => text[Math.Min(Offset, text.Length)..].ToString();

    /// <summary>
    /// The symbol's text: a slice for a match, <c>"EOF"</c> at the end, or an error message for
    /// <see cref="Pattern.NoMatch"/>.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    public ReadOnlySpan<char> ReadSymbol(ref readonly Symbol symbol) => symbol.IsEndOfSource
        ? "EOF"
        : !symbol.IsMatch
            ? symbol.Offset < text.Length
                ? $"lexer error at offset {symbol.Offset}: unexpected '{text[symbol.Offset]}'"
                : $"lexer error at offset: {symbol.Offset}"
            : text.Slice(symbol.Offset, symbol.Length);

    /// <summary>The full source text.</summary>
    public override string ToString() => text.ToString();

    /// <summary>Creates a <see cref="Source"/> at offset zero.</summary>
    /// <param name="source">The text.</param>
    public static Source FromString(string source) => new(source);
}
