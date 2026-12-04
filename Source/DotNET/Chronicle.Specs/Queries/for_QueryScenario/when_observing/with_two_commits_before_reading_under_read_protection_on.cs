// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_observing;

public class with_two_commits_before_reading_under_read_protection_on : given.an_observed_account_with_read_protection_on
{
    QueryResult _first = default!;
    QueryResult _second = default!;

    async Task Because()
    {
        (await _commands.Execute(new ChangeProtectedObservedAccount(_id, 42m))).IsSuccess.ShouldBeTrue();
        (await _commands.Execute(new ChangeProtectedObservedAccount(_id, 50m))).IsSuccess.ShouldBeTrue();
        _first = await _observation.Next();
        _second = await _observation.Next();
    }

    [Fact] void should_emit_the_first_update() => AssertBalance(_first, 42m);
    [Fact] void should_emit_the_second_update() => AssertBalance(_second, 50m);
}
