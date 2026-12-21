using Math.Parsing.Exceptions;
using Math.Parsing.Expressions;
using System.Diagnostics.CodeAnalysis;

namespace Math.Parsing.Tests;

// Pins #75: binary minus without spaces, and input left over after the top-level expression.
[ExcludeFromCodeCoverage]
public sealed class MathParserTrailingInputTests(Parser parser)
{
    private readonly Parser parser = parser ?? throw new ArgumentNullException(nameof(parser));

    [Fact]
    public void Parse_MinusWithoutSpaces_IsSubtraction()
    {
        var expression = parser.Parse("1-2");

        var operation = Assert.IsType<BinaryOperation>(expression);
        Assert.Equal(TokenIds.SUBTRACT, operation.OperatorId);
        Assert.Equal(-1, expression.Evaluate());
    }

    [Theory]
    [InlineData("1 2")]
    [InlineData("1 )")]
    [InlineData("1 + 2 3")]
    public void Parse_TrailingToken_ThrowsUnexpectedToken(string source) =>
        Assert.Throws<UnexpectedTokenException>(() => parser.Parse(source));

    [Theory]
    [InlineData("1 +")]
    [InlineData("1 *")]
    [InlineData("1 + 2 *")]
    public void Parse_DanglingOperator_ThrowsUnexpectedEndOfSource(string source) =>
        Assert.Throws<UnexpectedEndOfSourceException>(() => parser.Parse(source));

    [Theory]
    [InlineData("-2", -2)]
    [InlineData("--2", 2)]
    [InlineData("2--3", 5)]
    [InlineData("-2 * 3", -6)]
    [InlineData("-(1 + 2)", -3)]
    [InlineData("-1.5", -1.5)]
    [InlineData("-1e3", -1000)]
    [InlineData("--(1)", 1)]
    [InlineData("1 / -0", double.NegativeInfinity)]
    [InlineData("1 / --0", double.PositiveInfinity)]
    public void Parse_UnaryMinus_Negates(string source, double expected) =>
        Assert.Equal(expected, parser.Parse(source).Evaluate());

    [Fact]
    public void Parse_TrailingWhitespaceAfterOperator_ThrowsUnexpectedEndOfSource() =>
        Assert.Throws<UnexpectedEndOfSourceException>(() => parser.Parse("1 + "));

    [Theory]
    [InlineData("99999999999")]
    [InlineData("2147483648")]
    [InlineData("-2147483649")]
    [InlineData("99999999999999999999")]
    [InlineData("1e999")]
    [InlineData("-1.5e999")]
    public void Parse_NumericOverflow_ThrowsParseException(string source) =>
        Assert.Throws<ParseException>(() => parser.Parse(source));

    [Theory]
    [InlineData("-2147483648", int.MinValue)]
    [InlineData("2147483647", int.MaxValue)]
    public void Parse_IntegerAtRangeLimit_IsNumber(string source, int expected)
    {
        var number = Assert.IsType<Number>(parser.Parse(source));
        Assert.Equal(NumericTypes.Integer, number.Type);
        Assert.Equal(expected, number.Value);
    }

    [Fact]
    public void Parse_NegatedGroup_IsNegation() =>
        Assert.IsType<Negation>(parser.Parse("-(1)"));

    [Fact]
    public void Parse_LongRunOfMinusSigns_DoesNotOverflowTheStack() =>
        Assert.Equal(-1, parser.Parse(new string('-', 100_001) + "1").Evaluate());

    [Theory]
    [InlineData("(1 x)", "'x'")]
    [InlineData("1 + $abc def", "'$'")]
    public void Parse_UnlexableCharacter_ThrowsUnexpectedTokenNamingIt(string source, string quoted)
    {
        var exception = Assert.Throws<UnexpectedTokenException>(() => parser.Parse(source));
        Assert.Contains(quoted, exception.Message, StringComparison.Ordinal);
    }
}
