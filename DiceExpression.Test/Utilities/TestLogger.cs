// #define TEST_LOGGER_ALWAYS_ENABLED

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

using Microsoft.Extensions.Logging;

using Xunit.Abstractions;

namespace NebulousPsychology.DnD.DiceExpression.Test.Utilities;

/// <summary>
/// 
/// </summary>
/// <typeparam name="T"></typeparam>
/// <param name="output"></param>
/// <param name="min"></param>
/// <param name="useNewline"></param>
/// <param name="wrapScopeBlock"></param>
/// <param name="logScopeTransition">log scope change</param>
internal class TestLogger<T>(
    ITestOutputHelper output, TestLoggerParameters parameters = new(), string? category = null)
    : ILogger<T>//, IDisposable
{
    const string MessagePrefix = "⁑";
    public ITestOutputHelper Channel => output;
    public LogLevel MinimumLevel => Parameters.Min;
    public TestLoggerParameters Parameters { get; } = parameters;
    protected bool LogScopeTransition => Parameters.LogScopeTransition;

    readonly ConcurrentStack<object> _scopes = [];
    struct Ephemeral(TestLogger<T> issuer) : IDisposable
    {
        public int CV { get; private set; } = 0;
        /// <summary>
        /// increase the CV index
        /// </summary>
        public void Increment() => CV++;
        public readonly void Dispose()
        {
            if (issuer.LogScopeTransition && issuer._scopes.TryPeek(out var prestate) && prestate is not LogLevel)
                issuer.LogTrace(new EventId(2, "End"), "Exit {state}", prestate);
            if (!issuer._scopes.TryPop(out var state)) { issuer.LogWarning("Stack going wrong!"); }
            // issuer.LogTrace(new EventId(2, "End"), "Exit {state}", state);
        }
    }

    public IDisposable BeginScope<TState>(TState state) where TState : notnull
    {
        _scopes.Push(state);
        if (LogScopeTransition && state is not LogLevel)
            this.LogTrace(new EventId(1, "Start"), message: "Enter {state}", state);
        return new Ephemeral(this);
    }

    public bool IsEnabled(LogLevel logLevel)
    {
#if TEST_LOGGER_ALWAYS_ENABLED
        return true;
#else
        LogLevel minimum(LogLevel a, LogLevel b) => a < b ? a : b;
        LogLevel toplevel(IEnumerable<object> o) => (LogLevel)o.FirstOrDefault(v => v is LogLevel, MinimumLevel);
        output.WriteLine("isenabled {0} versus min={1}", logLevel, MinimumLevel);
        // return (logLevel >= LogLevel.Debug && Debugger.IsAttached) || logLevel >= minimum(MinimumLevel, toplevel(_scopes));
        return logLevel switch
        {
            >= LogLevel.Debug when Debugger.IsAttached => true,
            var l when l >= MinimumLevel => true,
            // LogLevel.Trace 0
            // LogLevel.None 6
            _ => false
        };
#endif
    }

    public void Log<TState>(
        LogLevel logLevel, EventId eventId,
        TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        PrettyLog(logLevel, eventId, state, exception, formatter);
    }

    public void PrettyLog<TState>(
        LogLevel logLevel, EventId eventId,
        TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
#if !DEBUG
        if (!IsEnabled(logLevel)) return;
#endif

        /*
        <-- loglevel -->[<category>] <scope:0>
        <--    "     --><--   "  --> <scope:...>
        <--    "     --><--   "  --> <scope:n>
        <--    "     --><txt:0>
        <--    "     --><txt:...>
        <--    "     --><txt:n>
        <exception>
        */

        string levelBlock = string.Format("{0,11}", logLevel.ToString());
        string levelIndent = new(' ', 11);
        string catBlock = string.Format("[{1} :{0,02}]", /*eventId*/0, CreateCategory());
        string catIndent = new(' ', catBlock.Length);
        string lvlIndentedNewline = $"{Environment.NewLine}{levelIndent}";// newline, indent+2
        string catIndentedNewline = $"{Environment.NewLine}{levelIndent}{catIndent}";// newline, indent+2

        var overrideless = _scopes.Where(s => s is not LogLevel);
        Ephemeral? e = (Ephemeral?)overrideless.FirstOrDefault(scope => scope is Ephemeral);

        StringBuilder msgBuilder = new();
        // prepare the level/category
        msgBuilder.Append(levelBlock).Append(catBlock);
        // prepare the scopes
        string scopeInset = "->";
        if (overrideless.Any())
            msgBuilder
            .Append(scopeInset)
            .AppendJoin($"{catIndentedNewline}{scopeInset}", CreateScopeLines());

        // prepare the text
        string text = formatter(state, exception);
        string textIndent = lvlIndentedNewline;
        msgBuilder
            .Append(textIndent)
            .AppendJoin(textIndent, text.ReplaceLineEndings().Split(Environment.NewLine));

        // WRITE
        if (Debugger.IsAttached) Debug.WriteLine(message: text, category: logLevel.ToString());
        // string levelPlusEidBlock = $"{levelBlock}{catBlock}";

        output.WriteLine(msgBuilder.ToString());
        // For exceptions, write additional
        if (exception is not null)
        {
            output.WriteLine(CreateExceptionText(exception));
        }
        e?.Increment();
    }

    private string CreateCategory()
    {
        return (category ?? typeof(T).Name).Split('.').Last();
    }

    private IEnumerable<string> CreateScopeLines()
    {
        string scopeSeparator = " ▸ ";
        int ellipsisPrefix = 3; // leading scopes to keep visible
        int ellipsisTail = 2; // tailing scopes to keep visible
        int forceScopeWrapThreshold = 4;
        var overrideless = _scopes.Where(s => s is not LogLevel);
        // Ephemeral? e = (Ephemeral?)overrideless.FirstOrDefault(scope => scope is Ephemeral);
        int scopeCount = overrideless.Count();

        bool scopeWrapDecision = Parameters.WrapScopeBlock switch
        {
            ScopeWrapSetting.Never => false,
            ScopeWrapSetting.Always => true,
            _ => scopeCount > forceScopeWrapThreshold,
        };

        int scopesSkippedAsEllipsis = scopeCount - (ellipsisPrefix + ellipsisTail);
        var ellidedScopeEntries = (scopesSkippedAsEllipsis switch
        {
            > 0 => overrideless.Take(ellipsisTail)
                        .Concat([scopesSkippedAsEllipsis > 1 ? $"...(x{scopesSkippedAsEllipsis})" : "..."])
                        .Concat(overrideless.Skip(ellipsisTail).TakeLast(ellipsisPrefix)),
            _ => overrideless
        }).Reverse();

        // IEnumerable<object[]> scopeChunks = ellidedScopeEntries.Chunk(forceScopeWrapThreshold);
        IEnumerable<object[]> scopeChunks = Parameters.WrapScopeBlock switch
        {
            ScopeWrapSetting.Never => [[.. ellidedScopeEntries]],
            ScopeWrapSetting.Always => ellidedScopeEntries.Select(e => new[] { e }),
            _ => ellidedScopeEntries.Chunk(forceScopeWrapThreshold),
        };

        string ScopeLine(object[] scopes)
        {
            return string.Join(scopeSeparator, scopes.Append(""));
        }

        return scopeChunks.Select(ScopeLine);

        //~~ string scopePrefix = scopeCount > 0 ? "⊢" : string.Empty;
        //~~ string scopeSuffix = scopeCount > 0 ? "⊣" : string.Empty;
        //~~ string scopeSeparatorBlock = string.Concat(
        //~~     scopeWrapDecision ? indentedNewline : string.Empty,
        //~~     scopeWrapDecision ? new('`', Math.Max(scopePrefix.Length, scopeSuffix.Length)) : string.Empty,
        //~~     scopeSeparator);
        //~~ string scopetxt = string.Format(
        //~~     "{0}{1}{2}",
        //~~    scopePrefix,
        //~~     string.Join(
        //~~         separator: scopeSeparatorBlock,
        //~~         values: scopeWrapDecision
        //~~             ? ellidedScopeEntries.Prepend("").Append("")
        //~~             : ellidedScopeEntries),
        //~~     scopeSuffix);
    }

    private static string CreateExceptionText(Exception exception)
    {
        var s = new StringBuilder()
            .AppendFormat("{0,11}: [{1}] {2}",
                "--err--",
                exception?.GetType().Name,
                exception?.Message)
            .AppendLine();

        if (exception?.InnerException is not null)
            s.AppendFormat("{0,11}: [{1}] {2}",
                "--err+inr--",
                exception?.InnerException.GetType().Name,
                exception?.InnerException.Message)
            .AppendLine();
        s.AppendLine(exception?.StackTrace);

        if (exception?.InnerException is not null)
        {
            s.AppendLine("---- Inner Stack Trace ---")
                .AppendFormat("{0}", exception?.InnerException?.StackTrace)
                .AppendLine();
        }
        return s.ToString();
    }
}

public record struct TestLoggerParameters(
       LogLevel Min = LogLevel.Information,
       bool UseNewline = false,
       ScopeWrapSetting WrapScopeBlock = ScopeWrapSetting.WhenNeeded,
       bool LogScopeTransition = false)
{
    public LogLevel Min { get; set; } = Min;
    public bool UseNewline { get; set; } = UseNewline;
    public ScopeWrapSetting WrapScopeBlock { get; set; } = WrapScopeBlock;
    public bool LogScopeTransition { get; set; } = LogScopeTransition;
}

public enum ScopeWrapSetting
{
    Never,
    WhenNeeded,
    Always,
}

internal class TestLoggerProvider(ITestOutputHelper output, TestLoggerParameters parameters = new())
 : ILoggerProvider
{
    public void Dispose()
    {
    }
    public ILogger CreateLogger(string categoryName)
    {
        var finalCategory = Type.GetType(categoryName)?.Name ?? $"{categoryName}";
        var l = new TestLogger<object>(output, parameters, finalCategory);
        return l;
    }

#if USE_REFLECTED_MOCK_LOGGER
    ILogger reflectiveCreateLogger(string category)
    {
        var types = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(asm => asm.GetTypes().Where(t => t.FullName == category));
        if (!types.Any()) { return new TestLogger<object>(output, parameters, category); }
        // FIXME: assignableTo/From [ms].[ext].[h].[in].ApplicationLifetime as [ms].[ext].[h].[in].IHostApplicationLifetime

        Type genericType = types.FirstOrDefault() // Type.GetType(o.Arg<string>())
            ?? throw new Exception($"Unable to prepare loggerprovider for '{category}'");

        Type genericClassType = typeof(TestLogger<>);


        // Make the generic type with the given type
        Type constructedType = genericClassType.MakeGenericType(genericType);

        // Create an instance of the constructed type
        object instance = Activator.CreateInstance(constructedType, output, parameters)
            ?? throw new Exception($"sww1");

        // Use reflection to access the Value property

        return instance;
        //?
        // constructedType.get

        // System.Reflection.PropertyInfo valueProperty = constructedType.GetProperty("Value")
        //     ?? throw new Exception($"sww2");
        // object value = valueProperty.GetValue(instance) ?? throw new Exception($"sww");

        // return value;
    }
#endif

}