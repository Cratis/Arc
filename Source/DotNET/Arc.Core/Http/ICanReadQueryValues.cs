// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http;

/// <summary>
/// Provides access to decoded query parameter values without flattening repeated parameters.
/// </summary>
public interface ICanReadQueryValues
{
    /// <summary>
    /// Gets every value of a query parameter, including empty values.
    /// </summary>
    /// <param name="name">The query parameter name (case-insensitive).</param>
    /// <returns>The decoded query values.</returns>
    IReadOnlyList<string> GetQueryValues(string name);
}
