// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Defines where the read model instances a rehearsal or branch removed are recorded, for read models in a relational
/// database.
/// </summary>
/// <remarks>
/// A rehearsal or branch that removes an instance it sees through from production records a tombstone for it, so the
/// instance stays hidden. Register another implementation to read them from somewhere else.
/// </remarks>
public interface IEntityFrameworkCoreReadModelTombstones
{
    /// <summary>
    /// Get the canonical keys of the instances a layer removed from a table.
    /// </summary>
    /// <param name="readModels">The open <see cref="DbConnection"/> to the read model database.</param>
    /// <param name="layer">The <see cref="ReadModelOverlayLayer"/> of the rehearsal or branch.</param>
    /// <param name="table">The name production has for the table.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The canonical keys: the key as invariant text, such as a lowercase GUID.</returns>
    Task<IReadOnlyCollection<string>> GetRemoved(DbConnection readModels, ReadModelOverlayLayer layer, string table, CancellationToken cancellationToken = default);
}
