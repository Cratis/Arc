// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Represents an <see cref="IAsyncCursor{T}"/> over values already read, in one batch.
/// </summary>
/// <param name="values">The values.</param>
/// <typeparam name="T">The type of value.</typeparam>
public sealed class BufferedCursor<T>(IReadOnlyList<T> values) : IAsyncCursor<T>
{
    bool _onBatch;
    bool _done;

    /// <inheritdoc/>
    public IEnumerable<T> Current => _onBatch ? values : throw new InvalidOperationException("Call MoveNext before reading the current batch.");

    /// <inheritdoc/>
    public bool MoveNext(CancellationToken cancellationToken = default) => Advance();

    /// <inheritdoc/>
    public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Advance());

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    bool Advance()
    {
        _onBatch = !_done;
        _done = true;
        return _onBatch;
    }
}
