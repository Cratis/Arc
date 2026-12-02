// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Chronicle.ReadModels.for_ChronicleParameterDependencyResolver;

/// <summary>
/// Verifies that separate reflection snapshots of a handler bind the same relationship.
/// </summary>
public class when_binding_a_chain_with_mixed_reflection_snapshots : given.a_chained_lookup
{
    ParameterInfo[] _parameters;
    object?[] _arguments;

    void Establish()
    {
        _parameters = typeof(Chain).GetMethod(nameof(Chain.Handle))!.GetParameters();

        // Reflect through the derived type to get distinct instances for the same declaration without a race.
        var inheritedParameters = typeof(Providing).GetMethod(nameof(Chain.Handle))!.GetParameters();
        _parameters[^1] = inheritedParameters[^1];
    }

    async Task Because() => _arguments = await Bind(_parameters);

    [Fact] void should_bind_all_models_in_their_original_slots() => _arguments.ShouldEqual([_third, _second, _first]);
}
