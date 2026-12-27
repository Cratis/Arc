// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization.for_RequireAuthenticationByDefaultEvaluator;

[Collection("UsesCurrentDirectory")]
public class when_authentication_is_required_by_default : given.an_arc_host_with_undeclared_targets
{
    static readonly ClaimsPrincipal _administrator = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "test"));
    static readonly ClaimsPrincipal _applicationMember = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Member")], "test"));

    bool[] _refused;
    bool[] _allowed;
    int _applicationBaselineRequirements;

    protected override bool? RequireAuthenticationByDefault => true;

    async Task Because()
    {
        await ValidateAtStartup();
        _refused =
        [
            await Execute(new UndeclaredCommand()),
            await Execute(new UndeclaredCommand(), _unauthenticated),
            await Perform(nameof(Model.Undeclared)),
            await Perform(nameof(Model.Undeclared), _unauthenticated),
            await Execute(new AdminCommand(), _member),
            await Execute(new ApplicationBaselineCommand(), _member)
        ];

        using (_execution.AsSystem())
        {
            _allowed = [await Execute(new UndeclaredCommand()), await Perform(nameof(Model.Undeclared))];
        }

        _allowed =
        [
            .. _allowed,
            await Execute(new UndeclaredCommand(), _member),
            await Perform(nameof(Model.Undeclared), _member),
            await Execute(new PublicCommand()),
            await Perform(nameof(Model.Public)),
            await Execute(new AdminCommand(), _administrator),
            await Execute(new ApplicationBaselineCommand(), _applicationMember)
        ];
        _applicationBaselineRequirements = _app.Services.GetRequiredService<AuthorizationDeclarations>().For(typeof(ApplicationBaselineCommand)).Requirements.Count;
    }

    [Fact] void should_refuse_missing_unauthenticated_and_wrong_role_callers() => _refused.ShouldEqual(new bool[6]);
    [Fact] void should_allow_authenticated_system_and_explicitly_anonymous_access() => _allowed.ShouldEqual(Enumerable.Repeat(true, 8).ToArray());
    [Fact] void should_add_to_the_baseline_of_the_application() => _applicationBaselineRequirements.ShouldEqual(2);
    [Fact] void should_warn_once_per_refused_undeclared_target() => _warnings.Count.ShouldEqual(2);
}
