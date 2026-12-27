// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections;

/// <summary>
/// Describes endpoints in error messages, which often end up in logs.
/// </summary>
internal static class EndpointDescription
{
    /// <summary>
    /// Describes an endpoint by its scheme, host, port and path. The user information, query string and fragment are left out, because they can hold credentials.
    /// </summary>
    /// <param name="endpoint">The endpoint to describe.</param>
    /// <returns>The description.</returns>
    internal static string For(Uri endpoint) =>
        endpoint.IsAbsoluteUri
            ? endpoint.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped)
            : endpoint.OriginalString.Split('?', '#')[0];
}
