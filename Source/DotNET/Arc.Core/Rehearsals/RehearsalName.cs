// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the name of a rehearsal: a stage inside the production deployment to try things out in.
/// </summary>
/// <remarks>
/// A name starts with a letter, followed by up to 31 letters, digits or dashes. Names are unique without regard to case,
/// and <c>Production</c> and <c>Main</c> are reserved. The absence of a rehearsal is production.
/// </remarks>
/// <param name="Value">The name.</param>
public partial record RehearsalName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Gets the names that can never be a rehearsal.
    /// </summary>
    public static readonly IReadOnlyList<string> Reserved = ["Production", "Main"];

    /// <summary>
    /// Gets the lowercase form used in physical names, such as the <c>~staging</c> suffix of a collection.
    /// </summary>
    public string PhysicalName => Value.ToLowerInvariant();

    /// <summary>
    /// Implicitly converts a string to a <see cref="RehearsalName"/>.
    /// </summary>
    /// <param name="value">The name.</param>
    public static implicit operator RehearsalName(string value) => new(value);

    /// <summary>
    /// Determines whether a value is a valid rehearsal name.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true"/> if the value can name a rehearsal; otherwise <see langword="false"/>.</returns>
    public static bool IsValid(string? value) =>
        value is not null && Pattern().IsMatch(value) && !Reserved.Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether this name and another name the same rehearsal, without regard to case.
    /// </summary>
    /// <param name="other">The other name.</param>
    /// <returns><see langword="true"/> if they name the same rehearsal; otherwise <see langword="false"/>.</returns>
    public bool Matches(string? other) => string.Equals(Value, other, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9-]{0,31}\\z", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Pattern();
}
