// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Represents a declaration of the model, apart from what kind of model record holds it.
/// </summary>
/// <param name="Kind">The kind of artifact it is.</param>
/// <param name="Name">The name the model gives it.</param>
/// <param name="DeclaredAt">Where it was recovered from.</param>
/// <param name="IsPublication">Whether this is an outbound publication rather than an ordinary projection.</param>
internal sealed record ModelDeclaration(ArtifactKind Kind, string Name, SourceOrigin DeclaredAt, bool IsPublication = false);
