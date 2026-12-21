using Lexi;
using Math.Parsing.Exceptions;
using Math.Parsing.Expressions;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Math.Parsing;

public sealed class Parser(Lexer lexer)
{
    private readonly Lexer lexer = lexer
        ?? throw new ArgumentNullException(nameof(lexer));

    private readonly ref struct ParseResult(
        Expression expression,
        MatchResult matchResult)
    {
        public readonly Expression Expression = expression;
        public readonly MatchResult MatchResult = matchResult;
    }

    public Expression Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var term = ParseTerm(new Source(source));

        var next = Next(term.MatchResult);
        return next.Symbol.IsEndOfSource
            ? term.Expression
            : throw Unexpected(in next, "operator or end of source");
    }

    private ParseResult ParseTerm(Source script)
    {
        var left = ParseFactor(script);

        var matchResult = left.MatchResult;
        matchResult = Next(matchResult);

        while (matchResult.Symbol.IsOperator()
            && matchResult.Symbol.IsTerm())
        {
            var right = ParseFactor(matchResult.Source);

            left = new(
                new BinaryOperation(
                left.Expression,
                right.Expression,
                matchResult.Symbol.TokenId),
                right.MatchResult);

            matchResult = Next(right.MatchResult);
        }

        return left;
    }

    private ParseResult ParseFactor(Source script)
    {
        var left = ParseValue(script);

        var matchResult = left.MatchResult;
        matchResult = Next(matchResult);

        while (matchResult.Symbol.IsOperator()
            && matchResult.Symbol.IsFactor())
        {
            var right = ParseValue(matchResult.Source);

            left = new(
                new BinaryOperation(
                left.Expression,
                right.Expression,
                matchResult.Symbol.TokenId),
                right.MatchResult);

            matchResult = Next(right.MatchResult);
        }

        return left;
    }

    private ParseResult ParseValue(Source source)
    {
        var matchResult = Next(source);

        // Unary minus: fold a run of signs into one, in a loop, so a long run can't exhaust the stack.
        var negative = false;
        while (matchResult.Symbol.TokenId == TokenIds.SUBTRACT)
        {
            negative = !negative;
            matchResult = Next(matchResult);
        }

        if (matchResult.Symbol.IsNumericLiteral())
        {
            return new(ParseNumber(in matchResult, negative), matchResult);
        }

        if (matchResult.Symbol.IsOpenCircumfixDelimiter())
        {
            var term = ParseTerm(matchResult.Source);

            matchResult = Next(term.MatchResult);
            if (matchResult.Symbol.IsCloseCircumfixDelimiter())
            {
                Expression group = new Group(term.Expression);
                return new(negative ? new Negation(group) : group, matchResult);
            }

            throw Unexpected(in matchResult, "close parenthesis");
        }

        throw Unexpected(in matchResult, "number, minus or open parenthesis");
    }

    // Whitespace is trivia: the lexer returns it, the parser steps over it.
    private MatchResult Next(Source source)
    {
        var matchResult = lexer.NextMatch(source);
        while (matchResult.Symbol.TokenId == TokenIds.WHITE_SPACE)
        {
            matchResult = lexer.NextMatch(matchResult);
        }

        return matchResult;
    }

    private MatchResult Next(MatchResult matchResult) => Next(matchResult.Source);

    private static ParseException Unexpected(ref readonly MatchResult matchResult, string expected) =>
        matchResult.Symbol.IsEndOfSource
            ? new UnexpectedEndOfSourceException($"unexpected end of source at {matchResult.Symbol.Offset}. expected {expected}.", matchResult.Symbol.Offset)
            : new UnexpectedTokenException($"unexpected token '{ReadOffending(in matchResult)}' at {matchResult.Symbol.Offset}. expected {expected}.", matchResult.Symbol.Offset);

    private static string ReadOffending(ref readonly MatchResult matchResult)
    {
        // A NoMatch symbol covers one UTF-16 unit; widen it to a whole surrogate pair.
        var span = matchResult.Source.Span;
        var offset = matchResult.Symbol.Offset;
        var length = !matchResult.Symbol.IsMatch && offset + 1 < span.Length && char.IsSurrogatePair(span[offset], span[offset + 1])
            ? 2
            : matchResult.Symbol.Length;
        return span.Slice(offset, length).ToString();
    }

    [SuppressMessage("Style", "IDE0072:Add missing cases", Justification = "switch is complete")]
    private static Number ParseNumber(ref readonly MatchResult matchResult, bool negative)
    {
        var value = matchResult
            .Source
            .ReadSymbol(in matchResult.Symbol);

        var sign = negative ? -1 : 1;
        return matchResult.Symbol.TokenId switch
        {
            TokenIds.INTEGER_LITERAL => new Number(
                NumericTypes.Integer,
                ParseInteger(value, negative, matchResult.Symbol.Offset)),
            TokenIds.FLOATING_POINT_LITERAL => new Number(
                NumericTypes.FloatingPoint,
                sign * ParseDouble(value, matchResult.Symbol.Offset)),
            TokenIds.SCIENTIFIC_NOTATION_LITERAL => new Number(
                NumericTypes.ScientificNotation,
                sign * ParseDouble(value, matchResult.Symbol.Offset)),
            _ => new Number(NumericTypes.NotANumber, 0)
        };
    }

    private static double ParseDouble(ReadOnlySpan<char> value, int offset)
    {
        var number = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        return double.IsFinite(number)
            ? number
            : throw new ParseException($"numeric literal '{value}' at {offset} is out of range.", offset);
    }

    // The literal is unsigned, so parse its magnitude as long: -2147483648 is in range, 2147483648 is not.
    // Negate as double, because an integer has no negative zero.
    private static double ParseInteger(ReadOnlySpan<char> digits, bool negative, int offset) =>
        long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var magnitude)
            && (negative ? -magnitude : magnitude) is >= int.MinValue and <= int.MaxValue
            ? negative ? -(double)magnitude : magnitude
            : throw new ParseException($"integer literal '{(negative ? "-" : string.Empty)}{digits}' at {offset} is out of range.", offset);
}
