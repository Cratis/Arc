// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Builds the SQL that reads a table through a <see cref="ReadModelOverlay"/>.
/// </summary>
/// <remarks>
/// <para>
/// The result is a derived table that stands in for the production table in a query. Each layer is read with
/// <c>UNION ALL</c>, nearest first: a row of a layer is read when no nearer layer has a row with the same key
/// (<c>NOT EXISTS</c>) and no nearer layer removed it. Production's rows are read the same way, and, for a branch of
/// production, only as they were at the fork point.
/// </para>
/// <para>
/// The removed instances are matched on the key column, or, for an instance with a composite key, on
/// <see cref="CompositeKeyColumn"/>, where Chronicle keeps the same canonical encoding its tombstones record.
/// </para>
/// <para>
/// The query's own filter, sort, offset and limit apply to the derived table, so they see the rows the rehearsal or
/// branch has, and pages and counts are those of the overlaid table.
/// </para>
/// </remarks>
public static class OverlaySql
{
    /// <summary>
    /// The column Chronicle keeps the sequence number of the last event an instance handled in.
    /// </summary>
    public const string LastHandledEventSequenceNumberColumn = "__lastHandledEventSequenceNumber";

    /// <summary>
    /// The column Chronicle keeps the canonical encoding of a composite key in, next to the key column holding its
    /// flattened form.
    /// </summary>
    public const string CompositeKeyColumn = "__compositeKey";

    const string RowAlias = "__cratis_overlay_row";
    const string NearerAlias = "__cratis_overlay_nearer";

    /// <summary>
    /// Build the derived table.
    /// </summary>
    /// <param name="table">The <see cref="OverlayTable"/>.</param>
    /// <param name="layers">The physical name of the table of each layer of the overlay, nearest first; <see langword="null"/> for a layer that has no table yet.</param>
    /// <param name="removed">The SQL literals of the keys each layer removed, nearest layer first, matched on the first key column.</param>
    /// <param name="forkPoint">The fork point production is read at, for a branch of production.</param>
    /// <param name="delimit">Delimits an identifier with an optional schema, as the provider does.</param>
    /// <returns>The derived table, in parentheses.</returns>
    public static string DerivedTable(
        OverlayTable table,
        IReadOnlyList<string?> layers,
        IReadOnlyList<IReadOnlyCollection<string>> removed,
        ulong? forkPoint,
        Func<string, string?, string> delimit) =>
        DerivedTable(
            table,
            layers,
            [.. removed.Select(keys => (IReadOnlyCollection<OverlayRemovedKey>)[.. keys.Select(_ => new OverlayRemovedKey(table.KeyColumns[0], _))])],
            forkPoint,
            delimit);

    /// <summary>
    /// Build the derived table.
    /// </summary>
    /// <param name="table">The <see cref="OverlayTable"/>.</param>
    /// <param name="layers">The physical name of the table of each layer of the overlay, nearest first; <see langword="null"/> for a layer that has no table yet.</param>
    /// <param name="removed">The <see cref="OverlayRemovedKey"/> instances each layer removed, nearest layer first.</param>
    /// <param name="forkPoint">The fork point production is read at, for a branch of production.</param>
    /// <param name="delimit">Delimits an identifier with an optional schema, as the provider does.</param>
    /// <returns>The derived table, in parentheses.</returns>
    public static string DerivedTable(
        OverlayTable table,
        IReadOnlyList<string?> layers,
        IReadOnlyList<IReadOnlyCollection<OverlayRemovedKey>> removed,
        ulong? forkPoint,
        Func<string, string?, string> delimit)
    {
        var columns = string.Join(", ", table.Columns.Select(_ => $"{delimit(RowAlias, null)}.{delimit(_, null)}"));
        var selects = new List<string>();
        for (var layer = 0; layer < layers.Count; layer++)
        {
            if (layers[layer] is { } name)
            {
                selects.Add(Select(table, columns, delimit(name, table.Schema), Existing(layers.Take(layer)), RemovedBy(removed.Take(layer)), null, delimit));
            }
        }

        selects.Add(Select(table, columns, delimit(table.Name, table.Schema), Existing(layers), RemovedBy(removed), forkPoint, delimit));
        return $"({string.Join(" UNION ALL ", selects)})";
    }

    static string[] Existing(IEnumerable<string?> layers) => [.. layers.OfType<string>()];

    static OverlayRemovedKey[] RemovedBy(IEnumerable<IReadOnlyCollection<OverlayRemovedKey>> removed) => [.. removed.SelectMany(_ => _).Distinct()];

    static string Select(
        OverlayTable table,
        string columns,
        string source,
        IEnumerable<string> nearer,
        OverlayRemovedKey[] removed,
        ulong? forkPoint,
        Func<string, string?, string> delimit)
    {
        var row = delimit(RowAlias, null);
        var conditions = new List<string>();
        foreach (var layer in nearer)
        {
            var near = delimit(NearerAlias, null);
            var matches = string.Join(" AND ", table.KeyColumns.Select(_ => $"{near}.{delimit(_, null)} = {row}.{delimit(_, null)}"));
            conditions.Add($"NOT EXISTS (SELECT 1 FROM {delimit(layer, table.Schema)} AS {near} WHERE {matches})");
        }

        foreach (var keys in removed.GroupBy(_ => _.Column, StringComparer.Ordinal))
        {
            // A row without the column's value, such as one Chronicle has not stamped with its composite key yet, was not removed.
            var column = $"{row}.{delimit(keys.Key, null)}";
            conditions.Add($"({column} IS NULL OR {column} NOT IN ({string.Join(", ", keys.Select(_ => _.Value))}))");
        }

        if (forkPoint is { } fork)
        {
            var column = $"{row}.{delimit(LastHandledEventSequenceNumberColumn, null)}";
            conditions.Add($"({column} IS NULL OR {column} <= {Math.Min(fork, long.MaxValue)})");
        }

        var select = $"SELECT {columns} FROM {source} AS {row}";
        return conditions.Count > 0 ? $"{select} WHERE {string.Join(" AND ", conditions)}" : select;
    }
}
