// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>
/// Identifies a source of the caller's preferred UI culture.
/// </summary>
public enum RequestCultureProvider
{
    /// <summary>
    /// The Accept-Language request header.
    /// </summary>
    AcceptLanguage = 0,

    /// <summary>
    /// The ui-culture query string parameter.
    /// </summary>
    QueryString = 1,

    /// <summary>
    /// The standard .AspNetCore.Culture request cookie.
    /// </summary>
    Cookie = 2
}
