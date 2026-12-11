// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Commands;
using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.ReadModels.for_CommandReadModelLookup;

public class when_a_key_resolver_is_mixed_with_another_lookup_form : given.a_caller_lookup
{
    void Because() => Refuse<MixedCommand>();

    [Fact] void should_reject_the_declaration_in_every_mode() => _exceptions.ShouldEachConformTo(exception => exception is InvalidLookUpBy);

    class MixedCommand
    {
        public void Handle([LookUpBy("Id"), ResolveKeyWith<Resolver>] Model model) { }
    }

    sealed class Resolver : ICommandKeyResolver<MixedCommand>
    {
        public ValueTask<Cratis.Chronicle.ReadModels.ReadModelKey?> Resolve(MixedCommand command, CancellationToken cancellationToken) => default;
    }
}
