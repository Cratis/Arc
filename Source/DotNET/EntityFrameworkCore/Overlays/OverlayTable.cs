// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Represents a table of a model as an overlay reads it.
/// </summary>
/// <param name="Name">The name production has for the table.</param>
/// <param name="Schema">The schema of the table, if any.</param>
/// <param name="Columns">The names of the columns the model maps.</param>
/// <param name="KeyColumns">The names of the primary key columns.</param>
/// <param name="KeyLiteral">Turns a canonical key into a SQL literal for the key column, or <see langword="null"/> for a composite key or a key that does not parse.</param>
public sealed record OverlayTable(
    string Name,
    string? Schema,
    IReadOnlyList<string> Columns,
    IReadOnlyList<string> KeyColumns,
    Func<string, string?> KeyLiteral)
{
    static readonly ConditionalWeakTable<IModel, IReadOnlyList<OverlayTable>> _tables = [];

    /// <summary>
    /// Get the tables of a model that have a primary key.
    /// </summary>
    /// <param name="model">The <see cref="IModel"/>.</param>
    /// <returns>The <see cref="OverlayTable"/> instances.</returns>
    /// <remarks>A table without a primary key cannot be overlaid; it is read from production.</remarks>
    public static IReadOnlyList<OverlayTable> For(IModel model) => _tables.GetValue(model, static _ => Build(_));

    static IReadOnlyList<OverlayTable> Build(IModel model) =>
    [
        .. model.GetRelationalModel().Tables
            .Where(table => table.PrimaryKey is not null)
            .Select(table => new OverlayTable(
                table.Name,
                table.Schema,
                [.. table.Columns.Select(_ => _.Name)],
                [.. table.PrimaryKey!.Columns.Select(_ => _.Name)],
                KeyLiteralFor(table)))
    ];

    static Func<string, string?> KeyLiteralFor(ITable table)
    {
        if (table.PrimaryKey!.Columns.Count != 1)
        {
            return _ => null;
        }

        var column = table.PrimaryKey.Columns[0];
        var property = column.PropertyMappings[0].Property;
        var mapping = property.GetRelationalTypeMapping();
        return key => Rehearsals.ReadModels.ReadModelOverlayKeys.Parse(key, property.ClrType) is { } value ? mapping.GenerateSqlLiteral(value) : null;
    }
}
