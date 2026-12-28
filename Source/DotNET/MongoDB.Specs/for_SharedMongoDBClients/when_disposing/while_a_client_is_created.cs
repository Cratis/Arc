// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class while_a_client_is_created : given.shared_clients
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(30);
    readonly ManualResetEventSlim _release = new();
    IMongoClient _late;
    Task _creation;
    Exception _creationFailure;
    bool _disposedWhileCreating;

    async Task Establish()
    {
        _late = Substitute.For<IMongoClient>();
        var creating = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _creation = Task.Run(() => _creationFailure = Catch.Exception(() => _clients.Create(() =>
        {
            creating.SetResult();
            _release.Wait();
            return _late;
        })));
        await creating.Task.WaitAsync(_deadline);
    }

    async Task Because()
    {
        _disposedWhileCreating = await SpecTasks.CompletesWithin(Task.Run(_clients.Dispose), _deadline);
        _release.Set();
        await _creation.WaitAsync(_deadline);
    }

    [Fact] void should_not_wait_for_the_client() => _disposedWhileCreating.ShouldBeTrue();
    [Fact] void should_refuse_the_client() => _creationFailure.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_close_the_client() => _late.Received(1).Dispose();
}
