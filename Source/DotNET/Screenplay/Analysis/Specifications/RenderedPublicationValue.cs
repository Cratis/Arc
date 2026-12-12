// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>One checked template value, and its normalized use and initialization tokens.</summary>
/// <param name="Property">The payload property, if any.</param>
/// <param name="Type">The declared type of the value.</param>
/// <param name="Literal">The recovered Screenplay literal.</param>
/// <param name="Field">The hoisted fixture field, if present.</param>
/// <param name="Use">The canonical use expression tokens.</param>
/// <param name="Initializer">The canonical literal expression tokens.</param>
/// <param name="DefaultName">The fixture stem when there is no associated member.</param>
/// <param name="Complex">Whether Stage hoists this value even when used only once.</param>
internal sealed record RenderedPublicationValue(string? Property, ITypeSymbol Type, LiteralSource Literal, IFieldSymbol? Field,
    string Use, string Initializer, string DefaultName, bool Complex);
