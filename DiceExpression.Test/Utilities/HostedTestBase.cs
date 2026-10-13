// #define USE_REFLECTED_MOCK_LOGGER

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;


using Xunit.Abstractions;
namespace NebulousPsychology.DnD.DiceExpression.Test.Utilities;

public class HostedTestBase<T> // where T : class
{
    protected IHost TestHost { get; private init; }
    protected ILogger<T> Logger { get; private init; }
    protected ILoggerFactory LoggerFactory { get; private set; }
    protected ITestOutputHelper TestOutput { get; }
    public TestLoggerParameters LogParameters { get; }

    public HostedTestBase(ITestOutputHelper output, TestLoggerParameters parameters = new())
    {
        TestHost = Host.CreateDefaultBuilder()
            .ConfigureLogging(b =>
            {
                b
                .ClearProviders()
                .AddFilter(level => level >= parameters.Min)
                //.SetMinimumLevel(parameters.Min)
                .AddProvider(new TestLoggerProvider(output, parameters)
                );
                foreach (var (f, lvl) in LoggingFilters())
                {
                    b.AddFilter(f, lvl);
                }
            })
            .ConfigureServices(PerformServiceConfig)
            .ConfigureHostOptions(PerformOptionsConfig)
            .Build();

        Logger = TestHost.Services.GetRequiredService<ILogger<T>>();
        LoggerFactory = TestHost.Services.GetRequiredService<ILoggerFactory>();
        TestOutput = output;
        LogParameters = parameters;
        output.WriteLine("");
    }
    // protected virtual IHostBuilder PerformHostConfig(IHostBuilder builder) => builder;
    // protected virtual ILoggingBuilder PerformLoggingConfig(ILoggingBuilder builder) => builder;
    protected virtual IEnumerable<(string, LogLevel)> LoggingFilters() => [];
    protected virtual void PerformOptionsConfig(HostBuilderContext context, HostOptions options) { }
    protected virtual void PerformServiceConfig(HostBuilderContext context, IServiceCollection services) { }
}