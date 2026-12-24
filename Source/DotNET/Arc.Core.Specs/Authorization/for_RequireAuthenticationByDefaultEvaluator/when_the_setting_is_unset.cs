// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_RequireAuthenticationByDefaultEvaluator;

[Collection("UsesCurrentDirectory")]
public class when_the_setting_is_unset : given.an_arc_host_with_undeclared_targets
{
    bool _command;
    bool _query;
    string[] _startup;
    string[] _authenticated;
    string[] _unauthenticatedRuns;

    protected override bool? RequireAuthenticationByDefault => null;

    async Task Because()
    {
        await ValidateAtStartup();
        _startup = [.. _warnings];
        _warnings.Clear();

        await Execute(new UndeclaredCommand(), _member);
        await Execute(new PublicCommand());
        await Execute(new AdminCommand());
        using (_execution.AsSystem())
        {
            await Execute(new UndeclaredCommand());
        }

        _authenticated = [.. _warnings];

        _command = await Execute(new UndeclaredCommand());
        await Execute(new UndeclaredCommand(), _unauthenticated);
        _query = await Perform(nameof(Model.Undeclared));
        await Perform(nameof(Model.Undeclared));
        _unauthenticatedRuns = [.. _warnings];
    }

    [Fact] void should_warn_once_at_startup() => _startup.Length.ShouldEqual(1);
    [Fact] void should_name_the_undeclared_command() => _startup[0].ShouldContain(nameof(UndeclaredCommand));
    [Fact] void should_name_the_undeclared_query() => _startup[0].ShouldContain($"{nameof(Model)}.{nameof(Model.Undeclared)}");
    [Fact] void should_name_only_the_undeclared_targets() => _startup[0].ShouldContain("2 commands and queries");
    [Fact] void should_name_the_setting() => _startup[0].ShouldContain("Cratis:Arc:RequireAuthenticationByDefault");
    [Fact] void should_allow_the_undeclared_command() => _command.ShouldBeTrue();
    [Fact] void should_allow_the_undeclared_query() => _query.ShouldBeTrue();
    [Fact] void should_not_warn_for_authenticated_declared_or_refused_runs() => _authenticated.ShouldBeEmpty();
    [Fact] void should_warn_once_for_each_undeclared_target() => _unauthenticatedRuns.Length.ShouldEqual(2);
}
