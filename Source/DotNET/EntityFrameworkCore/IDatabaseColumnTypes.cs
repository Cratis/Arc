// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore;

#pragma warning disable CA1716, CA1720 // Identifier contains type name or keyword

/// <summary>
/// Defines the column types of one database provider, for migrations and for the model.
/// </summary>
public interface IDatabaseColumnTypes
{
    /// <summary>
    /// Gets the column type for a boolean.
    /// </summary>
    string Bool { get; }

    /// <summary>
    /// Gets the column type for a <see cref="System.Guid"/>.
    /// </summary>
    string Guid { get; }

    /// <summary>
    /// Gets the column type for a <see cref="System.DateTimeOffset"/>.
    /// </summary>
    string DateTimeOffset { get; }

    /// <summary>
    /// Gets the column type for JSON in migrations.
    /// </summary>
    string Json { get; }

    /// <summary>
    /// Gets the column type for a JSON property in the model.
    /// </summary>
    string JsonProperty { get; }

    /// <summary>
    /// Gets the column type for a point.
    /// </summary>
    string Point { get; }

    /// <summary>
    /// Gets the column type for a line string.
    /// </summary>
    string LineString { get; }

    /// <summary>
    /// Gets the column type for a polygon.
    /// </summary>
    string Polygon { get; }

    /// <summary>
    /// Gets a value indicating whether a <see cref="System.Guid"/> property is converted to text in the model.
    /// </summary>
    bool StoresGuidAsText { get; }

    /// <summary>
    /// Gets the column type and the annotation of an auto increment column.
    /// </summary>
    (string Type, string AnnotationKey, object AnnotationValue) AutoIncrement { get; }

    /// <summary>
    /// Gets the column type for a string.
    /// </summary>
    /// <param name="maxLength">The maximum length, or <see langword="null"/> when unbounded.</param>
    /// <returns>The column type.</returns>
    string String(int? maxLength);

    /// <summary>
    /// Gets the column type for a number.
    /// </summary>
    /// <param name="type">The CLR type of the number.</param>
    /// <returns>The column type.</returns>
    string Number(Type type);
}
