// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>The location of a bearer token in the request.</summary>
internal enum BearerPresentation
{
    /// <summary>The Authorization header.</summary>
    Authorization = 0,

    /// <summary>The access_token query parameter.</summary>
    Query = 1
}
