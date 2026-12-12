// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Captures;

/// <summary>
/// A foreign event a capture reactor handles.
/// </summary>
/// <param name="Handler">The name of the handler of the event.</param>
/// <param name="Type">The fully qualified name of the event.</param>
/// <param name="Properties">The names of the properties of the event, in declaration order.</param>
public record CaptureSource(string Handler, string Type, IReadOnlyList<string> Properties);
