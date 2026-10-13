
using Microsoft.Extensions.Logging;

using YamlDotNet.Core;
using YamlDotNet.Core.Tokens;

namespace NebulousPsychology.DnD.DiceExpression.Parsing;
/// <summary>
/// Scans and tokenizes a dice expression's text source. <see cref="YamlDotNet.Core.Scanner"/>
/// </summary>
/// <param name="input"></param>
/// <param name="logger"></param>
public class DiceExpressionScanner(TextReader input, ILogger<DiceExpressionScanner> logger) : IScanner
{
    private readonly Queue<Token> _tokens = [];
    private readonly Cursor _cursor = new();
    private readonly CharAnalyzer _analyzer = new(new LookAheadBuffer(input, 1024));

    /// <summary> The current position of the scanner in the input stream. </summary>
    public Mark CurrentPosition => _cursor.Mark();

    /// <summary>
    /// The current token that the scanner is pointing to. This will be null if no token is available.
    /// </summary>
    public Token? Current { get; private set; } = null;

    /// <summary>
    /// Consumes the current token, if any, and prepares the scanner for the next token.
    /// </summary>
    public void ConsumeCurrent()
    {
        // ++tokensParsed;
        // tokenAvailable = false;
        // previous = Current;
        Current = null;
    }

    /// <summary>
    /// Moves the scanner to the next token, consuming the current one if it exists.
    /// </summary>
    /// <returns></returns>
    public bool MoveNext()
    {
        if (Current is not null) ConsumeCurrent();
        return MoveNextWithoutConsuming();
    }

    /// <summary>
    /// Moves the scanner to the next token without consuming the current one.
    /// </summary>
    /// <returns>True if the scanner successfully moved to the next token, false if there are no more tokens.</returns>
    public bool MoveNextWithoutConsuming()
    {
        // if (!tokenAvailable && !streamEndProduced)
        if (!tokenAvailable && !_analyzer.EndOfInput)
        {
            FetchMoreTokens();
        }
        if (_tokens.Count > 0)
        {
            Current = _tokens.Dequeue();
            tokenAvailable = false;
            return true;
        }
        else
        {
            Current = null;
            return false;
        }
    }
    [Obsolete("unused")]
    private T ScanTValue<T>(in Mark start) where T : Token
            => throw new NotImplementedException();

    private void FetchMoreTokens()
    {
        // While we need more tokens to fetch, do it.
        while (true)
        {
            var needsMoreTokens = false;

            if (_tokens.Count == 0)
            {
                // Queue is empty.
                needsMoreTokens = true;
            }
            else { needsMoreTokens = false; }

            // We are finished.
            if (needsMoreTokens is not true)
            {
                break;
            }

            // Fetch the next token.
            //~~ FetchNextToken();
            var token = ScanToken();
            if (token is not null) _tokens.Enqueue(token);
        }
        tokenAvailable = true;
    }
    bool tokenAvailable = false;

    /// <summary>
    ///  comparable to Fetchmoretokens?
    /// </summary>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    private Token? ScanToken()
    {
        SkipWhitespace();
        if (_analyzer.EndOfInput) return null;

        var start = _cursor.Mark();

        Token? ans = ScanOp(start) ?? ScanParen(start) ?? ScanInteger();
        return ans ?? throw new UnexpectedCharacterException(_analyzer.Peek(0), start);

        Token? ScanParen(in Mark start)
        {
            if (_analyzer.Check("()", out char p))
            {
                Skip();
            }
            return p switch
            {
                '(' => new OpenParenToken(start, _cursor.Mark()),
                ')' => new CloseParenToken(start, _cursor.Mark()),
                _ => null
            };
        }
        Token? ScanOp(in Mark start)
        {
            if (_analyzer.Check("+-*/Dd^", out char op) is false) return null;

            Skip();
            var end = _cursor.Mark();
            return op switch
            {
#if INCLUDE_EXPONENT
                // '^' => new ExponentToken(start, m),
#endif
                'D' or 'd' => new RollToken(start, end),
                '*' => new MultiplyToken(start, end),
                '/' => new DivideToken(start, end),
                '+' => new AddToken(start, end),
                '-' => new SubtractToken(start, end),
                _ => throw new UnsupportedOperatorException(op, start)
            };
        }
    }
    /// <summary> Thrown when an unsupported operator is encountered during scanning. </summary>
    public class UnsupportedOperatorException(char value, Mark position) : InvalidOperationException($"Unexpected operator '{value}' at position {position}.");
    /// <summary> Thrown when an unexpected character is encountered during scanning. </summary>
    public class UnexpectedCharacterException(char value, Mark position) : InvalidOperationException($"Unexpected character '{value}' at position {position}.");

    /// <summary> advance buffer and cursor by one character </summary>
    private void Skip()
    {
        _cursor.Skip();
        _analyzer.Buffer.Cache(1);
        _analyzer.Buffer.Skip(1);
    }

    private void SkipWhitespace()
    {
        while (!_analyzer.EndOfInput && _analyzer.IsWhite()) Skip();
    }
    private char ReadCurrentCharacter()
    {
        var currentCharacter = _analyzer.Peek(0);
        Skip();
        return currentCharacter;
    }
    private Token? ScanInteger()
    {
        var start = _cursor.Mark();
        if (_analyzer.EndOfInput || !_analyzer.IsDigit()) return null;

        try
        {
            int value = 0;
            while (!_analyzer.EndOfInput && _analyzer.IsDigit())
            {
                value = value * 10 + _analyzer.AsDigit();
                Skip();
            }
            return new IntToken(value, start, _cursor.Mark());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error scanning integer at position {Position}", start);
            return null;
        }
    }
}

/// <summary>
/// Base class of operator tokens, including: +, -, *, /, D
/// Where Does 'D' fit in PEMDAS? a: after E
/// </summary>
/// <param name="value"></param>
/// <param name="start"></param>
/// <param name="end"></param>
class OpToken(string value, Mark start, Mark end)
: Token(start, end)
{
    public OpToken(string value) : this(value, Mark.Empty, Mark.Empty) { }

    public string Value { get; } = value ?? throw new ArgumentNullException(nameof(value));
    public override string ToString() => $"op{Value}@{Start.Index}-{End.Index}";
}
#if INCLUDE_EXPONENT
sealed class ExponentToken(Mark start, Mark end) : OpToken("^", start, end) { }
#endif
sealed class RollToken(Mark start, Mark end) : OpToken("D", start, end) { }
sealed class MultiplyToken(Mark start, Mark end) : OpToken("*", start, end) { }
sealed class DivideToken(Mark start, Mark end) : OpToken("/", start, end) { }
sealed class AddToken(Mark start, Mark end) : OpToken("+", start, end) { }
sealed class SubtractToken(Mark start, Mark end) : OpToken("-", start, end) { }

/// <summary>
/// looks to YamlDotNet.Core.Tokens.Scalar
/// </summary>
sealed class IntToken(int value, Mark start, Mark end)
 : Token(start, end)
{
    public IntToken(string value) : this(value, Mark.Empty, Mark.Empty) { }
    public IntToken(string value, Mark start, Mark end) : this(int.Parse(value), start, end) { }
    public int Value { get; } = value;
    public override string ToString() => $"int{Value}@{Start.Index}-{End.Index}";
}
sealed class OpenParenToken(Mark start, Mark end) : Token(start, end);
sealed class CloseParenToken(Mark start, Mark end) : Token(start, end);