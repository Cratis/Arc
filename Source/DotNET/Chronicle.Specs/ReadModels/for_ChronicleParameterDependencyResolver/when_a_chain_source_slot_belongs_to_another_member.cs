// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.ReadModels.for_ChronicleParameterDependencyResolver;

/// <summary>
/// Verifies that a different member cannot supply a chained relationship, even at the same position.
/// </summary>
public class when_a_chain_source_slot_belongs_to_another_member : given.a_chained_lookup
{
    ParameterInfo[] _parameters;
    Exception? _failure;

    void Establish()
    {
        _parameters = typeof(Chain).GetMethod(nameof(Chain.Required))!.GetParameters();
        _parameters[1] = typeof(Chain).GetMethod(nameof(Chain.Optional))!.GetParameters()[1];
    }

    async Task Because() => _failure = await Catch.Exception(async () => await Bind(_parameters));

    [Fact] void should_refuse_the_relationship() => _failure.ShouldBeOfExactType<InvalidLookUpBy>();
    [Fact] void should_not_acquire_the_target() => _reads.ShouldEqual(["first"]);
}
