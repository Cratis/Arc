// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_CommandTransactionAppender.when_resolving_routing;

public class with_an_idempotency_key : given.a_definition_routed_command
{
    [Fact] async Task should_refuse_the_keyed_wrapper_instead_of_dropping_the_key()
    {
        var error = await Catch.Exception(() =>
        {
            CommandTransactionAppender.ResolveRouting(new("id", new object()) { IdempotencyKey = new IdempotencyKey("key") }, _context, _eventSources);
            return Task.CompletedTask;
        });
        error.ShouldBeOfExactType<IdempotentAppendsNotSupported>();
    }

    [Fact] async Task should_refuse_a_keyed_wrapper_returned_from_a_command()
    {
        await using var services = ServicesFor<SingleEventForEventSourceIdCommandResponseValueHandler>();
        var handler = Microsoft.Extensions.DependencyInjection.ActivatorUtilities.CreateInstance<SingleEventForEventSourceIdCommandResponseValueHandler>(services);
        var error = await Catch.Exception(() => handler.Handle(_context, new EventForEventSourceId("id", new object()) { IdempotencyKey = new IdempotencyKey("key") }));
        error.ShouldBeOfExactType<IdempotentAppendsNotSupported>();
        ShouldHaveNoEffects();
    }
}
