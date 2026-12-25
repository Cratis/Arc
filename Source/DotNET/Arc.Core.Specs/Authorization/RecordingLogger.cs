// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization;

/// <summary>Records warnings as they are logged, because generated log messages reuse their state afterwards.</summary>
/// <param name="warnings">The list receiving the formatted warnings.</param>
sealed class RecordingLogger(List<string> warnings) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (logLevel == LogLevel.Warning)
        {
            warnings.Add(formatter(state, exception));
        }
    }
}
