// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Represents a declaration for which Arc contributed no fact to the report.
/// </summary>
/// <param name="Kind">The declaration kind, such as <c>command</c>, <c>specification</c> or <c>reactor</c>.</param>
/// <param name="Name">The name of the declaration in the recovered model or emitted document.</param>
/// <param name="Reason">Why the declaration has no fact.</param>
public sealed record ScreenplayReportOmission(string Kind, string Name, ScreenplayReportOmissionReason Reason);
