// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host.given;

public abstract class an_earlier_host : isolated_mongodb_defaults
{
    protected List<string> _warnings;

    void Establish()
    {
        _warnings = [];
        AddCratisMongoDB(new DefaultNamingPolicy());
    }

    /// <summary>
    /// Starts the naming policy warnings a host registered, and collects what they log.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task StartNamingPolicyWarnings(IServiceCollection services)
    {
        var warningType = GetIsolatedType(typeof(NamingPolicyChangeWarning));
        services.AddLogging(_ => _.AddProvider(new WarningLoggerProvider(_warnings)));
        await using var provider = services.BuildServiceProvider();
        foreach (var hostedService in provider.GetServices<IHostedService>().Where(_ => _.GetType() == warningType))
        {
            await hostedService.StartAsync(CancellationToken.None);
        }
    }

    sealed class WarningLoggerProvider(List<string> warnings) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                warnings.Add(formatter(state, exception));
            }
        }

        public void Dispose()
        {
        }
    }
}
