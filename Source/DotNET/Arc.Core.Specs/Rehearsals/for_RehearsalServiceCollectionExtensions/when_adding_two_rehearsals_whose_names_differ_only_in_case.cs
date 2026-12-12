// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.for_RehearsalServiceCollectionExtensions;

public class when_adding_two_rehearsals_whose_names_differ_only_in_case : Specification
{
    IServiceCollection _services;
    Exception _error;

    void Establish() => _services = new ServiceCollection().AddRehearsal("Staging");

    void Because() => _error = Catch.Exception(() => _services.AddRehearsal("staging"));

    [Fact] void should_refuse_the_second_rehearsal() => _error.ShouldBeOfExactType<DuplicateRehearsal>();
}
