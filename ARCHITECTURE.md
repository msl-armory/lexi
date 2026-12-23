# Architecture

Lexi is one .NET library with no package dependencies at run time. You declare a vocabulary of patterns, build a lexer from it, and read the source one symbol at a time. The [README](README.md) introduces it, and the [wiki](https://github.com/msl-armory/lexi/wiki) is the full documentation.

## Parts

- **`VocabularyBuilder`**: collects patterns in order, then builds a `Lexer` or a `DfaLexer`.
- **`Pattern`**: a regex or a literal, and the token id it produces. Token ids from `Pattern.NoMatch` up are reserved.
- **`ILexer`**: the interface both lexers implement. `NextMatch` takes a position in the source and returns the next match.
- **`Lexer`**: tries every pattern at the current offset and keeps the longest match.
- **`DfaLexer`**: runs one state machine compiled from every pattern.
- **`Source`, `Symbol` and `MatchResult`**: the text with an offset, the token found there, and the pair of them that `NextMatch` returns.
- **`CommonPatterns`**: ready-made regexes for identifiers, numbers, strings and whitespace.

## How `DfaLexer` is built

The types in `Automata/` are internal, and turn a vocabulary into a transition table:

1. `RegexParser` parses each pattern into a tree of `RegexNode`. It rejects syntax an automaton can't express, such as lookaround, with `NotSupportedException`.
2. `Nfa` compiles the trees into one nondeterministic automaton.
3. `Dfa` groups characters that every pattern treats alike into classes, converts the automaton to a deterministic one, and minimizes it.

Conversion stops with `NotSupportedException` at 65,536 states, because some patterns need exponentially many.

## Tests, samples and benchmarks

- `tests/Lexi.Tests` holds unit tests, architecture tests, and fuzz tests that run briefly on each pull request and for longer every week.
- `samples/` holds two recursive descent parsers built on Lexi, Math and Predicate, each with its own tests.
- `bench/` holds the benchmarks. CI builds them but doesn't run them.

## Design decisions

- **The longest match wins, and a tie goes to the pattern registered first.** Both lexers follow the rule. Within a single pattern, `Lexer` takes what the .NET regex engine matches, while `DfaLexer` takes the longest match.
- **No allocation per token.** `Source` and `MatchResult` are ref structs, and `Symbol` is a readonly record struct.
- **Lexers hold no position.** The position travels in the `MatchResult`, so the caller drives the loop.
- **Every match is returned.** Whitespace and comments come back as symbols, and the caller decides what to skip.
- **An error doesn't advance.** The symbol covers the offending character and the source stays on it, so recovery is the caller's choice.
