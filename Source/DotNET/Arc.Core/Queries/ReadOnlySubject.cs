// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;

namespace Cratis.Arc.Queries;

/// <summary>
/// An <see cref="ISubject{T}"/> that only passes on what its source emits, for an observable query that is computed from other observables and has nothing to push into.
/// </summary>
/// <typeparam name="T">The type of what is emitted.</typeparam>
/// <param name="source">The source.</param>
internal sealed class ReadOnlySubject<T>(IObservable<T> source) : ISubject<T>
{
    /// <inheritdoc/>
    public void OnCompleted() => throw new NotSupportedException("A query that is computed from other observables cannot be completed from outside.");

    /// <inheritdoc/>
    public void OnError(Exception error) => throw new NotSupportedException("A query that is computed from other observables cannot be failed from outside.");

    /// <inheritdoc/>
    public void OnNext(T value) => throw new NotSupportedException("A query that is computed from other observables cannot be pushed into.");

    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<T> observer) => source.Subscribe(observer);
}
