// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario;

public class when_a_command_key_resolver_supplies_the_key : Specification
{
    const string Key = "resolved-stock";
    static int _resolutions;
    static string? _validatorSaw;
    static bool _validatorRan;
    static string? _handlerSaw;
    static bool _handlerRan;
    CommandScenario<Borrow> _command;
    CommandResult _result;

    void Establish()
    {
        _resolutions = 0;
        _validatorSaw = null;
        _validatorRan = false;
        _handlerSaw = null;
        _handlerRan = false;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "borrower")], "test"));
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(principal);
        _command = new();
        _command.Services.AddSingleton(accessor);
        _command.Given.ForEventSource(Key).Events(new StockChanged2());
    }

    async Task Because() => _result = await _command.Execute(new(EventSourceId.New()), global::Xunit.TestContext.Current.CancellationToken);

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_resolve_once_for_the_validator_and_handler() => _resolutions.ShouldEqual(1);
    [Fact] void should_construct_the_validator_with_the_read_model() => _validatorSaw.ShouldEqual(Key);
    [Fact] void should_inject_the_read_model_into_handle() => _handlerSaw.ShouldEqual(Key);
    [Fact] void should_run_the_validator_and_handle() => (_validatorRan && _handlerRan).ShouldBeTrue();

    async Task Destroy() => await _command.DisposeAsync();

    [Command, Authorize(Roles = "borrower"), ReadProtection(ReadProtectionMode.On)]
    public record Borrow(EventSourceId Id)
    {
        public Borrowed2 Handle([ResolveKeyWith<StockKey>] Stock stock)
        {
            _handlerRan = true;
            _handlerSaw = stock?.Id;
            return new(true);
        }
    }

    public class BorrowValidator([ResolveKeyWith<StockKey>] Stock stock) : CommandValidator<Borrow>
    {
        public string? Saw { get; } = Record(stock);

        static string? Record(Stock stock)
        {
            _validatorRan = true;
            _validatorSaw = stock?.Id;
            return _validatorSaw;
        }
    }

    public sealed class StockKey : ICommandKeyResolver<Borrow>
    {
        public ValueTask<ReadModelKey?> Resolve(Borrow command, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _resolutions);
            return new((ReadModelKey?)new ReadModelKey(Key));
        }
    }

    [ReadModel, FromEvent<StockChanged2>]
    public record Stock([property: Key] string Id);

    [EventType]
    public record StockChanged2;

    [EventType]
    public record Borrowed2(bool Ok);
}
