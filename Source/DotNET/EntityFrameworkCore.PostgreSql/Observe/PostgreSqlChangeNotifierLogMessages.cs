// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

internal static partial class PostgreSqlChangeNotifierLogMessages
{
    [LoggerMessage(LogLevel.Information, "Started listening for PostgreSQL notifications on channel {ChannelName}")]
    internal static partial void StartedListeningPostgreSql(this ILogger<PostgreSqlChangeNotifier> logger, string channelName);

    [LoggerMessage(LogLevel.Information, "Stopped listening for PostgreSQL notifications on channel {ChannelName}")]
    internal static partial void StoppedListeningPostgreSql(this ILogger<PostgreSqlChangeNotifier> logger, string channelName);

    [LoggerMessage(LogLevel.Debug, "Created PostgreSQL trigger {TriggerName} on table {TableName}")]
    internal static partial void CreatedPostgreSqlTrigger(this ILogger<PostgreSqlChangeNotifier> logger, string triggerName, string tableName);

    [LoggerMessage(LogLevel.Debug, "Received PostgreSQL notification on channel {Channel} with payload {Payload}")]
    internal static partial void ReceivedPostgreSqlNotification(this ILogger<PostgreSqlChangeNotifier> logger, string channel, string payload);

    [LoggerMessage(LogLevel.Error, "PostgreSQL listener encountered an error")]
    internal static partial void PostgreSqlListenerError(this ILogger<PostgreSqlChangeNotifier> logger, Exception ex);

    [LoggerMessage(LogLevel.Error, "Error in PostgreSQL change callback for channel {ChannelName}")]
    internal static partial void PostgreSqlOnChangedCallbackError(this ILogger<PostgreSqlChangeNotifier> logger, string channelName, Exception ex);

    [LoggerMessage(LogLevel.Warning, "Insufficient privileges to create trigger on table {TableName} - ensure trigger exists manually")]
    internal static partial void PostgreSqlTriggerPermissionDenied(this ILogger<PostgreSqlChangeNotifier> logger, string tableName);

    [LoggerMessage(LogLevel.Warning, "Failed to create trigger on table {TableName} - ensure trigger exists manually")]
    internal static partial void PostgreSqlTriggerCreationFailed(this ILogger<PostgreSqlChangeNotifier> logger, string tableName, Exception ex);

    [LoggerMessage(LogLevel.Information, "Attempting to reconnect PostgreSQL listener for channel {ChannelName}")]
    internal static partial void PostgreSqlReconnecting(this ILogger<PostgreSqlChangeNotifier> logger, string channelName);
}
