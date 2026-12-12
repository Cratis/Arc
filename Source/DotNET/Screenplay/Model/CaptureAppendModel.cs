// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents one event a capture appends.
/// </summary>
/// <param name="Event">The name of the appended event.</param>
/// <param name="Mappings">The appended event properties and the captured fields they are filled from.</param>
/// <param name="When">The condition guarding the append, or <see langword="null"/> when it is unguarded.</param>
public record CaptureAppendModel(string Event, IEnumerable<CaptureMappingModel> Mappings, CaptureWhenModel? When);
