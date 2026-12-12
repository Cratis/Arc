// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// The parameters a publication reactor is a rendering of.
/// </summary>
/// <param name="TypeName">The name of the reactor type, which is also the name of the publication.</param>
/// <param name="Identity">The identity of the publication, which also identifies the reactor.</param>
/// <param name="TargetType">The fully qualified name of the public event published.</param>
/// <param name="Tags">The tags of the public event, in the order they are written.</param>
/// <param name="Handlers">The handlers, one per source event, in declaration order.</param>
public record PublicationShape(
    string TypeName,
    string Identity,
    string TargetType,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PublicationHandler> Handlers);
