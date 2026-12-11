// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Builds the <see cref="RehearsalChronicleSettings"/> of a rehearsal.
/// </summary>
public class RehearsalChronicleBuilder
{
    bool _allowMerge;

    /// <summary>
    /// Allows the events of the rehearsal to be merged into production. Merging deletes the rehearsal.
    /// </summary>
    /// <returns>The builder for continuation.</returns>
    public RehearsalChronicleBuilder AllowMerge()
    {
        _allowMerge = true;
        return this;
    }

    /// <summary>
    /// Builds the settings.
    /// </summary>
    /// <returns>The <see cref="RehearsalChronicleSettings"/>.</returns>
    internal RehearsalChronicleSettings Build() => new(_allowMerge);
}
