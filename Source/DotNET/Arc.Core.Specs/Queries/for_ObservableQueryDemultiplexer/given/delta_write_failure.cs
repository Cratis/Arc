// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

sealed class delta_write_failure
{
    internal BehaviorSubject<IEnumerable<Item>> Items { get; } = new([new Item(1)]);

    internal static Task WriteAttempt(int attempt) => attempt == 2
        ? Task.FromException(new InvalidOperationException("The transport did not write the frame."))
        : Task.CompletedTask;

    internal static int[] AddedIds(QueryResult result) =>
        [.. (result.ChangeSet?.Added ?? []).Cast<JsonElement>().Select(item => item.GetProperty("id").GetInt32())];

    internal async Task Emit(Func<int, Task> waitForWriteAttempt)
    {
        await waitForWriteAttempt(1);
        Items.OnNext([new Item(1), new Item(2)]);
        await waitForWriteAttempt(2);
        Items.OnNext([new Item(1), new Item(2), new Item(3)]);
        await waitForWriteAttempt(3);
    }

    internal sealed record Item(int Id);
}
