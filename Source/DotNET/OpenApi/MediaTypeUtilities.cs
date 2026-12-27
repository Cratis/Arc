// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.OpenApi;

namespace Cratis.Arc.OpenApi;

/// <summary>
/// Helpers for working with JSON content across Microsoft.OpenApi versions.
/// </summary>
static class MediaTypeUtilities
{
    const string JsonMediaType = "application/json";

    /// <summary>
    /// Sets the schema of the JSON content of a response, adding the media type when missing and preserving its existing metadata.
    /// </summary>
    /// <param name="response">The response to set the JSON schema on.</param>
    /// <param name="schema">The schema to set.</param>
    internal static void SetJsonSchema(IOpenApiResponse? response, IOpenApiSchema schema)
    {
        if (response?.Content is not { } content) return;

        if (content.TryGetValue(JsonMediaType, out var mediaType))
        {
#if NET11_0_OR_GREATER
            // Materialize a local media type so the schema change does not affect another response that shares it.
            content[JsonMediaType] = new OpenApiMediaType
            {
                Schema = schema,
                ItemSchema = mediaType.ItemSchema,
                Example = mediaType.Example,
                Examples = mediaType.Examples,
                Encoding = mediaType.Encoding,
                ItemEncoding = mediaType.ItemEncoding,
                PrefixEncoding = mediaType.PrefixEncoding,
                Extensions = mediaType.Extensions is null ? null : new Dictionary<string, IOpenApiExtension>(mediaType.Extensions)
            };
#else
            mediaType.Schema = schema;
#endif
        }
        else
        {
            content.Add(JsonMediaType, new OpenApiMediaType { Schema = schema });
        }
    }

    /// <summary>
    /// Creates a content dictionary containing the JSON media type for the supplied schema.
    /// </summary>
    /// <param name="schema">The schema of the JSON content.</param>
    /// <returns>A new content dictionary.</returns>
#if NET11_0_OR_GREATER
    internal static Dictionary<string, IOpenApiMediaType> JsonContent(IOpenApiSchema schema) =>
#else
    internal static Dictionary<string, OpenApiMediaType> JsonContent(IOpenApiSchema schema) =>
#endif
        new() { [JsonMediaType] = new OpenApiMediaType { Schema = schema } };
}
