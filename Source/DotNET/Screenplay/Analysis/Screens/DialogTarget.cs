// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Screens;

/// <summary>
/// Represents a declared screen a dialog opener resolves to.
/// </summary>
/// <param name="Screen">The bare screen name or owner-qualified reference.</param>
/// <param name="Keys">The keys the screen's data is read by, one per data binding that has a key.</param>
public sealed record DialogTarget(string Screen, IReadOnlyList<string> Keys);
