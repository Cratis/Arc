// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.for_RehearsalServiceCollectionExtensions;

public class when_adding_a_rehearsal_with_a_reserved_name : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => new ServiceCollection().AddRehearsal("Production"));

    [Fact] void should_refuse_the_name() => _error.ShouldBeOfExactType<InvalidRehearsalName>();
}
