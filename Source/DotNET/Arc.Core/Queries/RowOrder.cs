// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Cratis.Arc.Queries;

/// <summary>
/// Orders the rows of a list that is sorted in memory, by the field a client asked for and then by the identity of the row.
/// </summary>
/// <typeparam name="T">The type of the rows.</typeparam>
internal sealed class RowOrder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
{
    readonly PropertyInfo? _field;
    readonly PropertyInfo? _identity;
    readonly SortDirection _direction;
    readonly KeyComparer _comparer;

    /// <summary>
    /// Initializes a new instance of the <see cref="RowOrder{T}"/> class.
    /// </summary>
    /// <param name="sorting">The sorting that was asked for.</param>
    /// <param name="textComparer">Optional way to order text.</param>
    internal RowOrder(Sorting sorting, IComparer<string>? textComparer)
    {
        _direction = sorting.Direction;
        _comparer = new(textComparer);
        _identity = ChangeSetComputor.FindIdentityProperty(typeof(T));
        _field = sorting == Sorting.None || string.IsNullOrEmpty(sorting.Field.Value)
            ? null
            : typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(property => string.Equals(property.Name, sorting.Field.Value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Orders the rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="paged">Whether a page of them is asked for, which needs the same order every time they are cut.</param>
    /// <returns>The rows in order.</returns>
    internal IEnumerable<T> Sorted(T[] rows, bool paged)
    {
        if (_field is null)
        {
            return paged && _identity is not null ? rows.OrderBy(row => KeyOf(_identity, row), _comparer) : rows;
        }

        var ordered = _direction == SortDirection.Descending
            ? rows.OrderByDescending(row => KeyOf(_field, row), _comparer)
            : rows.OrderBy(row => KeyOf(_field, row), _comparer);
        return _identity is null ? ordered : ordered.ThenBy(row => KeyOf(_identity, row), _comparer);
    }

    static object? KeyOf(PropertyInfo property, T row)
    {
        var value = property.GetValue(row);
        return value?.IsConcept() == true ? value.GetConceptValue() : value;
    }

    sealed class KeyComparer(IComparer<string>? text) : IComparer<object?>
    {
        public int Compare(object? x, object? y) => (x, y) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            (string one, string other) when text is not null => text.Compare(one, other),
            _ => Comparer<object>.Default.Compare(x, y)
        };
    }
}
