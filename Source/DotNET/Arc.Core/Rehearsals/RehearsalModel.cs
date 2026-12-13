// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents a declared rehearsal as tooling sees it.
/// </summary>
/// <param name="Name">The name of the rehearsal.</param>
/// <param name="Description">What the rehearsal is for.</param>
/// <param name="Grants">The audiences the rehearsal grants.</param>
/// <param name="Suspends">The part paths the rehearsal suspends.</param>
/// <param name="Access">Whether the caller may select the rehearsal: <c>selectable</c>, <c>not-available</c> (ask the operator) or <c>forbidden</c> (ask the application owner).</param>
public record RehearsalModel(string Name, string Description, IReadOnlyList<string> Grants, IReadOnlyList<string> Suspends, string Access)
{
    /// <summary>
    /// Creates the model of a declared rehearsal.
    /// </summary>
    /// <param name="definition">The <see cref="RehearsalDefinition"/>.</param>
    /// <param name="access">The <see cref="RehearsalAccess"/> of the caller.</param>
    /// <returns>The <see cref="RehearsalModel"/>.</returns>
    public static RehearsalModel From(RehearsalDefinition definition, RehearsalAccess access) =>
        new(definition.Name.Value, definition.Description, definition.Grants, definition.Suspends, access.ToWire());
}
