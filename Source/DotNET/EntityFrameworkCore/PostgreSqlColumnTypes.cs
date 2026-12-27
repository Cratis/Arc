// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the <see cref="IDatabaseColumnTypes"/> of PostgreSQL.
/// </summary>
internal sealed class PostgreSqlColumnTypes : IDatabaseColumnTypes
{
    /// <inheritdoc/>
    public string Bool => "BOOLEAN";

    /// <inheritdoc/>
    public string Guid => "UUID";

    /// <inheritdoc/>
    public string DateTimeOffset => "TIMESTAMPTZ";

    /// <inheritdoc/>
    public string Json => "jsonb";

    /// <inheritdoc/>
    public string JsonProperty => "jsonb";

    /// <inheritdoc/>
    public string Point => "geometry(Point, 4326)";

    /// <inheritdoc/>
    public string LineString => "geometry(LineString, 4326)";

    /// <inheritdoc/>
    public string Polygon => "geometry(Polygon, 4326)";

    /// <inheritdoc/>
    public bool StoresGuidAsText => false;

    /// <inheritdoc/>
    public (string Type, string AnnotationKey, object AnnotationValue) AutoIncrement =>
        ("INTEGER", "Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

    /// <inheritdoc/>
    public string String(int? maxLength) => maxLength.HasValue ? $"VARCHAR({maxLength})" : "TEXT";

    /// <inheritdoc/>
    public string Number(Type type) => type.Name switch
    {
        nameof(Char) => "SMALLINT",
        nameof(Byte) => "SMALLINT",
        nameof(SByte) => "SMALLINT",
        nameof(Int16) => "SMALLINT",
        nameof(UInt16) => "INTEGER",
        nameof(Int32) => "INTEGER",
        nameof(UInt32) => "BIGINT",
        nameof(Int64) => "BIGINT",
        nameof(UInt64) => "NUMERIC(20,0)",
        nameof(Single) => "REAL",
        nameof(Double) => "DOUBLE PRECISION",
        nameof(Decimal) => "DECIMAL",
        _ => "INTEGER"
    };
}
