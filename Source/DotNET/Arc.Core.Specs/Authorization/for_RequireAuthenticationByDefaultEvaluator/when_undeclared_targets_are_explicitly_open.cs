// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_RequireAuthenticationByDefaultEvaluator;

[Collection("UsesCurrentDirectory")]
public class when_undeclared_targets_are_explicitly_open : given.an_arc_host_with_undeclared_targets
{
    bool _command;
    bool _query;

    protected override bool? RequireAuthenticationByDefault => false;

    async Task Because()
    {
        await ValidateAtStartup();
        _command = await Execute(new UndeclaredCommand());
        _query = await Perform(nameof(Model.Undeclared), _unauthenticated);
    }

    [Fact] void should_allow_the_undeclared_command() => _command.ShouldBeTrue();
    [Fact] void should_allow_the_undeclared_query() => _query.ShouldBeTrue();
    [Fact] void should_not_warn() => _warnings.ShouldBeEmpty();
}
