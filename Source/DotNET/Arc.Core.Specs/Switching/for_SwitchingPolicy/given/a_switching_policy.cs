// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Rehearsals;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching.for_SwitchingPolicy.given;

/// <summary>
/// A switching policy whose availability engine and authorization policies answer as a case says.
/// </summary>
public static class a_switching_policy
{
    public const string Policy = "RehearsalUsers";

    public static SwitchingPolicy With(bool available, bool authorized, string environment = "Production") =>
        With(available, authorized, environment, out _);

    public static SwitchingPolicy With(bool available, bool authorized, string environment, out IRehearsalAccessor rehearsals) =>
        With(principal => principal, _ => available, _ => authorized, environment, out rehearsals);

    public static SwitchingPolicy With(bool available, bool authorized, ArcOptions options, string environment = "Production") =>
        With(principal => principal, _ => available, _ => authorized, environment, out _, options);

    public static SwitchingPolicy WithPrincipals(ClaimsPrincipal selected, ClaimsPrincipal availableTo, ClaimsPrincipal authorizedFor) =>
        With(_ => selected, principal => ReferenceEquals(principal, availableTo), principal => ReferenceEquals(principal, authorizedFor), Environments.Production, out _);

    public static RehearsalDefinition Rehearsal(bool availability, bool policy, AvailabilityOverridePermission overrides = AvailabilityOverridePermission.None, bool overridesAvailability = false, bool overridesPolicy = false) =>
        new("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default)
        {
            Access = Gates(availability, policy),
            Overrides = new(overrides, Gates(overridesAvailability, overridesPolicy))
        };

    public static ClaimsPrincipal Caller(bool authenticated, string subject = "user") =>
        new(authenticated ? new ClaimsIdentity([new Claim("sub", subject)], "specs") : new ClaimsIdentity());

    public static ClaimsPrincipal CallerInRole(string role) =>
        new(new ClaimsIdentity([new Claim("sub", "user"), new Claim(ClaimTypes.Role, role)], "specs"));

    static SwitchingPolicy With(
        Func<ClaimsPrincipal?, ClaimsPrincipal?> selectPrincipal,
        Func<ClaimsPrincipal, bool> isAvailable,
        Func<ClaimsPrincipal, bool> isAuthorized,
        string environment,
        out IRehearsalAccessor rehearsals,
        ArcOptions? options = null)
    {
        var availability = Substitute.For<IRehearsalAvailability>();
        availability.IsAvailableTo(Arg.Any<ClaimsPrincipal>(), Arg.Any<IReadOnlyList<RehearsalAvailabilityGate>>(), Arg.Any<CancellationToken>())
            .Returns(call => isAvailable(call.Arg<ClaimsPrincipal>()));

        var resolution = Substitute.For<IAuthorizationPolicyResolution>();
        resolution.SelectPrincipal(Arg.Any<ClaimsPrincipal?>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call => selectPrincipal(call.Arg<ClaimsPrincipal?>()));
        resolution.IsAuthorized(Arg.Any<AuthorizationPolicyContext>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call => isAuthorized(call.Arg<AuthorizationPolicyContext>().Principal));
        var runtime = Substitute.For<IAuthorizationPolicyRuntime>();
        runtime.Resolve(Arg.Is<IReadOnlyList<AuthorizationRequirement>>(_ => _.Count == 1 && _[0].Policy == Policy), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>()).Returns(resolution);

        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IRehearsalAvailability)).Returns(availability);
        services.GetService(typeof(IAuthorizationPolicyRuntime)).Returns(runtime);
        if (options is not null)
        {
            services.GetService(typeof(IOptions<ArcOptions>)).Returns(Options.Create(options));
        }

        rehearsals = Substitute.For<IRehearsalAccessor>();
        rehearsals.Enter(Arg.Any<RehearsalDefinition?>()).Returns(Substitute.For<IDisposable>());
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(environment);
        return new SwitchingPolicy(services, rehearsals, NullLogger<SwitchingPolicy>.Instance, host);
    }

    static RehearsalGates Gates(bool availability, bool policy) =>
        new(availability ? [new Gate()] : [], policy ? Policy : null);

    sealed record Gate : RehearsalAvailabilityGate;
}
