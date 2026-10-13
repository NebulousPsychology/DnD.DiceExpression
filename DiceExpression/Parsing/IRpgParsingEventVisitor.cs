using Microsoft.Extensions.Logging;

namespace NebulousPsychology.DnD.DiceExpression.Parsing;

/// <summary>
/// Event visitor for rpg arithmetic evaluation (integers, the P(E?)MDAS operators, and the dice roll operator).
/// </summary>
public interface IRpgParsingEventVisitor
: IRpgParsingEventVisitor<RpgNumberEvent>,
IRpgParsingEventVisitor<RpgParenStartEvent>, IRpgParsingEventVisitor<RpgParenEndEvent>,
#if INCLUDE_EXPONENT
IRpgParsingEventVisitor<RpgExponentEvent>,
#endif
IRpgParsingEventVisitor<RpgDiceEvent>,
IRpgParsingEventVisitor<RpgMultiplyEvent>, IRpgParsingEventVisitor<RpgDivideEvent>,
IRpgParsingEventVisitor<RpgAddEvent>, IRpgParsingEventVisitor<RpgSubtractEvent>
{ }

/// <summary>
/// Base visitor interface for RPG parsing events.
/// </summary>
/// <typeparam name="T">Type of parsing event this visitor handles.</typeparam>
public interface IRpgParsingEventVisitor<T> where T : ParsingEventBase
{
    /// <summary>
    /// Perform an action appropriate for <typeparamref name="T"/> events.
    /// </summary>
    /// <param name="e">Parsing event</param>
    void Visit(T e);
}

/// <summary>
/// Visitor for evaluating RPG dice expressions. Assembles a report of individual dice rolls and computes the final result.
/// </summary>
/// <param name="randintCallback">the UPPER-EXCLUSIVE function for fetching a random integer. <see cref="Random.Next(int, int)"/> (ge minval, lt maxval) </param>
/// <param name="logger"></param>
public class DiceEvaluationVisitor(Func<int, int, int> randintCallback, ILogger<DiceEvaluationVisitor> logger)
 : IRpgParsingEventVisitor
{
    #region  InvalidParseOperationException types
    /// <summary>
    /// Base class of invalid operations while evaluating dice expressions.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="innerException"></param>
    public class InvalidEvaluateOperationException(string message, Exception? innerException = null) : InvalidOperationException(message, innerException);

    /// <summary>
    /// when the eval stack should not have been empty
    /// </summary>
    /// <param name="opname">name of operand being evaluated</param>
    /// <param name="count">number of values currently on the evaluation stack</param>
    public class EvalStackEmptyException(string opname, int count) : InvalidEvaluateOperationException($"Expected value for '{opname}', but only {count} present");

    /// <summary>
    /// when the evaluation did not end with a single value
    /// </summary>
    /// <param name="evalstacksize"></param>
    public class MultipleParseResultException(int evalstacksize) : InvalidEvaluateOperationException($"Evaluation did not end with a single value. Actual count: {evalstacksize}.");

    /// <summary>
    /// both sides of a dice expression must represent nonzero positive integers
    /// </summary>
    public class MalformedDiceException(string message = "Malformed dice expression.", Exception? innerException = null) : InvalidEvaluateOperationException(message, innerException)
    {
        /// <summary>
        /// Enforces that the count and sides of a dice are valid (positive integers).
        /// </summary>
        /// <param name="count"></param>
        /// <param name="sides"></param>
        public static void ThrowIfInvalid(int count, int sides)
        {
            var c = new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");
            var s = new ArgumentOutOfRangeException(nameof(sides), sides, "Sides must be positive.");
            // TODO: should count=0 be legal no-op? currently it is invalid.
            var ex = (count, sides) switch
            {
                ( <= 0, <= 0) => new MalformedDiceException(innerException: new AggregateException(c, s)),
                ( <= 0, > 0) => new MalformedDiceException(innerException: c),
                ( > 0, <= 0) => new MalformedDiceException(innerException: s),
                _ => null // is valid
            };
            if (ex is not null) throw ex;
        }
    }
    #endregion

    /// <summary>
    /// Encode the structure of a single die roll, as a receipt.
    /// </summary>
    /// <param name="Value">the result value</param>
    /// <param name="Sides">the number of sides on the die</param>
    /// <param name="Expression">the dice operation as a string</param>
    /// <param name="Start">the start position of the dice operation in the source expression</param>
    /// <param name="End">the end position of the dice operation in the source expression</param>
    public record struct DieRollResult(int Value, int Sides, string Expression, YamlDotNet.Core.Mark Start, YamlDotNet.Core.Mark End);
    private readonly Stack<int> _values = new();
    private readonly List<DieRollResult> diceReport = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DiceEvaluationVisitor"/> class with the specified logger, using <see cref="Random.Shared"/> .
    /// </summary>
    /// <param name="logger"></param>
    public DiceEvaluationVisitor(ILogger<DiceEvaluationVisitor> logger) : this(Random.Shared.Next, logger) { }

    /// <summary> fetch a random integer in the manner of a dice: [1..sides] inclusive. </summary> 
    /// <param name="sides">The number of sides on the dice.</param>
    /// <returns>A random integer between 1 and the number of sides, inclusive.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="sides"/> is less than 1.</exception>
    protected int RollD(int sides)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 1, nameof(sides));
        return randintCallback(1, sides + 1);
    }

    /// <exception cref="MultipleParseResultException">DiceExpressionParser has not been used to produce exactly one value on the evaluation stack.</exception>
    public int GetResult(out IReadOnlyList<DieRollResult> rolls)
    {
        var result = GetResult();
        rolls = diceReport.AsReadOnly();
        return result;
    }

    /// <exception cref="MultipleParseResultException">DiceExpressionParser has not been used to produce exactly one value on the evaluation stack.</exception>
    public int GetResult()
    {
        return _values is { Count: 1 } ? _values.Peek()
            : throw new MultipleParseResultException(_values.Count);
    }

    #region IRpgParsingEventVisitor implementation


    /// <summary> Visits a number event and pushes its value onto the evaluation stack.  </summary>
    public void Visit(RpgNumberEvent e)
    {
        _values.Push(e.Value);
    }

    /// <summary> Start parenthesis </summary>
    public void Visit(RpgParenStartEvent e)
    {
        if (logger.IsEnabled(LogLevel.Trace))
            logger.LogTrace("Observed parenthesis start event at {Index}.", e.Start.Index);
    }

    /// <summary> End parenthesis </summary>
    public void Visit(RpgParenEndEvent e)
    {
        if (logger.IsEnabled(LogLevel.Trace))
            logger.LogTrace("Observed parenthesis end event at {Index}.", e.Start.Index);
    }

#if INCLUDE_EXPONENT
    /// <summary> Use the stack's next two operands to exponentiate </summary>
    public void Visit(RpgExponentEvent e)
    {
        throw new NotSupportedException("Exponent operator is not implemented.");
    }
#endif

    /// <summary> Use the stack's next two operands to roll "NdM" dice </summary>
    public void Visit(RpgDiceEvent e)
    {
        var rhs_sides = Pop("dice sides");
        var lhs_count = Pop("dice count");

        MalformedDiceException.ThrowIfInvalid(lhs_count, rhs_sides);
#if SINGLE_BULK_ROLL
        var total =  randintCallback(lhs_count, (lhs_count*rhs_sides) + 1);
#else
        // Roll each die individually in order to produce an auditable record.
        var total = 0;
        for (var i = 0; i < lhs_count; i++)
        {
            var roll = RollD(rhs_sides);
            diceReport.Add(new DieRollResult(roll, rhs_sides, $"{lhs_count}d{rhs_sides}", e.Start, e.End));
            total += roll;
        }
#endif
        _values.Push(total);
    }

    /// <summary> Use the stack's next two operands to multiply </summary>
    public void Visit(RpgMultiplyEvent e)
    {
        var rhs = Pop("right multiply operand");
        var lhs = Pop("left multiply operand");
        _values.Push(lhs * rhs);
    }

    /// <summary> Use the stack's next two operands to divide </summary>
    public void Visit(RpgDivideEvent e)
    {
        var rhs = Pop("right divide operand");
        var lhs = Pop("left divide operand");
        _values.Push(lhs / rhs);
    }

    /// <summary> Use the stack's next two operands to add </summary>
    public void Visit(RpgAddEvent e)
    {
        var rhs = Pop("right add operand");
        var lhs = Pop("left add operand");
        _values.Push(lhs + rhs);
    }

    /// <summary> Use the stack's next two operands to subtract </summary>
    public void Visit(RpgSubtractEvent e)
    {
        var rhs = Pop("right subtract operand");
        var lhs = Pop("left subtract operand");
        _values.Push(lhs - rhs);
    }
    #endregion

    /// <param name="operandName">what the value will be used to represent</param>
    /// <returns>The value popped from the evaluation stack.</returns>
    /// <exception cref="EvalStackEmptyException">Thrown if the evaluation stack is empty when attempting to pop a value.</exception>
    private int Pop(string operandName)
    {
        return _values is { Count: > 0 } ? _values.Pop()
            : throw new EvalStackEmptyException(operandName, _values.Count);
    }
}

/// <summary> A visitor that logs debug messages for RPG parsing events. </summary>
public class DiceDebugVisitor(ILogger<DiceDebugVisitor> logger)
 : IRpgParsingEventVisitor
{
    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgNumberEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}: {Value}", e.Type, e.Start.Index, e.Value);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgParenStartEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgParenEndEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

#if INCLUDE_EXPONENT
    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgExponentEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }
#endif

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgDiceEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgMultiplyEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgDivideEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgAddEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }

    /// <summary> Logs a debug message for the event. </summary>
    public void Visit(RpgSubtractEvent e)
    {
        logger.LogDebug("Event {Type} at {Index}", e.Type, e.Start.Index);
    }
}