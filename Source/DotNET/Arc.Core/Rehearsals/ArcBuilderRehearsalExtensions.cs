// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Extension methods for declaring rehearsals with the <see cref="IArcBuilder"/>.
/// </summary>
public static class ArcBuilderRehearsalExtensions
{
    /// <summary>
    /// Declares a rehearsal: a stage inside the production deployment that an authorized caller can select per request.
    /// </summary>
    /// <param name="builder">The <see cref="IArcBuilder"/>.</param>
    /// <param name="name">The name of the rehearsal.</param>
    /// <param name="configure">Optional configuration of its description, availability preset and Chronicle settings.</param>
    /// <returns>The <see cref="IArcBuilder"/> for continuation.</returns>
    /// <example>
    /// <code>
    /// builder.WithRehearsal("Staging", r => r.Grants("Preview").Suspends("Payments/Settlement").Chronicle(c => c.AllowMerge()));
    /// </code>
    /// </example>
    /// <exception cref="InvalidRehearsalName">The name cannot name a rehearsal.</exception>
    /// <exception cref="DuplicateRehearsal">A rehearsal with the same name is already declared.</exception>
    public static IArcBuilder WithRehearsal(this IArcBuilder builder, string name, Action<RehearsalBuilder>? configure = null)
    {
        builder.Services.AddRehearsal(name, configure);
        return builder;
    }
}
