// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Represents a read model instance a layer of an overlay removed, as the column that identifies it and its value.
/// </summary>
/// <param name="Column">The name of the column the instance is identified by: the key column, or
/// <see cref="OverlaySql.CompositeKeyColumn"/> for an instance with a composite key.</param>
/// <param name="Value">The SQL literal of the value, for the column.</param>
public sealed record OverlayRemovedKey(string Column, string Value);
