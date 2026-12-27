// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents the <see cref="IDatabaseColumnTypes"/> of SQL Server.
/// </summary>
internal sealed class SqlServerColumnTypes : IDatabaseColumnTypes
{
    /// <inheritdoc/>
    public string Bool => "BIT";

    /// <inheritdoc/>
    public string Guid => "UNIQUEIDENTIFIER";

    /// <inheritdoc/>
    public string DateTimeOffset => "DATETIMEOFFSET";

    /// <inheritdoc/>
    public string Json => "nvarchar(max)";

    /// <inheritdoc/>
    public string JsonProperty => "nvarchar(max)";

    /// <inheritdoc/>
    public string Point => "geography";

    /// <inheritdoc/>
    public string LineString => "geography";

    /// <inheritdoc/>
    public string Polygon => "geography";

    /// <inheritdoc/>
    public bool StoresGuidAsText => false;

    /// <inheritdoc/>
    public (string Type, string AnnotationKey, object AnnotationValue) AutoIncrement =>
        ("BIGINT", "SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

    /// <inheritdoc/>
    public string String(int? maxLength) => maxLength.HasValue ? $"NVARCHAR({maxLength})" : "NVARCHAR(MAX)";

    /// <inheritdoc/>
    public string Number(Type type) => type.Name switch
    {
        nameof(Char) => "SMALLINT",
        nameof(Byte) => "TINYINT",
        nameof(SByte) => "SMALLINT",
        nameof(Int16) => "SMALLINT",
        nameof(UInt16) => "INT",
        nameof(Int32) => "INT",
        nameof(UInt32) => "BIGINT",
        nameof(Int64) => "BIGINT",
        nameof(UInt64) => "DECIMAL(20,0)",
        nameof(Single) => "REAL",
        nameof(Double) => "FLOAT",
        nameof(Decimal) => "DECIMAL(18,2)",
        _ => "INT"
    };
}
