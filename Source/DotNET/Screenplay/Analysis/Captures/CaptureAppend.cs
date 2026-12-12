// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.Analysis.Captures;

/// <summary>
/// An event a capture reactor appends.
/// </summary>
/// <param name="Type">The fully qualified name of the appended event.</param>
/// <param name="Mappings">The type and captured field each constructor argument of the appended event is read from.</param>
/// <param name="When">The condition guarding the append, or <see langword="null"/> when it is unguarded.</param>
public record CaptureAppend(string Type, IReadOnlyList<CaptureArgument> Mappings, CaptureWhenModel? When);
