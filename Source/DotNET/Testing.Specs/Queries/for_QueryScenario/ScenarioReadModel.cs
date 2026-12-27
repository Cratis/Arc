// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.ModelBound;

namespace Cratis.Arc.Testing.for_QueryScenario;

[ReadModel]
public record ScenarioReadModel(string Name)
{
    public static ScenarioReadModel Undeclared() => new("Undeclared");

    [AllowAnonymous]
    public static ScenarioReadModel All() => new("All");

    [AllowAnonymous]
    public static ScenarioReadModel ByName(ScenarioName name) => new(name.Value);

    [Authorize(Policy = "CanRead")]
    public static ScenarioReadModel Restricted(ScenarioName name) => new(name.Value);

    [Authorize(Roles = "Administrator")]
    public static ScenarioReadModel RoleRestricted() => new("Allowed by role");

    [Authorize(Policy = "CanRead")]
    public static ScenarioReadModel Scoped(TrackedQueryScope scope) => new(scope.Disposed ? "Disposed too early" : "In scope");

    [Authorize(Policy = "CanRead", AuthenticationSchemes = "TestScheme")]
    public static ScenarioReadModel SchemeRestricted() => new("Should not run");

    public static int StreamInvocations;

    [AllowAnonymous]
    public static ISubject<ScenarioReadModel> Stream()
    {
        Interlocked.Increment(ref StreamInvocations);
        return new Subject<ScenarioReadModel>();
    }

    [AllowAnonymous]
    public static async IAsyncEnumerable<ScenarioReadModel> AsyncStream()
    {
        Interlocked.Increment(ref StreamInvocations);
        await Task.CompletedTask;
        yield return new("First");
        yield return new("Second");
    }

    public static int RejectedStreamInvocations;

    [AllowAnonymous]
    public static async IAsyncEnumerable<ScenarioReadModel> RejectedAsyncStream()
    {
        Interlocked.Increment(ref RejectedStreamInvocations);
        await Task.CompletedTask;
        yield return new("Rejected");
    }

    [Authorize(Policy = "CanRead")]
    public static IEnumerable<ScenarioReadModel> Lazy(TrackedQueryScope scope)
    {
        return Enumerate();

        IEnumerable<ScenarioReadModel> Enumerate()
        {
            yield return new ScenarioReadModel(scope.Disposed ? "Disposed too early" : "In scope");
        }
    }
}
