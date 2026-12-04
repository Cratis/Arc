// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.given;

public class an_observed_account_with_read_protection_on : an_observed_account
{
    protected readonly CommandScenario<ChangeProtectedObservedAccount> _commands = new();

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

    void Destroy() => _commands.Dispose();

    protected void AssertBalance(QueryResult result, decimal balance)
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
