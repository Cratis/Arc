// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class with_a_client_that_never_closes : given.shared_clients
{
    readonly ManualResetEventSlim _release = new();
    Task _disposal;

    void Establish() => _first.When(_ => _.Dispose()).Do(_ => _release.Wait());

    async Task Because()
    {
        _disposal = Task.Run(_clients.Dispose);
        await SpecTasks.CompletesWithin(_disposal, TimeSpan.FromSeconds(30));
    }

    [Fact] void should_continue_without_the_client() => _disposal.IsCompletedSuccessfully.ShouldBeTrue();
    [Fact] void should_close_the_other_client() => _second.Received(1).Dispose();

    void Destroy() => _release.Set();
}
