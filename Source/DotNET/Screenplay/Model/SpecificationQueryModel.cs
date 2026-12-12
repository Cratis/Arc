// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// Represents the query a scenario calls and its expected outcome.
/// </summary>
/// <param name="Query">The name of the query, as the application declares it.</param>
/// <param name="Arguments">The values the query is called with, in the query's own formal order.</param>
/// <param name="Result">The expected read model values in declaration order, or empty for an error or no result.</param>
/// <remarks>
/// A query scenario issues no command and appends nothing - the read model is substituted, the query is called, and
/// what follows is the instance it answers with. That is what <c>then query</c> says, so the scenario carries it as a
/// read rather than as a state that followed.
/// </remarks>
public record SpecificationQueryModel(
    string Query,
    IEnumerable<PropertyMappingModel> Arguments,
    IEnumerable<PropertyMappingModel> Result)
{
    /// <summary>
    /// Gets the explicit query outcome, or <see langword="null"/> for the legacy whole-result expectation.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpecificationQueryOutcome? Outcome { get; init; }
}
