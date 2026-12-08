// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Introspection;

/// <summary>
/// Represents an HTTP header a development tool sends with the selected user and tenant.
/// </summary>
public class DevelopmentHeader
{
    /// <summary>
    /// Gets or sets the name of the header.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the default value, which may use variables such as <c>{user.id}</c>.
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets what the header is for, shown to the developer.
    /// </summary>
    public string Description { get; set; } = string.Empty;
}
