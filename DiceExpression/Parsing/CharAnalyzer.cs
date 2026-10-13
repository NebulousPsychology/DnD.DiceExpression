namespace NebulousPsychology.DnD.DiceExpression.Parsing;

readonly struct CharAnalyzer(YamlDotNet.Core.LookAheadBuffer buffer)
{
    public YamlDotNet.Core.LookAheadBuffer Buffer { get; } = buffer;
    /// <summary>
    /// False until the end of the input is reached.
    /// </summary>
    public bool EndOfInput => Buffer.EndOfInput;
    public void Skip(int count) => Buffer.Skip(count);
    public char Peek(int offset) => Buffer.Peek(offset);

    public bool Check(string expectedChars, out char value, int offset = 0)
        => expectedChars.Contains(value = Peek(offset));
    public bool Check(string expectedChars, int offset = 0)
        => expectedChars.Contains(Peek(offset));
    public bool Check(char expected, int offset = 0) => Peek(offset) == expected;
    public bool Check(char expected, out char value, int offset = 0)
    {
        value = Peek(offset);
        return value == expected;
    }

    public bool IsAscii(int offset = 0) => Buffer.Peek(offset) <= '\x7F';

    public bool IsPrintable(int offset = 0)
    {
        return Buffer.Peek(offset) switch
        {
            '\x9' or '\xA' or '\xD' or '\x85' => true,
            >= '\x20' and <= '\x7E' => true,
            >= '\xA0' and <= '\xD7FF' => true,
            >= '\xE000' and <= '\xFFFD' => true,
            _ => false
        };
    }

    public bool IsWhite(int offset = 0) => IsSpace(offset) || IsTab(offset) || char.IsWhiteSpace(Peek(offset));
    public bool IsBreak(int offset = 0) => Check("\r\n\x85\x2028\x2029", offset);
    public bool IsWhiteBreakOrZero(int offset = 0) => IsWhite(offset) || IsBreakOrZero(offset);
    public bool IsBreakOrZero(int offset = 0) => IsBreak(offset) || IsZero(offset);
    public bool IsSpace(int offset = 0) => Check(' ', offset);
    public bool IsTab(int offset = 0) => Check('\t', offset);
    public bool IsCrLf(int offset = 0) => Check('\r', offset) && Check('\n', offset + 1);

    /// <summary> check for EOF </summary>
    public bool IsZero(int offset = 0) => Check('\0', offset); // part of scanner.skipline
    public bool IsAlphaNumericDashOrUnderscore(int offset = 0) => Buffer.Peek(offset) switch
    {
        char c when char.IsLetterOrDigit(c) => true,
        '-' or '_' => true,
        _ => false
    };

    public bool IsDigit(int offset = 0) => char.IsDigit(Buffer.Peek(offset));
    public int AsDigit(int offset = 0) => int.Parse([Buffer.Peek(offset)]);
    public bool IsHex(int offset) => char.IsAsciiHexDigit(Buffer.Peek(offset));
    public int AsHex(int offset) => Buffer.Peek(offset) switch
    {
        char c when c >= '0' && c <= '9' => c - '0',
        char c when c >= 'a' && c <= 'f' => c - 'a' + 10,
        char c when c >= 'A' && c <= 'F' => c - 'A' + 10,
        _ => throw new InvalidOperationException($"Character at offset {offset} is not a valid hexadecimal digit.")
    };
}
