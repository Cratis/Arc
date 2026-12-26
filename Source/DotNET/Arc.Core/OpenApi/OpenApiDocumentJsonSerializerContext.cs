// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Arc.OpenApi;

/// <summary>
/// Source-generated JSON metadata for the lightweight OpenAPI document.
/// </summary>
/// <remarks>
/// The document is built from nested dictionaries whose values are declared as <see cref="object"/>, so every type
/// <see cref="OpenApiExtensions.GenerateOpenApiDocument"/> puts into a value has to be listed here. A type that is
/// missing fails when the document is serialized.
/// </remarks>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(Dictionary<string, object>[]))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class OpenApiDocumentJsonSerializerContext : JsonSerializerContext;
