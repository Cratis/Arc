// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// An argument of the constructor of a published public event.
/// </summary>
/// <param name="Property">The name of the property of the public event the argument fills in.</param>
/// <param name="Kind">The form the argument takes.</param>
/// <param name="Text">The property of the source event for <see cref="PublicationValueKind.EventProperty"/>, the constant for <see cref="PublicationValueKind.Text"/>.</param>
/// <param name="Concept">The fully qualified name of the concept wrapping a text constant, or <see langword="null"/> for a plain string.</param>
public record PublicationArgument(string Property, PublicationValueKind Kind, string Text, string? Concept = null);
