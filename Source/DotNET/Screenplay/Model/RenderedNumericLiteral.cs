// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>Preserves the exact CLR number read from a rendered specification fixture.</summary>
/// <param name="Number">The integral or decimal constant, without a floating-point conversion.</param>
internal sealed record RenderedNumericLiteral(decimal Number) : LiteralSource(Number);
