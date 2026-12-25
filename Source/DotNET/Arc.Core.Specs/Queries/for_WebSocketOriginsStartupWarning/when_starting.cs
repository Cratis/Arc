// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.for_WebSocketOriginsStartupWarning;

public class when_starting : Specification
{
    [Theory]
    [InlineData(null, 1)]
    [InlineData("", 0)]
    [InlineData("*", 0)]
    [InlineData("https://app.test", 0)]
    public async Task should_warn_only_when_no_origins_are_configured(string? origin, int expected)
    {
        var options = new ArcOptions();
        options.Query.AllowedWebSocketOrigins = origin switch
        {
            null => null,
            "" => [],
            _ => [origin]
        };
        var logger = new RecordingLogger();

        await new WebSocketOriginsStartupWarning(Options.Create(options), logger).StartAsync(CancellationToken.None);

        logger.Warnings.ShouldEqual(expected);
    }

    [Fact]
    public void should_be_registered_for_arc_core_hosts() =>
        new ServiceCollection().AddCratisArcCore()
            .Any(_ => _.ServiceType == typeof(IHostedService) && _.ImplementationType == typeof(WebSocketOriginsStartupWarning))
            .ShouldBeTrue();

    class RecordingLogger : ILogger<WebSocketOriginsStartupWarning>
    {
        public int Warnings { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings++;
            }
        }
    }
}
