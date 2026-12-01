// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace Cratis.Arc.Queries;

/// <summary>
/// Exposes health updates as a subject that subscribes to its source only while an observer is connected.
/// </summary>
static class QueryHealthSubject
{
    /// <summary>
    /// Creates a subject where each subscription owns its own subscription to the source.
    /// </summary>
    /// <typeparam name="T">The health snapshot type.</typeparam>
    /// <param name="source">The source of snapshots.</param>
    /// <returns>A subject whose observers detach from <paramref name="source"/> when their subscription is disposed.</returns>
    /// <remarks>
    /// Values pushed through the subject itself are delivered to its current observers only.
    /// </remarks>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The subject holds only its observers, and each observer is removed when its subscription is disposed.")]
    internal static ISubject<T> Create<T>(IObservable<T> source)
    {
        var local = new Subject<T>();
        return Subject.Create<T>(local, Observable.Create<T>(observer =>
        {
            var synchronized = Observer.Synchronize(observer);
            return new CompositeDisposable(source.Subscribe(synchronized), local.Subscribe(synchronized));
        }));
    }
}
