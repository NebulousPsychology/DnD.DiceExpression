
using YamlDotNet.Core;

namespace NebulousPsychology.DnD.DiceExpression.Parsing;

/// <summary>
/// proxy of <see cref="YamlDotNet.Core.Events.ParsingEvent"/>. 
/// Would also do Accept(IParsingEventVisitor visitor) => void, 
/// but it is yaml-specific
/// </summary>
public abstract record class ParsingEventBase
{
    /// <param name="start">The start position of the event.</param>
    /// <param name="end">The end position of the event.</param>
    internal ParsingEventBase(in Mark start, in Mark end)
    {
        this.Start = start;
        this.End = end;
    }

    /// <summary> Most events do not change the nesting level. </summary>
    public virtual int NestingIncrease => 0;
    /// <summary>
    /// Gets the event type, which allows for simpler type comparisons.
    /// </summary>
    internal abstract RpgEventType Type { get; }
    /// <summary>
    /// Gets the position in the input stream where the event starts.
    /// </summary>
    public Mark Start { get; }

    /// <summary>
    /// Gets the position in the input stream where the event ends.
    /// </summary>
    public Mark End { get; }

    /// <summary> Accepts a visitor that implements <see cref="IRpgParsingEventVisitor"/>. </summary>
    /// <param name="visitor"></param>
    public abstract void Accept(IRpgParsingEventVisitor visitor);

    /// <summary>
    /// Creates an instance of the <typeparamref name="TEvent"/>, aware of the token's start and end positions.
    /// </summary>
    /// <typeparam name="TEvent">The type of parsing event to create.</typeparam>
    /// <param name="t">The token from which to derive the start and end positions.</param>
    /// <returns>An instance of the specified parsing event type.</returns>
    public static TEvent Create<TEvent>(YamlDotNet.Core.Tokens.Token t) where TEvent : ParsingEventBase
    {
        return Create<TEvent>(t.Start, t.End);
    }

    /// <summary>
    /// Creates an instance of the <typeparamref name="TEvent"/>, aware of the token's start and end positions.
    /// </summary>
    /// <typeparam name="TEvent">The type of parsing event to create.</typeparam>
    /// <param name="start">The start position of the event.</param>
    /// <param name="end">The end position of the event.</param>
    /// <returns>An instance of the specified parsing event type.</returns>
    public static TEvent Create<TEvent>(Mark start, Mark end) where TEvent : ParsingEventBase
    {
        return (TEvent)Activator.CreateInstance(typeof(TEvent), start, end)!;
    }
}

enum RpgEventType
{
    Undefined,
    Number,
    ParenStart, ParenEnd,
    [Obsolete("rpg expressions seldom, if ever, require Exponents")] Exponent,
    Dice,
    Multiply, Divide,
    Add, Subtract,
}


/// <summary>
/// proxy of ParsingEvent. Would also do Accept(IParsingEventVisitor visitor) => void, but it is yaml-specific
/// </summary> 
public record RpgNumberEvent(int Value, Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Number;

    /// <summary> Cause a visit as a <see cref="RpgNumberEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

/// <summary>
/// proxy of ParsingEvent for parenthesis start.
/// </summary>
public record RpgParenStartEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.ParenStart;

    /// <summary> Parenthesis start increases nesting by 1. </summary>
    public override int NestingIncrease => 1;

    /// <summary> Cause a visit as a <see cref="RpgParenStartEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

/// <summary>
/// proxy of ParsingEvent for parenthesis end.
/// </summary>
public record RpgParenEndEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.ParenEnd;

    /// <summary> End-Paren reduces nesting by 1 </summary>
    public override int NestingIncrease => -1;

    /// <summary> Cause a visit as a <see cref="RpgParenEndEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

#if INCLUDE_EXPONENT
/// <summary>
/// proxy of ParsingEvent for exponent.
/// </summary>
[Obsolete("rpg expressions seldom, if ever, require Exponents")]
public record RpgExponentEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Exponent;

    /// <summary> Cause a visit as a <see cref="RpgExponentEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}
#endif

/// <summary>
/// proxy of ParsingEvent for dice.
/// </summary>
public record RpgDiceEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Dice;

    /// <summary> Cause a visit as a <see cref="RpgDiceEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

/// <summary>
/// proxy of ParsingEvent for multiply.
/// </summary>
public record RpgMultiplyEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Multiply;

    /// <summary> Cause a visit as a <see cref="RpgMultiplyEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor)
    {
        visitor.Visit(this);
    }
}

/// <summary>
/// proxy of ParsingEvent for divide.
/// </summary>
public record RpgDivideEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Divide;

    /// <summary> Cause a visit as a <see cref="RpgDivideEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

/// <summary>
/// proxy of ParsingEvent for add.
/// </summary>
public record RpgAddEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Add;

    /// <summary> Cause a visit as a <see cref="RpgAddEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

/// <summary>
/// proxy of ParsingEvent for subtract.
/// </summary>
public record RpgSubtractEvent(Mark Start, Mark End) : ParsingEventBase(Start, End)
{
    internal override RpgEventType Type => RpgEventType.Subtract;

    /// <summary> Cause a visit as a <see cref="RpgSubtractEvent"/> </summary>
    /// <param name="visitor"></param>
    public override void Accept(IRpgParsingEventVisitor visitor) => visitor.Visit(this);
}

