// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Queries;
using Cratis.Strings;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// Represents a set that is aware of <see cref="QueryContext"/>.
/// </summary>
/// <remarks>This list is not mutated in a thread-safe way.</remarks>
/// <typeparam name="TEntity">The type of the entity.</typeparam>
internal sealed class QueryContextAwareSet<[DynamicallyAccessedMembers(EntityTypeMembers.Required)] TEntity> : IEnumerable<TEntity>
{
    readonly IEqualityComparer _idEqualityComparer;
    readonly Func<TEntity, object> _getId;
    LinkedList<(object Id, TEntity Entity)> _items = new();
    QueryContext? _queryContext;
    int? _maxSize;
    Func<TEntity, object?> _getSortingField = _ => null;
    IComparer _sortingFieldComparer = Comparer<object>.Default;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryContextAwareSet{TEntity}"/> class.
    /// </summary>
    /// <param name="queryContext">The query context.</param>
    /// <param name="idProperty">The EF Core identity property.</param>
    public QueryContextAwareSet(QueryContext queryContext, IProperty idProperty)
        : this(queryContext, idProperty.ClrType, GetIdGetter(idProperty))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryContextAwareSet{TEntity}"/> class.
    /// </summary>
    /// <param name="queryContext">The query context.</param>
    /// <remarks>Primarily used for testing.</remarks>
    public QueryContextAwareSet(QueryContext queryContext)
        : this(queryContext, typeof(TEntity).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public)!)
    {
    }

    QueryContextAwareSet(QueryContext queryContext, PropertyInfo idProperty)
        : this(queryContext, idProperty.PropertyType, entity => idProperty.GetValue(entity))
    {
    }

    QueryContextAwareSet(QueryContext queryContext, Type idType, Func<TEntity, object?> getId)
    {
        _idEqualityComparer = IdEqualityComparerFor(idType);
        ArgumentNullException.ThrowIfNull(_idEqualityComparer);
        _getId = entity =>
        {
            var id = getId(entity);
            ArgumentNullException.ThrowIfNull(id);
            return id;
        };
        Initialize(queryContext);
    }

    /// <summary>
    /// Adds item to the set.
    /// </summary>
    /// <param name="item">The item to add.</param>
    /// <returns>True if added new item or changed stored item, false if not.</returns>
    public bool Add(TEntity item)
    {
        var value = (_getId(item), item);
        if (TryReplaceSameItem(value))
        {
            return true;
        }

        if (HasRoom())
        {
            AddWhenNotFull(value);
            return true;
        }
        return AddWhenFull(value);
    }

    /// <summary>
    /// Initializes the set from the query result.
    /// </summary>
    /// <param name="entities">The entities to initialize with.</param>
    public void InitializeWithEntities(IEnumerable<TEntity> entities)
    {
        foreach (var entity in entities)
        {
            _items.AddLast((_getId(entity), entity));
        }
    }

    /// <summary>
    /// Removes the entity with the given id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>True if removed an item, false if not.</returns>
    public bool Remove(object id)
    {
        var node = _items.First;
        while (node is not null)
        {
            if (_idEqualityComparer.Equals(node.Value.Id, id))
            {
                _items.Remove(node);
                return true;
            }
            node = node.Next;
        }
        return false;
    }

    /// <summary>
    /// Clears all items from the set and reinitializes with new entities.
    /// </summary>
    /// <param name="entities">The entities to reinitialize with.</param>
    public void ReinitializeWithEntities(IEnumerable<TEntity> entities)
    {
        _items.Clear();
        InitializeWithEntities(entities);
    }

    /// <inheritdoc/>
    public IEnumerator<TEntity> GetEnumerator() => _items.Select(node => node.Entity).GetEnumerator();

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    static Func<TEntity, object?> GetIdGetter(IProperty idProperty)
    {
        var getter = idProperty.GetGetter();
        return entity => getter.GetClrValue(entity);
    }

    static IEqualityComparer IdEqualityComparerFor(Type idType)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            return QueryableKeyTypes.For(typeof(TEntity), idType).EqualityComparer;
        }

        return IdEqualityComparerThroughReflection(idType);
    }

    static IComparer SortingFieldComparerFor(Type sortingFieldType)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            return QueryableKeyTypes.For(typeof(TEntity), sortingFieldType).Comparer;
        }

        return SortingFieldComparerThroughReflection(sortingFieldType);
    }

    [RequiresDynamicCode("Closes EqualityComparer<T> over an id type only known at runtime.")]
    static IEqualityComparer IdEqualityComparerThroughReflection(Type idType) =>
        (typeof(EqualityComparer<>)
            .MakeGenericType(idType)
            .GetProperty(nameof(EqualityComparer<object>.Default), BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null)
        as IEqualityComparer)!;

    [RequiresDynamicCode("Closes Comparer<T> over a property type only known at runtime.")]
    static IComparer SortingFieldComparerThroughReflection(Type sortingFieldType) =>
        (typeof(Comparer<>)
            .MakeGenericType(sortingFieldType)
            .GetProperty(nameof(Comparer<object>.Default), BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null)
        as IComparer)!;

    void Initialize(QueryContext newQueryContext)
    {
        var oldQueryContext = _queryContext;
        _queryContext = newQueryContext;
        _maxSize = null;
        if (_queryContext.Paging.IsPaged)
        {
            // Clamp a non-positive (out-of-range) page size to a minimum of one item rather than throwing: a
            // malformed or hostile page size must degrade to a valid page instead of surfacing a server error.
            _maxSize = Math.Max(1, _queryContext.Paging.Size);
        }

        var createNewStorage = oldQueryContext?.Paging.IsPaged == true && _maxSize < oldQueryContext.Paging.Size;
        if (oldQueryContext is not null && oldQueryContext.Sorting != Sorting.None &&
            (newQueryContext.Sorting.Direction != oldQueryContext.Sorting.Direction || newQueryContext.Sorting.Field != oldQueryContext.Sorting.Field))
        {
            createNewStorage = true;
        }

        _sortingFieldComparer = Comparer<object>.Default;

        if (SortingIsEnabled())
        {
            // An unknown sort field is ignored rather than throwing: throwing would surface as a server error and
            // leak the read model type name for hostile or malformed input. The set keeps insertion order instead.
            var sortingFieldProperty = typeof(TEntity).GetProperty(_queryContext.Sorting.Field.Value.ToPascalCase(), BindingFlags.Instance | BindingFlags.Public);
            if (sortingFieldProperty is not null)
            {
                _sortingFieldComparer = SortingFieldComparerFor(sortingFieldProperty.PropertyType);
                _getSortingField = entity =>
                {
                    try
                    {
                        return sortingFieldProperty.GetValue(entity);
                    }
                    catch (Exception)
                    {
                        return null;
                    }
                };
            }
        }

        if (_items is null || createNewStorage)
        {
            _items = new();
        }
    }

    bool TryReplaceSameItem((object Id, TEntity Item) value)
    {
        var node = _items.First;
        while (node is not null && !_idEqualityComparer.Equals(node.Value.Id, value.Id))
        {
            node = node.Next;
        }
        if (node is null)
        {
            return false;
        }
        if (!SortingIsEnabled() || CompareSortingFields(value.Item, node.Value.Entity) == 0)
        {
            node.Value = value;
            return true;
        }

        // A changed key must beat the old boundary of a full page, just like a new item.
        var fitsOnPage = HasRoom() || ShouldAddBeforeNode(_items.Last!, value);
        _items.Remove(node);
        if (fitsOnPage)
        {
            AddWhenNotFull(value);
        }
        return true;
    }

    void AddWhenNotFull((object Id, TEntity Item) value)
    {
        var node = _items.First;
        if (node is null)
        {
            _items.AddFirst(value);
            return;
        }

        if (ShouldAddBeforeNode(node, value))
        {
            _items.AddFirst(value);
            return;
        }
        while (node.Next is not null)
        {
            if (!SortingIsEnabled())
            {
                node = node.Next;
            }
            else
            {
                if (ShouldAddBeforeNode(node.Next, value))
                {
                    _items.AddAfter(node, value);
                    return;
                }
                node = node.Next;
            }
        }
        _items.AddAfter(node, value);
    }

    bool AddWhenFull((object Id, TEntity Item) value)
    {
        if (!SortingIsEnabled())
        {
            return false;
        }
        var node = _items.First!;
        if (ShouldAddBeforeNode(node, value))
        {
            _items.RemoveLast();
            _items.AddFirst(value);
            return true;
        }
        while (node.Next is not null)
        {
            if (ShouldAddBeforeNode(node.Next, value))
            {
                _items.RemoveLast();
                _items.AddAfter(node, value);
                return true;
            }
            node = node.Next;
        }

        return false;
    }

    bool ShouldAddBeforeNode(LinkedListNode<(object Id, TEntity Entity)> node, (object Id, TEntity Entity) value)
    {
        var comparison = CompareSortingFields(value.Entity, node.Value.Entity);
        comparison = _queryContext!.Sorting.Direction is SortDirection.Descending ? comparison * -1 : comparison;
        return comparison < 0;
    }

    int CompareSortingFields(TEntity left, TEntity right) =>
        _sortingFieldComparer.Compare(_getSortingField(left), _getSortingField(right));

    bool HasRoom() => _maxSize is null || _items.Count < _maxSize;

    bool SortingIsEnabled() => _queryContext?.Sorting != Sorting.None;
}
