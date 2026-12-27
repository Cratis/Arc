// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

internal static partial class SqliteChangeNotifierLogMessages
{
    [LoggerMessage(LogLevel.Debug, "SQLite using in-process change detection only for table {TableName}")]
    internal static partial void SqliteUsingInProcessOnly(this ILogger<SqliteChangeNotifier> logger, string tableName);
}
