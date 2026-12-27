// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the <see cref="IDatabaseColumnTypes"/> of SQLite.
/// </summary>
internal sealed class SqliteColumnTypes : IDatabaseColumnTypes
{
    /// <inheritdoc/>
    public string Bool => "INTEGER";

    /// <inheritdoc/>
    public string Guid => "BLOB";

    /// <inheritdoc/>
    public string DateTimeOffset => "TEXT";

    /// <inheritdoc/>
    public string Json => "text";

    /// <inheritdoc/>
    public string JsonProperty => "TEXT";

    /// <inheritdoc/>
    public string Point => "TEXT";

    /// <inheritdoc/>
    public string LineString => "TEXT";

    /// <inheritdoc/>
    public string Polygon => "TEXT";

    /// <inheritdoc/>
    public bool StoresGuidAsText => true;

    /// <inheritdoc/>
    public (string Type, string AnnotationKey, object AnnotationValue) AutoIncrement => ("INTEGER", "Sqlite:Autoincrement", true);

    /// <inheritdoc/>
    public string String(int? maxLength) => "TEXT";

    /// <inheritdoc/>
    public string Number(Type type) => type.Name switch
    {
        nameof(Single) => "REAL",
        nameof(Double) => "REAL",
        nameof(Decimal) => "REAL",
        _ => "INTEGER"
    };
}
