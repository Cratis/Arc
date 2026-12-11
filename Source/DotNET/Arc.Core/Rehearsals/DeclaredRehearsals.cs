// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the <see cref="IRehearsals"/> registered with <c>AddRehearsal</c> and <c>WithRehearsal</c>.
/// </summary>
[IgnoreConvention]
public class DeclaredRehearsals : IRehearsals
{
    readonly Dictionary<string, RehearsalDefinition> _byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="DeclaredRehearsals"/> class.
    /// </summary>
    /// <param name="definitions">The declared rehearsals.</param>
    /// <exception cref="DuplicateRehearsal">Two rehearsals have the same name.</exception>
    public DeclaredRehearsals(IEnumerable<RehearsalDefinition> definitions)
    {
        foreach (var definition in definitions)
        {
            if (!_byName.TryAdd(definition.Name.Value, definition))
            {
                throw new DuplicateRehearsal(definition.Name);
            }
        }

        All = [.. _byName.Values.OrderBy(_ => _.Name.Value, StringComparer.Ordinal)];
    }

    /// <inheritdoc/>
    public IReadOnlyList<RehearsalDefinition> All { get; }

    /// <inheritdoc/>
    public bool TryGet(string? name, [NotNullWhen(true)] out RehearsalDefinition? rehearsal)
    {
        rehearsal = null;
        return name is not null && _byName.TryGetValue(name, out rehearsal);
    }
}
