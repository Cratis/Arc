// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Cratis.Arc.Capabilities;

/// <summary>Holds request items that concurrent subscriptions on one connection can share.</summary>
/// <param name="items">The items to start with.</param>
/// <remarks>Reading a missing key gives <see langword="null"/>, as it does for the items ASP.NET Core creates.</remarks>
internal sealed class CapabilityRequestItems(IDictionary<object, object?> items) : IDictionary<object, object?>
{
    readonly ConcurrentDictionary<object, object?> _items = new(items);

    /// <inheritdoc/>
    public ICollection<object> Keys => _items.Keys;

    /// <inheritdoc/>
    public ICollection<object?> Values => _items.Values;

    /// <inheritdoc/>
    public int Count => _items.Count;

    /// <inheritdoc/>
    public bool IsReadOnly => false;

    /// <inheritdoc/>
    public object? this[object key]
    {
        get => _items.TryGetValue(key, out var value) ? value : null;
        set => _items[key] = value;
    }

    /// <inheritdoc/>
    public void Add(object key, object? value) => ((IDictionary<object, object?>)_items).Add(key, value);

    /// <inheritdoc/>
    public void Add(KeyValuePair<object, object?> item) => ((ICollection<KeyValuePair<object, object?>>)_items).Add(item);

    /// <inheritdoc/>
    public void Clear() => _items.Clear();

    /// <inheritdoc/>
    public bool Contains(KeyValuePair<object, object?> item) => ((ICollection<KeyValuePair<object, object?>>)_items).Contains(item);

    /// <inheritdoc/>
    public bool ContainsKey(object key) => _items.ContainsKey(key);

    /// <inheritdoc/>
    public void CopyTo(KeyValuePair<object, object?>[] array, int arrayIndex) => ((ICollection<KeyValuePair<object, object?>>)_items).CopyTo(array, arrayIndex);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<object, object?>> GetEnumerator() => _items.GetEnumerator();

    /// <inheritdoc/>
    public bool Remove(object key) => _items.TryRemove(key, out _);

    /// <inheritdoc/>
    public bool Remove(KeyValuePair<object, object?> item) => _items.TryRemove(item);

    /// <inheritdoc/>
    public bool TryGetValue(object key, [MaybeNullWhen(false)] out object? value) => _items.TryGetValue(key, out value);

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
