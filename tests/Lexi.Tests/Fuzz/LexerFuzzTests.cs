using CsCheck;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Lexi.Tests.Fuzz;

// Differential fuzzing: the lexer must produce the same token stream as a naive reference lexer built from the
// documented rules (longest match wins; ties go to the lowest pattern index;
// a match counts only if it starts at the current offset). Vocabularies and inputs are both random, drawn from
// small alphabets so that patterns collide often. Run longer with the CsCheck_Time env var (seconds per property).
// A Regex caches one runner; another test class using the same CommonPatterns singleton on another thread makes
// EnumerateMatches allocate a fresh runner, so the zero-allocation property must not run in parallel with others.
[CollectionDefinition(DisableParallelization = true)]
[ExcludeFromCodeCoverage]
public sealed class NonParallelFuzz;

[Collection(typeof(NonParallelFuzz))]
[ExcludeFromCodeCoverage]
public sealed partial class LexerFuzzTests
{
    private const RegexOptions ReferenceOptions = RegexOptions.ExplicitCapture | RegexOptions.Singleline;

    // Pattern is built the usual way. Anchored is a hand-written \G twin built with its own options, independent of
    // how Pattern wraps strings; for a generated \G regex the twin is the pattern itself. Alphabet holds sample
    // characters the pattern matches (not a complete set), so generated input exercises the chosen vocabulary.
    private sealed record Entry(string Name, Pattern Pattern, Pattern Anchored, Regex Reference, uint TokenId, string Alphabet);

    [GeneratedRegex("a+")]
    private static partial Regex UnanchoredAs();

    [GeneratedRegex(@"\d")]
    private static partial Regex UnanchoredDigit();

    [GeneratedRegex(" ")]
    private static partial Regex UnanchoredSpace();

    private static readonly Entry[] MatchPool = BuildMatchPool();

    private static Entry FromString(string pattern, string twin, string alphabet, uint tokenId) =>
        new(
            pattern,
            Pattern.New(pattern, tokenId),
            Pattern.New(new Regex(twin, RegexOptions.None), tokenId),
            new Regex(pattern, ReferenceOptions),
            tokenId,
            alphabet);

    private static Entry FromRegex(string name, Regex regex, string? twin, string alphabet, uint tokenId)
    {
        var pattern = Pattern.New(regex, tokenId);
        var anchored = twin is null ? pattern : Pattern.New(new Regex(twin, RegexOptions.None), tokenId);
        return new(name, pattern, anchored, regex, tokenId, alphabet);
    }

    private static Entry FromLiteral(string text, bool ignoreCase, string alphabet, uint tokenId)
    {
        var options = ignoreCase ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant : RegexOptions.None;
        var escaped = Regex.Escape(text);
        return new(
            $"literal {text}{(ignoreCase ? " ignore case" : string.Empty)}",
            Pattern.Literal(text, tokenId, ignoreCase),
            Pattern.New(new Regex(@"\G" + escaped, options), tokenId),
            new Regex(escaped, ReferenceOptions | options),
            tokenId,
            alphabet);
    }

    private static Entry[] BuildMatchPool()
    {
        (string Pattern, string Twin, string Alphabet)[] strings =
        [
            ("a", @"\Ga", "a"), ("b", @"\Gb", "b"), ("ab", @"\Gab", "ab"), ("ba", @"\Gba", "ab"),
            ("a+", @"\Ga+", "a"), ("b*", @"\Gb*", "b"), ("b*a", @"\Gb*a", "ab"), ("a|ab", @"\G(a|ab)", "ab"),
            ("ab|a", @"\G(ab|a)", "ab"), (@"\d+", @"\G\d+", "019"), ("-", @"\G-", "-"), ("=", @"\G=", "="),
            ("==|=", @"\G(==|=)", "="), ("=|==", @"\G(=|==)", "="), ("[ab]+", @"\G[ab]+", "ab"),
            (".", @"\G(?s:.)", string.Empty), ("a b", @"\Ga b", "a b"), (" +", @"\G +", " "), ("\n", @"\G\n", "\n"),
        ];
        var pool = new List<Entry>();
        foreach (var (pattern, twin, alphabet) in strings)
        {
            pool.Add(FromString(pattern, twin, alphabet, (uint)pool.Count));
        }

        pool.Add(FromRegex("CommonPatterns.IntegerLiteral", CommonPatterns.IntegerLiteral(), null, "-019", (uint)pool.Count));
        pool.Add(FromRegex("CommonPatterns.Identifier", CommonPatterns.Identifier(), null, "ab_1", (uint)pool.Count));
        pool.Add(FromRegex("unanchored a+", UnanchoredAs(), @"\Ga+", "a", (uint)pool.Count));
        pool.Add(FromRegex(@"unanchored \d", UnanchoredDigit(), @"\G\d", "1", (uint)pool.Count));
        pool.Add(FromLiteral("a", false, "a", (uint)pool.Count));
        pool.Add(FromLiteral("ab", false, "ab", (uint)pool.Count));
        pool.Add(FromLiteral("==", false, "=", (uint)pool.Count));
        pool.Add(FromLiteral("ab", true, "abAB", (uint)pool.Count));
        pool.Add(FromRegex("CommonPatterns.Whitespace", CommonPatterns.Whitespace(), null, " \t\n", (uint)pool.Count));
        pool.Add(FromRegex("CommonPatterns.NewLine", CommonPatterns.NewLine(), null, "\r\n", (uint)pool.Count));
        pool.Add(FromRegex("unanchored space", UnanchoredSpace(), @"\G ", " ", (uint)pool.Count));
        pool.Add(FromLiteral(" ", false, " ", (uint)pool.Count));
        return [.. pool];
    }

    // Noise: characters no pattern in the pool matches except ".", so inputs also reach the lexer's error path.
    private const string Noise = "#?";

    private static string Alphabet(Entry[] match) =>
        new([.. match.SelectMany(e => e.Alphabet).Concat(Noise).Distinct()]);

    // Input is drawn from the chosen vocabulary's own alphabet plus noise, so patterns collide on real tokens.
    private static readonly Gen<(Entry[] Match, string Input)> Case =
        from match in Gen.Shuffle(MatchPool, 1, 7)
        from input in Gen.String[Gen.Char[Alphabet(match)], 0, 24]
        select (match, input);

    private static int ReferenceMatch(Regex regex, string input, int offset)
    {
        var match = regex.Match(input, offset);
        return match.Success && match.Index == offset ? match.Length : 0;
    }

    private static List<(int Offset, int Length, uint TokenId)> ReferenceLex(Entry[] match, string input)
    {
        var tokens = new List<(int, int, uint)>();
        var offset = 0;
        while (true)
        {
            if (offset >= input.Length)
            {
                tokens.Add((offset, 0, Pattern.EndOfSource));
                return tokens;
            }

            var bestLength = 0;
            var bestId = 0U;
            foreach (var entry in match)
            {
                var length = ReferenceMatch(entry.Reference, input, offset);
                if (length > bestLength)
                {
                    bestLength = length;
                    bestId = entry.TokenId;
                }
            }

            if (bestLength == 0)
            {
                tokens.Add((offset, 1, Pattern.NoMatch));
                return tokens;
            }

            tokens.Add((offset, bestLength, bestId));
            offset += bestLength;
        }
    }

    private static List<(int Offset, int Length, uint TokenId)> Lex(Lexer lexer, string input)
    {
        var tokens = new List<(int, int, uint)>();
        var result = lexer.NextMatch(input);
        for (var step = 0; step <= input.Length + 1; ++step)
        {
            tokens.Add((result.Symbol.Offset, result.Symbol.Length, result.Symbol.TokenId));
            if (!result.Symbol.IsMatch)
            {
                // On a lex error or at end of source, the position does not move past the symbol's offset.
                Assert.Equal(result.Symbol.Offset, result.Source.Offset);
                return tokens;
            }

            result = lexer.NextMatch(result);
        }

        Assert.Fail($"lexer did not finish within {input.Length + 2} steps");
        return tokens;
    }

    [Fact]
    public void Lexer_MatchesReferenceLexer() =>
        Case.Sample(
            c =>
            {
                var lexer = new Lexer([.. c.Match.Select(e => e.Pattern)]);
                Assert.Equal(ReferenceLex(c.Match, c.Input), Lex(lexer, c.Input));
            },
            iter: 5_000,
            print: Describe);

    [Fact]
    public void Lexer_StringPatternsLexLikeAnchoredRegexes() =>
        Case.Sample(
            c =>
            {
                var fromStrings = new Lexer([.. c.Match.Select(e => e.Pattern)]);
                var fromRegexes = new Lexer([.. c.Match.Select(e => e.Anchored)]);
                Assert.Equal(Lex(fromStrings, c.Input), Lex(fromRegexes, c.Input));
            },
            iter: 5_000,
            print: Describe);

    private static string Describe((Entry[] Match, string Input) c) =>
        $"match [{string.Join(", ", c.Match.Select(e => e.Name))}] input \"{Escape(c.Input)}\"";

    private static string Escape(string input) => input
        .Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\t", "\\t", StringComparison.Ordinal);

    private static int CountTokens(Lexer lexer, string input)
    {
        var count = 0;
        var result = lexer.NextMatch(input);
        while (result.Symbol.IsMatch)
        {
            ++count;
            result = lexer.NextMatch(result);
        }

        return count;
    }

    // Lexi's lex path is zero-allocation. The first pass warms up the regex runners; the second must not allocate.
    [Fact]
    public void Lexer_LexesWithoutAllocating() =>
        Case.Sample(
            c =>
            {
                var lexer = new Lexer([.. c.Match.Select(e => e.Pattern)]);
                var warmup = CountTokens(lexer, c.Input);

                // A GC inside the window moves the thread's allocation count without any allocation, so the window forbids one.
                Assert.True(GC.TryStartNoGCRegion(1 << 20));
                var before = GC.GetAllocatedBytesForCurrentThread();
                var count = CountTokens(lexer, c.Input);
                var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                GC.EndNoGCRegion();

                Assert.Equal(warmup, count);
                Assert.Equal(0, allocated);
            },
            iter: 2_000,
            threads: 1,
            print: Describe);
}
