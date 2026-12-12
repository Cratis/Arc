// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Builds the <see cref="RehearsalDefinition"/> of a rehearsal.
/// </summary>
/// <param name="name">The name of the rehearsal.</param>
public class RehearsalBuilder(RehearsalName name)
{
    readonly List<string> _grants = [];
    readonly List<string> _suspends = [];
    readonly RehearsalChronicleBuilder _chronicle = new();
    string _description = string.Empty;

    /// <summary>
    /// Describes what the rehearsal is for.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Description(string description)
    {
        _description = description ?? string.Empty;
        return this;
    }

    /// <summary>
    /// Grants audiences to every caller in the rehearsal, on top of the real grants.
    /// </summary>
    /// <param name="audiences">The audiences to grant.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Grants(params string[] audiences)
    {
        _grants.AddRange(audiences.Where(_ => !string.IsNullOrWhiteSpace(_)).Select(_ => _.Trim()));
        return this;
    }

    /// <summary>
    /// Suspends modules, features or slices in the rehearsal. A suspension can never be overridden.
    /// </summary>
    /// <param name="partPaths">The part paths, separated by '/', for example <c>Payments/Settlement</c>.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Suspends(params string[] partPaths)
    {
        _suspends.AddRange(partPaths.Where(_ => !string.IsNullOrWhiteSpace(_)).Select(_ => _.Trim().Trim('/')));
        return this;
    }

    /// <summary>
    /// Configures how Chronicle treats the rehearsal.
    /// </summary>
    /// <param name="configure">The callback configuring the <see cref="RehearsalChronicleBuilder"/>.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Chronicle(Action<RehearsalChronicleBuilder> configure)
    {
        configure(_chronicle);
        return this;
    }

    /// <summary>
    /// Builds the definition.
    /// </summary>
    /// <returns>The <see cref="RehearsalDefinition"/>.</returns>
    internal RehearsalDefinition Build() => new(
        name,
        _description,
        [.. _grants.Distinct(StringComparer.Ordinal)],
        [.. _suspends.Distinct(StringComparer.Ordinal)],
        _chronicle.Build());
}
