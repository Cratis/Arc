// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the parts of a single-statement upsert. All identifiers are already delimited for the database.
/// </summary>
/// <param name="Table">The table.</param>
/// <param name="Columns">The columns to insert.</param>
/// <param name="Keys">The key columns.</param>
/// <param name="Updates">The columns to update when the row exists.</param>
/// <param name="Parameters">The parameter names, in the order of <paramref name="Columns"/>.</param>
public record UpsertStatement(string Table, IReadOnlyList<string> Columns, IReadOnlyList<string> Keys, IReadOnlyList<string> Updates, IReadOnlyList<string> Parameters)
{
    /// <summary>
    /// Renders the statement as <c>INSERT ... ON CONFLICT</c>, which SQLite and PostgreSQL support.
    /// </summary>
    /// <returns>The SQL.</returns>
    public string ToOnConflictSql()
    {
        var action = Updates.Count == 0
            ? "DO NOTHING"
            : $"DO UPDATE SET {string.Join(", ", Updates.Select(_ => $"{_} = excluded.{_}"))}";
        return $"INSERT INTO {Table} ({string.Join(", ", Columns)}) VALUES ({string.Join(", ", Parameters)}) ON CONFLICT ({string.Join(", ", Keys)}) {action};";
    }
}
