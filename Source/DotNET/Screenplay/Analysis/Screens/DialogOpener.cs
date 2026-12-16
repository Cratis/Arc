// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Screens;

/// <summary>
/// Represents a proven <c>useDialog(Component)</c> opener call.
/// </summary>
/// <param name="Component">The identifier passed to <c>useDialog</c>.</param>
/// <param name="Binding">The component's import, or null when it is not imported.</param>
/// <param name="Literals">The literal props the opener passes, empty for none, or null when a prop is not a plain literal.</param>
internal sealed record DialogOpener(string Component, ScreenImportBinding? Binding, IReadOnlyDictionary<string, string>? Literals);
