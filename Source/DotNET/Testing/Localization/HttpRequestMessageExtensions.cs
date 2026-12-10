// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Http.Headers;

namespace Cratis.Arc.Testing.Localization;

/// <summary>
/// Provides localization helpers for HTTP test requests.
/// </summary>
public static class HttpRequestMessageExtensions
{
    /// <summary>
    /// Extends an HTTP test request.
    /// </summary>
    /// <param name="request">The request to configure.</param>
    extension(HttpRequestMessage request)
    {
        /// <summary>
        /// Adds a language to the request's <c>Accept-Language</c> header without replacing existing values.
        /// </summary>
        /// <param name="language">The language tag to add, such as <c>nb</c>.</param>
        /// <returns>The request for further configuration.</returns>
        public HttpRequestMessage WithAcceptLanguage(string language)
        {
            request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(language));
            return request;
        }
    }
}
