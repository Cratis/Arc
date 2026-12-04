// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_observing;

public class with_read_protection_on : given.an_observed_account
{
    readonly CommandScenario<ChangeProtectedObservedAccount> _commands = new();
    QueryResult _first = default!;
    QueryResult _second = default!;

    async Task Establish()
    {
        foreach (var resource in _scenario.Context.Values.Distinct().OfType<IDisposable>())
        {
            resource.Dispose();
        }
        _scenario.Context.Clear();
        _scenario.Services.Clear();
        foreach (var service in _commands.Services)
        {
            _scenario.Services.Add(service);
        }
        foreach (var (key, value) in _commands.Context)
        {
            _scenario.Context[key] = value;
        }
        _scenario.Given.ForEventSource(_id).Events(new ObservedAccountChanged(10m));
        _observation = await _scenario.Observe(nameof(ObservedAccount.All));
        _observation.Initial.IsSuccess.ShouldBeTrue();
    }

    async Task Because()
    {
        (await _commands.Execute(new ChangeProtectedObservedAccount(_id, 42m))).IsSuccess.ShouldBeTrue();
        _first = await _observation.Next();
        (await _commands.Execute(new ChangeProtectedObservedAccount(_id, 50m))).IsSuccess.ShouldBeTrue();
        _second = await _observation.Next();
    }

    [Fact] void should_emit_the_first_update() => AssertBalance(_first, 42m);
    [Fact] void should_emit_the_second_update() => AssertBalance(_second, 50m);

    void Destroy() => _commands.Dispose();

    void AssertBalance(QueryResult result, decimal balance)
    {
        Assert.True(result.IsSuccess, string.Join("; ", result.ExceptionMessages));
        ((IEnumerable<ObservedAccount>)result.Data).ShouldContainOnly(new ObservedAccount(_id.Value, balance));
    }

    [Command]
    [AllowAnonymous]
    [ReadProtection(ReadProtectionMode.On)]
    public record ChangeProtectedObservedAccount(EventSourceId Id, decimal Balance)
    {
        public ObservedAccountChanged Handle() => new(Balance);
    }
}
