using System.Diagnostics.CodeAnalysis;

namespace Lexi.Tests;

[ExcludeFromCodeCoverage]
public sealed class SourceTests
{
    [Fact]
    public void Constructor_NullText_Throws() =>
        Assert.Throws<ArgumentNullException>(() => _ = new Source(null!));

    [Fact]
    public void Constructor_DefaultsOffsetToZero()
    {
        var source = new Source("abc");

        Assert.Equal(0, source.Offset);
    }

    [Fact]
    public void Constructor_SpanOverload_DefaultsOffsetToZero()
    {
        var source = new Source("abc".AsSpan());

        Assert.Equal(0, source.Offset);
        Assert.Equal("abc", source.ToString());
    }

    [Fact]
    public void Constructor_NegativeOffset_ClampsToZero()
    {
        var source = new Source("abc", -5);

        Assert.Equal(0, source.Offset);
    }

    [Fact]
    public void Constructor_OffsetWithinBounds_Preserved()
    {
        var source = new Source("abc", 2);

        Assert.Equal(2, source.Offset);
    }

    [Fact]
    public void IsEndOfSource_TrueWhenOffsetAtLength()
    {
        var source = new Source("abc", 3);

        Assert.True(source.IsEndOfSource);
    }

    [Fact]
    public void IsEndOfSource_FalseWhenOffsetBeforeLength()
    {
        var source = new Source("abc", 2);

        Assert.False(source.IsEndOfSource);
    }

    [Fact]
    public void Remaining_OffsetPastEnd_ReturnsEmpty() =>
        Assert.Equal(string.Empty, new Source("ab", 5).Remaining());

    [Theory]
    [InlineData("", 0, 1, 1)]
    [InlineData("abc", -1, 1, 1)]
    [InlineData("abc", 2, 1, 3)]
    [InlineData("abc", 10, 1, 4)]
    [InlineData("ab\ncd", 2, 1, 3)]
    [InlineData("ab\ncd", 3, 2, 1)]
    [InlineData("ab\rcd", 4, 2, 2)]
    [InlineData("ab\r\ncd", 3, 2, 1)]
    [InlineData("ab\r\ncd", 4, 2, 1)]
    [InlineData("\r\n\n\r", 4, 4, 1)]
    [InlineData("a\n\t\U0001F600x", 5, 2, 4)]
    public void GetLineColumn_UsesAbsoluteOffsets(string text, int offset, int line, int column)
    {
        var source = new Source(text, 1);

        Assert.Equal((line, column), source.GetLineColumn(offset));
    }

    [Fact]
    public void Remaining_ReturnsTextAfterOffset()
    {
        var source = new Source("abcdef", 2);

        Assert.Equal("cdef", source.Remaining());
    }

    [Fact]
    public void ToString_ReturnsFullText()
    {
        var source = new Source("abcdef", 3);

        Assert.Equal("abcdef", source.ToString());
    }

    [Fact]
    public void FromString_CreatesSourceWithZeroOffset()
    {
        var source = Source.FromString("abcdef");

        Assert.Equal(0, source.Offset);
        Assert.Equal("abcdef", source.ToString());
    }

    [Fact]
    public void ReadSymbol_EndOfSource_ReturnsEof()
    {
        var source = new Source("abc");
        var symbol = new Symbol(3, 0, Pattern.EndOfSource);

        Assert.Equal("EOF", source.ReadSymbol(in symbol));
    }

    [Fact]
    public void ReadSymbol_NoMatch_NamesTheOffendingCharacter()
    {
        var source = new Source("abc");
        var symbol = new Symbol(2, 1, Pattern.NoMatch);

        Assert.Equal("lexer error at offset 2: unexpected 'c'", source.ReadSymbol(in symbol));
    }

    [Fact]
    public void ReadSymbol_NoMatch_OffsetOutOfRange_ReturnsPlainError()
    {
        var source = new Source("abc");
        var symbol = new Symbol(3, 0, Pattern.NoMatch);

        Assert.Equal("lexer error at offset: 3", source.ReadSymbol(in symbol));
    }

    [Fact]
    public void ReadSymbol_Match_ReturnsMatchedSlice()
    {
        var source = new Source("abcdef");
        var symbol = new Symbol(1, 3, 1);

        Assert.Equal("bcd", source.ReadSymbol(in symbol));
    }
}
