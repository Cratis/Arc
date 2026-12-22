// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

sealed class delta_write_failure
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource _initialDelivery = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _recoveryDelivery = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal BehaviorSubject<IEnumerable<Item>> Items { get; } = new([new Item(1)]);

    internal static Task WriteAttempt(int attempt) => attempt == 2
        ? Task.FromException(new InvalidOperationException("The transport did not write the frame."))
        : Task.CompletedTask;

    internal static int[] AddedIds(QueryResult result) =>
        [.. (result.ChangeSet?.Added ?? []).Cast<JsonElement>().Select(item => item.GetProperty("id").GetInt32())];

    internal void ObserveDeliveries(IQueryHealthTracker healthTracker, string queryId) =>
        healthTracker.When(_ => _.RecordDataServed(Arg.Any<string>(), queryId)).Do(_ =>
        {
            if (!_initialDelivery.TrySetResult())
            {
                _recoveryDelivery.TrySetResult();
            }
        });

    internal async Task Emit(bool withKnownChanges = false)
    {
        await _initialDelivery.Task.WaitAsync(_deadline);
        Items.OnNext(CreateUpdate([new Item(1), new Item(2)], withKnownChanges));
        Items.OnNext(CreateUpdate([new Item(1), new Item(2), new Item(3)], withKnownChanges));
        await _recoveryDelivery.Task.WaitAsync(_deadline);
    }

    static IEnumerable<Item> CreateUpdate(Item[] items, bool withKnownChanges) => withKnownChanges
        ? new ObservedCollection<Item>(items, [new(CollectionChangeKind.Added, items[^1].Id)])
        : items;

    internal sealed record Item(int Id);
}
