// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Holds all log messages for <see cref="MongoDBClientFactory"/>.
/// </summary>
internal static partial class MongoDBClientFactoryLogMessages
{
    [LoggerMessage(LogLevel.Trace, "Command ({RequestId}) '{CommandName}' started on database '{Database}' collection '{Collection}'")]
    internal static partial void CommandStarted(this ILogger<MongoDBClientFactory> logger, int requestId, string commandName, string database, string? collection);

    [LoggerMessage(LogLevel.Trace, "Command ({RequestId}) '{CommandName}' started. Details : {Command}")]
    internal static partial void CommandStartedWithBody(this ILogger<MongoDBClientFactory> logger, int requestId, string commandName, string command);

    [LoggerMessage(LogLevel.Error, "Command ({RequestId}) '{CommandName}' failed with '{FailureType}' (code {Code} '{CodeName}')")]
    internal static partial void CommandFailed(this ILogger<MongoDBClientFactory> logger, int requestId, string commandName, string failureType, int? code, string? codeName);

    [LoggerMessage(LogLevel.Error, "Command ({RequestId}) '{CommandName}' failed with '{failure}'")]
    internal static partial void CommandFailedWithMessage(this ILogger<MongoDBClientFactory> logger, int requestId, string commandName, string failure);

    [LoggerMessage(LogLevel.Trace, "Command ({RequestId}) '{CommandName}' succeeded in {DurationMs} ms.")]
    internal static partial void CommandSucceeded(this ILogger<MongoDBClientFactory> logger, int requestId, string commandName, double durationMs);

    [LoggerMessage(LogLevel.Trace, "Creating MongoClient for connecting to '{Address}'")]
    internal static partial void CreateClient(this ILogger<MongoDBClientFactory> logger, string address);

    [LoggerMessage(LogLevel.Warning, "A scope sharing a MongoDB client failed to handle an authentication failure")]
    internal static partial void AuthenticationFailureListenerFailed(this ILogger<MongoDBClientFactory> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Failed to close a shared MongoDB client while disposing the service provider")]
    internal static partial void ClosingSharedClientFailed(this ILogger<MongoDBClientFactory> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "{Count} shared MongoDB clients did not close within {Timeout}; disposing the service provider continues without them")]
    internal static partial void ClosingSharedClientsTimedOut(this ILogger<MongoDBClientFactory> logger, int count, TimeSpan timeout);
}
