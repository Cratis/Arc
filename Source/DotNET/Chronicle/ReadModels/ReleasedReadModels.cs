// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Arc.Chronicle.ReadModels;

/// <summary>
/// Remembers the read model instances whose protected values a query has already released, so that <see cref="ReadModelInterceptor{TReadModel}"/>
/// does not release them a second time when they are served.
/// </summary>
/// <remarks>
/// Releasing is decrypting, and a value that is already readable is not a value to decrypt. Instances are remembered by reference and not kept alive by it.
/// </remarks>
internal static class ReleasedReadModels
{
    static readonly ConditionalWeakTable<object, object> _released = new();
    static readonly object _marker = new();

    /// <summary>
    /// Remembers an instance as released.
    /// </summary>
    /// <param name="instance">The released instance.</param>
    internal static void Remember(object instance) => _released.TryAdd(instance, _marker);

    /// <summary>
    /// Gets whether an instance was released by a query.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>True when it was remembered as released.</returns>
    internal static bool Holds(object instance) => _released.TryGetValue(instance, out _);
}
