using Microsoft.Extensions.Logging;

namespace NebulousPsychology.DnD.DiceExpression;

/// <summary>
/// Factory class for creating instances of <see cref="DiceExpression"/>.
/// </summary>
/// <param name="loggerFactory">The logger factory used to create loggers for the dice expression instances.</param>
public class DiceExpressionFactory(ILoggerFactory loggerFactory)
{
    /// <summary>
    /// Creates a new instance of <see cref="DiceExpression"/> with the specified expression.
    /// </summary>
    /// <param name="expression">The dice expression as a string.</param>
    /// <returns>A new instance of <see cref="DiceExpression"/> initialized with the specified expression.</returns>
    public DiceExpression Create(string expression)
    {
        return new DiceExpression(expression, loggerFactory);
    }

}

/// <summary>
/// Represents a dice expression, which is a typical mathematical expression, but includes the RPG dice notation (e.g., "2d6 + 3"). 
/// This class is responsible for parsing the expression and evaluating it to produce a result. 
/// </summary>
/// <param name="text">The dice expression as a string.</param>
/// <param name="loggerFactory">The logger factory used to create loggers.</param>
/// <param name="rollFunc">Optional function to simulate dice rolls. 
///     If not provided, a default random roll function is used, 
///     based on <see cref="Random.Next(int, int)"/> and using the <see cref="Random.Shared"/> instance.</param>
/// <remarks>
/// including a loggerfactory enables the evaluation to track individual rolls.
/// </remarks>
public class DiceExpression(string text, ILoggerFactory loggerFactory, Func<int, int, int>? rollFunc = null)
{
    private readonly Func<int, int, int> _rollFunc = rollFunc ?? Random.Shared.Next;

    private readonly ILogger<DiceExpression> _logger = loggerFactory.CreateLogger<DiceExpression>();

    /// <summary>
    /// Evaluates the dice expression and returns the result.
    /// Supports dice notation (e.g., "2d6") and arithmetic operators (+, -, *, /, parentheses).
    /// </summary>
    public int Evaluate() { Evaluate(out var r, out _); return r; }

    /// <summary>
    /// Evaluates the dice expression and returns the result.
    /// Supports dice notation (e.g., "2d6") and arithmetic operators (+, -, *, /, parentheses).
    /// </summary>
    public void Evaluate(out int result, out IReadOnlyList<Parsing.DiceEvaluationVisitor.DieRollResult> rolls)
    {
        // scanner/parser are stateful, so we create new instances for each evaluation 
        Parsing.DiceExpressionParser parser = new(new StringReader(text), loggerFactory);
        Parsing.DiceEvaluationVisitor evalVisitor = new(_rollFunc, loggerFactory.CreateLogger<Parsing.DiceEvaluationVisitor>());

        result = parser.Process(evalVisitor).GetResult(out rolls);

        _logger.LogDebug("Roll receipt: {NewLine}{Rolls}", Environment.NewLine,
            string.Join(Environment.NewLine,
            rolls.Select((r, i) => $"{i}th roll: d{r.Sides} produced {r.Value} ({r.Start.Index} of '{r.Expression}')")));
    }
}
