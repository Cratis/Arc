// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents a declared screen opened as a dialog and the literal values bound to its keys at open time.
/// </summary>
/// <param name="Screen">The bare screen name or owner-qualified reference.</param>
/// <param name="Parameters">The literal bound to each key of the screen, by the key the screen's data is read by.</param>
public record ScreenDialogModel(string Screen, IReadOnlyDictionary<string, string> Parameters);
