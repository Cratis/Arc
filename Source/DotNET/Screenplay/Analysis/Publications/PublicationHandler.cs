// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// The handler of one source event of a publication.
/// </summary>
/// <param name="Name">The name of the handler.</param>
/// <param name="SourceType">The fully qualified name of the event handled.</param>
/// <param name="SourceName">The name of the event handled.</param>
/// <param name="Arguments">The arguments of the public event, in constructor order.</param>
public record PublicationHandler(string Name, string SourceType, string SourceName, IReadOnlyList<PublicationArgument> Arguments);
