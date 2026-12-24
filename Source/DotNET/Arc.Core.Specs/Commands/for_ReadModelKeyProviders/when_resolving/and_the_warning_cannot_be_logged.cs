// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_the_warning_cannot_be_logged : given.a_key_lookup
{
    FailingLogger _failing;
    Outcome _outcome;

    void Establish() => _failing = new();

    void Because() => _outcome = Resolve<UnmarkedKey>(_system, null, _failing);

    [Fact] void should_attempt_to_log() => _failing.Attempts.ShouldEqual(1);
    [Fact] void should_still_supply_the_key() => _outcome.Key.ShouldEqual(Key);

    public sealed class UnmarkedKey : SuppliesKey;

    sealed class FailingLogger : ILogger
    {
        public int Attempts { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Attempts++;
            throw new InvalidOperationException("The log sink is unavailable");
        }
    }
}
