// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// The exception that is thrown when a layer of a read model overlay names neither a rehearsal nor a branch.
/// </summary>
public class ReadModelOverlayLayerIsEmpty()
    : Exception("A layer of a read model overlay belongs to a rehearsal, a branch, or both; production is not a layer.");
