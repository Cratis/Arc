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
    /// <returns>The description, or an empty string when there is no endpoint.</returns>
    internal static string For(Uri? endpoint)
    {
        if (endpoint is null)
        {
            return string.Empty;
        }

        if (endpoint.IsAbsoluteUri)
        {
            // The path of a URI that is created without canonicalization includes the query string and the fragment.
            return $"{endpoint.Scheme}://{endpoint.Authority}{WithoutQueryAndFragment(endpoint.AbsolutePath)}";
        }

        // A relative reference can name a server too, as in '//user@host/path'.
        var address = WithoutQueryAndFragment(endpoint.OriginalString);
        return address.Contains('@') ? "(relative endpoint)" : address;
    }

    static string WithoutQueryAndFragment(string address) => address.Split('?', '#')[0];
}
