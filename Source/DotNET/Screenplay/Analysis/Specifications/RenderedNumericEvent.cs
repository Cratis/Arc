// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Holds the assertions proved to describe one complete numeric event.</summary>
/// <param name="Literals">The exact literal reader for the command inputs.</param>
/// <param name="Properties">The complete values and the original source locations that proved them.</param>
internal sealed record RenderedNumericEvent(
    RenderedNumericValues Literals,
    IReadOnlyList<(PropertyMappingModel Value, Location Source)> Properties);
