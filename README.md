[![.NET Tests](https://github.com/msl-armory/lexi/actions/workflows/dotnet.tests.yml/badge.svg)](https://github.com/msl-armory/lexi/actions/workflows/dotnet.tests.yml)
[![.NET Publish](https://github.com/msl-armory/lexi/actions/workflows/dotnet.publish.yml/badge.svg?event=release)](https://github.com/msl-armory/lexi/actions/workflows/dotnet.publish.yml)
[![NuGet](https://img.shields.io/nuget/v/MSL.Lexi?logo=nuget)](https://www.nuget.org/packages/MSL.Lexi/)
[![.NET](https://img.shields.io/badge/.NET-10.0-blue)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/)

![MSL Armory](https://raw.githubusercontent.com/msl-armory/lexi/main/images/msl.armory.small.png "MSL Armory")

# Lexi

*Another weapon from the MSL Armory*

Lexi is a zero-allocation lexer for .NET. You declare a vocabulary of regex and literal patterns, each mapped to a token id. The lexer reads the source one token at a time. The longest match wins, and a tie goes to the pattern registered first.

The [wiki](https://github.com/msl-armory/lexi/wiki) is the full documentation: a getting-started tutorial, reference pages, two sample parsers, and upgrade guides.

## Install

```bash
dotnet add package MSL.Lexi
```

Lexi targets .NET 10.

## Hello, World

```csharp
using Lexi;

const uint Space = 0;

var lexer = VocabularyBuilder
    .Create()
    .Regex(CommonPatterns.Identifier(), 1)
    .Regex(CommonPatterns.IntegerLiteral(), 2)
    .Literal("=", 3)
    .Regex(CommonPatterns.Whitespace(), Space)
    .Build();

var match = lexer.NextMatch("answer = 42");
while (match.Symbol.IsMatch)
{
    if (match.Symbol.TokenId != Space)
    {
        Console.WriteLine($"{match.Symbol.TokenId}: {match.Source.ReadSymbol(in match.Symbol)}");
    }

    match = lexer.NextMatch(match);
}
// 1: answer
// 3: =
// 2: 42
```

Each `NextMatch` returns a `MatchResult`: the `Symbol` read and the `Source` to continue from. The loop ends at end of source, or at a character no pattern matches. The lexer returns every match, whitespace and comments included; the caller decides which tokens to skip.

For a diagnostic, `var (line, column) = match.Source.GetLineColumn(match.Symbol.Offset);` converts the symbol's zero-based offset to a one-based line and column. CR, LF and CRLF each count as one line break. Columns count UTF-16 code units, just like offsets.

## State machine lexer

`BuildDfa()` compiles every pattern into one state machine and returns a `DfaLexer`. The time to read a token depends on the token's length, not on how many patterns the vocabulary holds. `Lexer` and `DfaLexer` both implement `ILexer`.

```csharp
const uint Space = 0;

ILexer lexer = VocabularyBuilder.Create()
    .Regex(@"[a-zA-Z_]\w*", 1)
    .Regex(@"-?\d+", 2)
    .Literal("=", 3)
    .Regex(@"\s+", Space)
    .BuildDfa();
```

`DfaLexer` accepts literals and regex strings that use regular syntax: characters, escapes, character classes, `.`, `|`, groups and greedy quantifiers. Anchors, lookaround, backreferences, lazy quantifiers and `Regex` objects, including `CommonPatterns`, throw `NotSupportedException`. Within one pattern the longest match wins, so `a|ab` reads `ab` as one token. Ignoring case follows invariant ordinal rules, not the current culture.

## Where to go next

- **New to Lexi?** Start with [Getting started](https://github.com/msl-armory/lexi/wiki/Getting-Started).
- **Building a vocabulary?** See [Vocabulary](https://github.com/msl-armory/lexi/wiki/Vocabulary) for patterns, whitespace and comments, building a lexer, anchoring, options and match timeouts.
- **Reading tokens?** See [Lexing](https://github.com/msl-armory/lexi/wiki/Lexing) for symbols, end of source and lex errors.
- **Want a full parser?** Walk through the [Math](https://github.com/msl-armory/lexi/wiki/Sample-Math) and [Predicate](https://github.com/msl-armory/lexi/wiki/Sample-Predicate) samples.
- **How fast?** See [Benchmarks](https://github.com/msl-armory/lexi/wiki/Benchmarks) for both lexers and Superpower on a SQL vocabulary.
- **Upgrading?** See [Upgrading](https://github.com/msl-armory/lexi/wiki/Upgrading) for v2 to v3, v3 to v4, and v4 to v5.

## Contributing

[CONTRIBUTING](https://github.com/msl-armory/lexi/blob/main/CONTRIBUTING.md) says how to build and test Lexi, and what a pull request needs. Report a vulnerability privately, as [SECURITY](https://github.com/msl-armory/lexi/blob/main/SECURITY.md) describes.

[ARCHITECTURE](https://github.com/msl-armory/lexi/blob/main/ARCHITECTURE.md) explains how the parts fit together. [GOVERNANCE](https://github.com/msl-armory/lexi/blob/main/GOVERNANCE.md) says how decisions are made, and [ACCESSIBILITY](https://github.com/msl-armory/lexi/blob/main/ACCESSIBILITY.md) says how to report a barrier. Everyone who takes part follows the [code of conduct](https://github.com/msl-armory/lexi/blob/main/CODE_OF_CONDUCT.md).

---
[Repository](https://github.com/msl-armory/lexi) · [NuGet](https://www.nuget.org/packages/MSL.Lexi/) · [MIT License](https://github.com/msl-armory/lexi/blob/main/LICENSE) · [Report an issue](https://github.com/msl-armory/lexi/issues)
