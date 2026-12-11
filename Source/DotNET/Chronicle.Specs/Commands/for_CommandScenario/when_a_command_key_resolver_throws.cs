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

public class when_a_command_key_resolver_throws : Specification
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
        _command.Given.ForEventSource(Key).Events(new StockChanged3());
    }

    async Task Because() => _result = await _command.Execute(new(EventSourceId.New()), global::Xunit.TestContext.Current.CancellationToken);

    [Fact] void should_deny_the_command() => _result.IsAuthorized.ShouldBeFalse();
    [Fact] void should_not_run_handle() => _handlerRan.ShouldBeFalse();
    [Fact] void should_not_run_the_validator() => _validatorRan.ShouldBeFalse();
    [Fact] void should_not_disclose_the_failure() => System.Text.Json.JsonSerializer.Serialize(_result).ShouldNotContain("secret detail");

    async Task Destroy() => await _command.DisposeAsync();

    [Command, Authorize(Roles = "borrower"), ReadProtection(ReadProtectionMode.On)]
    public record Borrow(EventSourceId Id)
    {
        public Borrowed3 Handle([ResolveKeyWith<StockKey>] Stock stock)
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
            throw new InvalidOperationException("secret detail");
        }
    }

    [ReadModel, FromEvent<StockChanged3>]
    public record Stock([property: Key] string Id);

    [EventType]
    public record StockChanged3;

    [EventType]
    public record Borrowed3(bool Ok);
}
