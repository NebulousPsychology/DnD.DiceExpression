
using Microsoft.Extensions.Logging;

using NebulousPsychology.DnD.DiceExpression.Test.Utilities;

using NSubstitute;

using Xunit.Abstractions;

namespace NebulousPsychology.DnD.DiceExpression.Test;

/// <summary>
/// tests related to transforming ambigguouslikelihood into concrete dice ranges,
/// where percentages scale correctly
/// </summary>
public class DiceExpressionTest : HostedTestBase<DiceExpressionTest>
{
    private readonly Func<int, int, int> maxMock;
    private readonly Func<int, int, int> minMock;

    /// <param name="output"></param>
    public DiceExpressionTest(ITestOutputHelper output) : base(output)
    {
        minMock = Substitute.For<Func<int, int, int>>();
        maxMock = Substitute.For<Func<int, int, int>>();
        minMock.Invoke(Arg.Any<int>(), Arg.Any<int>()).Returns(call => call.ArgAt<int>(0) - 0); // return min for min mock
        maxMock.Invoke(Arg.Any<int>(), Arg.Any<int>()).Returns(call => call.ArgAt<int>(1) - 1); // return max for max mock
    }

    [Fact]
    public async Task InvalidCharacter_ThrowsInsteadOfHanging()
    {
        var evaluation = Task.Run(() => new DiceExpression("2a", LoggerFactory).Evaluate());

        await Assert.ThrowsAsync<Parsing.DiceExpressionScanner.UnexpectedCharacterException>(
            async () => await evaluation.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    // Grammar problem statement (initial write-up):
    // Expressions that combine implicit multiplication, dice roll operator, and parentheses can be ambiguous.
    // Example: `3 (4+5) d (6+7) 8` has multiple plausible parses depending on whether whitespace
    // around 'd' is significant and how roll precedence compares to multiplication.
    //
    // Current planning decisions captured in tests:
    // 1) Roll precedence should be higher than * and / (target behavior).
    // 2) Some whitespace-sensitive dice forms are unresolved and tracked as pending tests.

    public static TheoryData<string, string, int, int> EvaluateData => new()
    {
        { "Test Case 1: Simple Dice", "2d6", 2, 12 },
        { "Test Case 1b: Unary Dice", "d6", 1, 6 },
        { "Test Case 2: Dice with Modifier", "3d4 + 2", 5, 14 },
        { "Test Case 2b: Unary Dice with Modifier", "d8 + 2", 3, 10 },
        { "Negative Dice Outcome", "-3d6", -3, -18 },
        { "Negative Unary Dice Outcome", "-d6", -1, -6 },
        { "Test Case 3: Multiple Dice and Modifiers", "1d8 + 2d6 - 1", 2, 19 },
        { "Test Case 4: Parentheses and Precedence", "(1d4 + 1) * 2", 4, 10 },
        { "Test Case 5: Complex Expression", "2d6 * (1d4 + 1) - 6", -2, 54 }, // min can be negative due to subtraction
        { "Test Case 5b: Complex Expression", "2d6 * (1d4 + 1) - 5", -1, 55 }, // min can be negative due to subtraction
    };

    [Theory]
    [MemberData(nameof(EvaluateData))]
    public void Evaluate_ReturnsValueWithinExpectedRange(string testCase, string expression,
        int expectedMin, int expectedMax)
    {
        Logger.LogInformation("{testcase} Testing expression: '{exp}' =? {min}..{max} ", testCase, expression, expectedMin, expectedMax);

        AssertExpression(expression, expectedMin, expectedMax);
    }

    public static TheoryData<string, string, int, int> ResolvedDiceBindingRanges => new()
    {
        { "Bound parens as count/sides", "(1+2)d(2+2)", 3, 12 },
        { "Bound dice then explicit multiply", "(1+2)d2*(2+2)", 12, 24 },
        { "Unary dice with parenthetical sides", "d(2+2)", 1, 4 },
    };

    [Theory]
    [MemberData(nameof(ResolvedDiceBindingRanges))]
    public void ResolvedDiceBinding_ReturnsExpectedRange(string testCase, string expression, int expectedMin, int expectedMax)
    {
        Logger.LogInformation("{testcase} Testing expression: '{exp}' =? {min}..{max} ", testCase, expression, expectedMin, expectedMax);
        AssertExpression(expression, expectedMin, expectedMax);
    }

    public static TheoryData<string, string> AmbiguousDiceSpacingCases => new()
    {
        { "Whitespace before roll", "(1+2) d(2+2)" }, // `3*1d4`
        { "Whitespace before implicit multiply after roll", "(1+2)d2 (2+2)" }, // (3d2) * (2+2)
        { "Unary roll separated from sides", "d (2+2)" }, // should be illegal: 'd' must have adjacency to sides at least, possibly count too.
        { "Parenthetical chain around roll", "3 (4+5) d (6+7) 8" }, // illegal space on d's rhs
        { "Parenthetical chain around roll rhs-adj", "3 (4+5) d(6+7) 8" }, // `3 * (4+5) * 1d13 * 8` or `3 * 9d13 * 8` ?
        { "Parenthetical chain around roll full-adj", "3 (4+5)d(6+7) 8" }, // `3 * (4+5) * 1d13 * 8` or `3 * 9d13 * 8` ?
    };

    [Theory(Skip = "Pending grammar rule lock for whitespace-sensitive dice binding.")]
    [MemberData(nameof(AmbiguousDiceSpacingCases))]
    public void AmbiguousDiceSpacing_PendingSpecification(string testCase, string expression)
    {
        Logger.LogInformation("Pending ambiguity case {testCase}: {expression}", testCase, expression);
        var diceExpression = new DiceExpression(expression, LoggerFactory);
        _ = diceExpression.Evaluate();
    }

    [Fact(Skip = "Pending parser change: roll precedence should be higher than multiply/divide.")]
    public void RollPrecedence_ShouldBeHigherThanMultiplyDivide()
    {
        // var r = Substitute.For<Random>
        // Target interpretation: 3*(4+5)d(6+7) == 3 * (9d13), range 27..351.
        // A same-precedence left-associative parse would produce (3*9)d13, range 27..351 as well,
        // so this sentinel currently documents intent for future explicit precedence assertions.
        AssertExpression("3*(4+5)d(6+7)", 27, 351);
    }

    void AssertExpression(string expression, int expectedMin, int expectedMax)
    {
        var min = new DiceExpression(expression, LoggerFactory, minMock).Evaluate();
        var max = new DiceExpression(expression, LoggerFactory, maxMock).Evaluate();
        Logger.LogInformation("Evaluated '{expression}' to min={min}, max={max}", expression, min, max);
        Assert.Equal(expectedMin, min);
        Assert.Equal(expectedMax, max);
    }

    public static TheoryData<string, string, int> PlainMathExpressions => new()
    {
        { "distributive 1", "2(2+3)", 10 },
        { "distributive 2", "2 ( 2 + 3 )", 10 },
        { "paren adjacency", "(1+2)(3+4)", 21 },
        { "Addition 1", "3 + 2", 5 },
        { "AddSubtract", "8 + 6 - 1", 13 },
        { "MulDiv", "4 * 5 / 2", 10 },
        { "Parentheses", "(2 + 3) * 4", 20 },
        { "Complex Expression", "10 - (2 + 3) * 4 + 6 / 2", -7 },
        { "non-integer division", "5 / 2", 2}, // integer division will floor the result. Revisit?
        { "unary minus", "-5", -5 },
        { "unary plus", "+5", 5 },
        { "double unary", "--5", 5 },
        { "mixed unary", "2+-3", -1 },
        { "unary in multiply", "2*-3", -6 },
        { "unary before paren", "-(2+3)", -5 },
    };

    [Theory]
    [MemberData(nameof(PlainMathExpressions))]
    public void PlainMath_ReturnsValue(string testCase, string expression, int expected)
    {
        Logger.LogInformation("{testcase} Testing expression: '{exp}' =? {val} ", testCase, expression, expected);
        Parsing.DiceExpressionScanner s = new(new StringReader(expression), LoggerFactory.CreateLogger<Parsing.DiceExpressionScanner>());
        while (s.MoveNext())
        {
            Logger.LogInformation("Token MoveNext: {}", s.Current);
        }
        var diceExpression = new DiceExpression(expression, LoggerFactory);
        var result = diceExpression.Evaluate();

        Logger.LogInformation($"{testCase}: Evaluated '{expression}' to {result}, expected {expected}");
        Assert.Equal(expected, result);
    }


}