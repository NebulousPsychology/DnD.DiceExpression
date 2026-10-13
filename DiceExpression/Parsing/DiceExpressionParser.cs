
using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using YamlDotNet.Core;
using YamlDotNet.Core.Tokens;


namespace NebulousPsychology.DnD.DiceExpression.Parsing;

/// <summary>
/// <see cref="YamlDotNet.Core.Parser"/>
/// </summary>
public class DiceExpressionParser(
    YamlDotNet.Core.IScanner scanner,
    ILogger<DiceExpressionParser> logger)
: IRpgParser
{
    #region  InvalidParseOperationException types
    /// <summary>
    /// Base class of invalid operations while parsing of dice expressions.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="innerException"></param>
    public class InvalidParseOperationException(string message, Exception? innerException = null)
        : InvalidOperationException(message, innerException);

    /// <summary> Represents an invalid primary expression encountered during parsing. </summary>
    public class InvalidPrimaryExpressionException(Token? token)
        : InvalidParseOperationException($"Expected a number, parenthesized expression, or dice roll, but found '{token}'.");

    /// <summary> Represents an un-closed parenthesis during parsing. </summary>
    public class MissingClosingParenthesisException()
        : InvalidParseOperationException("Missing closing parenthesis.");

    /// <summary> Represents an unexpected token encountered during parsing. </summary>
    public class UnexpectedTokenException(Token? token, int index)
        : InvalidParseOperationException($"Unexpected token '{token}' at position {index}.");

    /// <summary> Represents an empty or whitespace expression encountered during parsing. </summary>
    public class EmptyExpressionException()
        : InvalidParseOperationException("Expression is empty.")
    {
        /// <summary> Throws an <see cref="EmptyExpressionException"/> if the provided list of tokens is empty. </summary>
        /// <exception cref="EmptyExpressionException"></exception>
        public static void ThrowIfEmpty(IReadOnlyList<Token> tokens)
        {
            if (tokens.Count == 0) throw new EmptyExpressionException();
        }
    }
    #endregion


    /// <summary>
    /// Initializes a new instance of the <see cref="Parser"/> class.
    /// </summary>
    /// <param name="input">The input where the YAML stream is to be read.</param>
    /// <param name="provider">The logger factory to create loggers for the parser and scanner. If null, a default null logger factory is used.</param>
    public DiceExpressionParser(TextReader input, ILoggerFactory? provider = null) : this(
        new DiceExpressionScanner(
            input,
            (provider ?? NullLoggerFactory.Instance).CreateLogger<DiceExpressionScanner>()),
        (provider ?? NullLoggerFactory.Instance).CreateLogger<DiceExpressionParser>()
        )
    { }

    #region IRpgParser implementation

    /// <summary> The Current parsing event. </summary>
    public ParsingEventBase? Current { get; private set; }

    /// <summary> Advances the parser to the next event. </summary>
    /// <returns>True if there is a next event; otherwise, false.</returns>
    public bool MoveNext()
    {
        logger.LogDebug("MoveNext called. Current event: {Current}", Current);

        EnsureParsed();
        if (_events.Count == 0)
        {
            Current = null;
            return false;
        }

        Current = _events.Dequeue();
        return true;
    }
    #endregion

    /// <summary>
    /// Processes the parsed events using the provided visitor. 
    /// </summary>
    /// <param name="visitor"></param>
    /// <returns></returns>
    /// <exception cref="InvalidParseOperationException">Thrown if the parsing encounters an invalid operation.</exception>
    public TVisitor Process<TVisitor>(TVisitor visitor) where TVisitor : IRpgParsingEventVisitor
    {
        // reset()
        while (MoveNext())
        {
            Current?.Accept(visitor);
        }
        return visitor;
    }

    private readonly Queue<ParsingEventBase> _events = new();
    private readonly List<Token> _tokens = [];
    private int _tokenIndex = 0;
    private bool _parsed = false;

    /// <summary>
    /// Ensures that the expression has been fully parsed. 
    /// If not, it processes the tokens to build the event queue.
    /// </summary>
    /// <exception cref="InvalidOperationException"></exception>
    private void EnsureParsed()
    {
        if (_parsed)
        {
            return;
        }

        // fill the token list by scanning the input
        while (scanner.MoveNext())
        {
            if (scanner.Current is not null)
            {
                _tokens.Add(scanner.Current);
            }
        }

        EmptyExpressionException.ThrowIfEmpty(_tokens);

        // fill the eventqueue by parsing the token list
        ParseAdditive();

        if (!AtEnd)
        {
            throw new UnexpectedTokenException(Peek(), _tokenIndex);
        }

        _parsed = true;
    }


    /// <summary>
    /// Fill the event queue by parsing additive expressions, 
    /// which consist of multiplicative expressions separated by '+' or '-' operators.
    /// </summary>
    private void ParseAdditive()
    {
        // Parse the left-hand side of the expression first (e.g., '3d6' in '3d6 + 4')
        ParseMultiplicative();

        // Then look for additive operators and parse the right-hand side accordingly (e.g., '+ 4' in '3d6 + 4')
        while (true)
        {
            if (TryMatch(out AddToken? addToken))
            {
                ParseMultiplicative();
                _events.Enqueue(new RpgAddEvent(addToken.Start, addToken.End));
                continue;
            }

            if (TryMatch(out SubtractToken? subtractToken))
            {
                ParseMultiplicative();
                _events.Enqueue(new RpgSubtractEvent(subtractToken.Start, subtractToken.End));
                continue;
            }

            break;
        }
    }

    /// <summary>
    /// Fill the event queue by parsing multiplicative expressions,
    /// which consist of unary expressions separated by '*' or '/' operators.
    /// </summary>
    private void ParseMultiplicative()
    {
        ParseUnary();

        while (true)
        {
            // Dice first because '3d6' should be parsed as a single unit before looking for multiplication or division operators.
            if (TryMatch(out RollToken? rollToken))
            {
                ParseUnary();
                _events.Enqueue(new RpgDiceEvent(rollToken.Start, rollToken.End));
                continue;
            }

            if (TryMatch(out MultiplyToken? multiplyToken))
            {
                ParseUnary();
                _events.Enqueue(new RpgMultiplyEvent(multiplyToken.Start, multiplyToken.End));
                continue;
            }

            if (TryMatch(out DivideToken? divideToken))
            {
                ParseUnary();
                _events.Enqueue(new RpgDivideEvent(divideToken.Start, divideToken.End));
                continue;
            }

            // Handle implicit multiplication. E.g.:
            //    `3(2d6)` should be treated as '3*(2d6)'
            //    `(2d6)4` should be treated as '(2d6)*4'
            //    `3 4` as '3*4' //? this is inappropriate, and should be impossible after whitespace is skipped
            if (IsImplicitMultiplyStart())
            {
                //? var mark = Peek()?.Start ?? Mark.Empty;
                var mark = Peek()!.Start;
                ParseUnary();
                _events.Enqueue(new RpgMultiplyEvent(mark, mark));
                continue;
            }

            break;
        }
    }

    /// <summary>
    /// Handles unary operators and dice rolls. For example, it allows for expressions like '-3d6' or '+5'.
    /// </summary>
    private void ParseUnary()
    {
        // Handle unary plus (e.g., '+5') and unary minus (e.g., '-3d6')
        if (TryMatch<AddToken>(out _))
        {
            ParseUnary();
            return;
        }

        // Handle unary minus (e.g., '-3d6')
        if (TryMatch(out SubtractToken? subtractToken))
        {
            _events.Enqueue(new RpgNumberEvent(0, subtractToken.Start, subtractToken.End));
            ParseNegatedDiceTerm();
            _events.Enqueue(new RpgSubtractEvent(subtractToken.Start, subtractToken.End));
            return;
        }

        // Handle implicit 1dN (e.g., 'd6' is treated as '1d6')
        if (TryMatch(out RollToken? rollToken))
        {
            _events.Enqueue(new RpgNumberEvent(1, rollToken.Start, rollToken.End));
            ParseUnary(); // Parse the rest of the dice expression (e.g., 'd6')
            _events.Enqueue(new RpgDiceEvent(rollToken.Start, rollToken.End));
            return;
        }

        // If no unary operator is found, parse the primary expression (number, parenthesis, etc.)
        ParsePrimary();
    }

    /// <summary>
    /// Parses the complete term following unary minus, including any dice operators, so negation applies to the roll result.
    /// A leading roll operator is treated as an implicit count of one (for example, <c>-d6</c> means <c>-(1d6)</c>).
    /// </summary>
    private void ParseNegatedDiceTerm()
    {
        if (Peek() is AddToken or SubtractToken)
        {
            ParseUnary();
        }
        else if (TryMatch(out RollToken? rollToken))
        {
            _events.Enqueue(new RpgNumberEvent(1, rollToken.Start, rollToken.End));
            ParseUnary();
            _events.Enqueue(new RpgDiceEvent(rollToken.Start, rollToken.End));
        }
        else
        {
            ParsePrimary();
        }

        while (TryMatch(out RollToken? suffixRollToken))
        {
            ParseUnary();
            _events.Enqueue(new RpgDiceEvent(suffixRollToken.Start, suffixRollToken.End));
        }
    }

    /// <summary>
    /// Parses primary expressions, which can be numbers, parenthesized expressions, or dice rolls.
    /// For example, it can handle '3', '(2d6 + 4)', or 'd8'.
    /// </summary>
    /// <exception cref="InvalidPrimaryExpressionException"></exception>
    /// <exception cref="MissingClosingParenthesisException"></exception>
    private void ParsePrimary()
    {
        if (TryMatch(out IntToken? numberToken))
        {
            _events.Enqueue(new RpgNumberEvent(numberToken.Value, numberToken.Start, numberToken.End));
            return;
        }

        if (TryMatch(out OpenParenToken? _))
        {
            ParseAdditive();
            if (!TryMatch(out CloseParenToken? _))
            {
                throw new MissingClosingParenthesisException();
            }
            return;
        }

        throw new InvalidPrimaryExpressionException(Peek());
    }

    /// <summary>
    /// Determines if the next token indicates the start of an implicit multiplication (e.g., a number followed by an open parenthesis or another number).
    /// </summary>
    /// <returns>True if the next token indicates the start of an implicit multiplication; otherwise, false.</returns>
    private bool IsImplicitMultiplyStart()
    {
        var token = Peek();
        return token is OpenParenToken or IntToken;
    }

    private bool AtEnd => _tokenIndex >= _tokens.Count;

    private Token? Peek(int offset = 0)
    {
        var index = _tokenIndex + offset;
        return index >= 0 && index < _tokens.Count ? _tokens[index] : null;
    }

    private bool TryMatch<TToken>([NotNullWhen(true)] out TToken? token) where TToken : Token
    {
        (token, _tokenIndex) = Peek() switch
        {
            TToken matched => (matched, _tokenIndex + 1),
            _ => (null!, _tokenIndex),
        };
        return token is not null;
    }
}

/// <summary>
/// Represents a parser for RPG dice expressions, providing a stream of parsing events.
/// </summary>
public interface IRpgParser
{
    /// <summary> Gets the current parsing event. </summary>
    ParsingEventBase? Current { get; }

    /// <summary> Advances the parser to the next event. </summary>
    /// <returns>True if there is a next event; otherwise, false.</returns>
    bool MoveNext();
}
