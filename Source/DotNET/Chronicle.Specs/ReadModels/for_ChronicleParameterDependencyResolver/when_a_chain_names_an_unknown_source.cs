// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.ReadModels.for_ChronicleParameterDependencyResolver;

/// <summary>
/// Verifies that an unknown sibling parameter is refused.
/// </summary>
public class when_a_chain_names_an_unknown_source : given.a_chained_lookup
{
    Exception? _failure;
    async Task Because() => _failure = await Catch.Exception(async () => await Bind(nameof(Chain.Unknown)));
    [Fact] void should_refuse_the_declaration() => _failure.ShouldBeOfExactType<InvalidLookUpBy>();
    [Fact] void should_name_the_source() => _failure!.Message.ShouldContain("unknown");
    [Fact] void should_not_acquire_models() => _reads.ShouldBeEmpty();
}
