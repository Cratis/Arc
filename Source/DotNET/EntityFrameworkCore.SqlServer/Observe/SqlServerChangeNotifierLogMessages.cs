// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

internal static partial class SqlServerChangeNotifierLogMessages
{
    [LoggerMessage(LogLevel.Information, "Started listening for SQL Server notifications on table {TableName}")]
    internal static partial void StartedListeningSqlServer(this ILogger<SqlServerChangeNotifier> logger, string tableName);

    [LoggerMessage(LogLevel.Information, "Stopped listening for SQL Server notifications on table {TableName}")]
    internal static partial void StoppedListeningSqlServer(this ILogger<SqlServerChangeNotifier> logger, string tableName);

    [LoggerMessage(LogLevel.Information, "Received SQL Server notification: Type={Type}, Info={Info}, Source={Source}")]
    internal static partial void ReceivedSqlServerNotification(this ILogger<SqlServerChangeNotifier> logger, string type, string info, string source);

    [LoggerMessage(LogLevel.Error, "Error re-subscribing to SQL Server notifications")]
    internal static partial void SqlServerResubscribeError(this ILogger<SqlServerChangeNotifier> logger, Exception ex);

    [LoggerMessage(LogLevel.Information, "Setting up SQL Server dependency for table {TableName} with query: {Query}")]
    internal static partial void SqlServerSettingUpDependency(this ILogger<SqlServerChangeNotifier> logger, string tableName, string query);

    [LoggerMessage(LogLevel.Debug, "Successfully set up SQL Server dependency for table {TableName}")]
    internal static partial void SqlServerDependencySetupSuccess(this ILogger<SqlServerChangeNotifier> logger, string tableName);

    [LoggerMessage(LogLevel.Debug, "Created SQL Server dependency: Id={Id}, HasChanges={HasChanges}")]
    internal static partial void SqlServerDependencyCreated(this ILogger<SqlServerChangeNotifier> logger, string id, bool hasChanges);

    [LoggerMessage(LogLevel.Warning, "Failed to set up SQL Server dependency for table {TableName} (attempt {ConsecutiveFailures})")]
    internal static partial void SqlServerDependencySetupFailed(this ILogger<SqlServerChangeNotifier> logger, string tableName, Exception ex, int consecutiveFailures);

    [LoggerMessage(LogLevel.Error, "Error in OnChanged callback")]
    internal static partial void OnChangedCallbackError(this ILogger<SqlServerChangeNotifier> logger, Exception ex);

    [LoggerMessage(LogLevel.Error, "Error in SQL Server change notifier cancellation callback")]
    internal static partial void SqlServerCancellationCallbackError(this ILogger<SqlServerChangeNotifier> logger, Exception ex);

    [LoggerMessage(LogLevel.Warning, "SQL Server notification error: Type={Type}, Info={Info}, Source={Source}")]
    internal static partial void SqlServerNotificationError(this ILogger<SqlServerChangeNotifier> logger, string type, string info, string source);

    [LoggerMessage(LogLevel.Warning, "SQL Server notification invalid (SqlDependency couldn't subscribe): Type={Type}, Info={Info}, Source={Source}")]
    internal static partial void SqlServerNotificationInvalid(this ILogger<SqlServerChangeNotifier> logger, string type, string info, string source);
}
