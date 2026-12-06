// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>Renders compiled catalog messages for an explicit culture, independently of the HTTP host.</summary>
public sealed class MessageCatalog
{
    /// <summary>Maximum select/plural branches along one program path.</summary>
    internal const int MaxBranchDepth = 24;

    const int MaxBytes = 1024 * 1024;
    readonly CatalogRegistry _registry;

    MessageCatalog(CatalogRegistry registry) => _registry = registry;

    /// <summary>Loads a portable catalog produced by <c>cratis-l10n build --catalog-output</c>.</summary>
    /// <param name="input">The UTF-8 JSON artifact. The caller owns the stream.</param>
    /// <returns>An immutable catalog that can be shared across concurrent calls.</returns>
    /// <exception cref="JsonException">The artifact is malformed or its version is unsupported.</exception>
    public static MessageCatalog Load(Stream input)
    {
        using var buffer = new MemoryStream();
        Span<byte> block = stackalloc byte[4096];
        while (true)
        {
            var count = input.Read(block[..Math.Min(block.Length, MaxBytes + 1 - (int)buffer.Length)]);
            if (count == 0) break;
            CatalogJson.Require(buffer.Length + count <= MaxBytes);
            buffer.Write(block[..count]);
        }

        // Four artifact containers, a program and instruction, plus three containers per branch.
        using var document = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length), new JsonDocumentOptions { MaxDepth = 6 + (3 * MaxBranchDepth) });
        return new(new CatalogRegistry(document.RootElement));
    }

    /// <summary>Looks up and formats one message without reading or changing either ambient culture.</summary>
    /// <param name="messageId">The case-sensitive catalog key.</param>
    /// <param name="arguments">Named message arguments. Only strings and supported numbers used in the selected branch are required.</param>
    /// <param name="culture">The requested culture. The invariant culture starts lookup at the application default.</param>
    /// <returns>The text and supplying locale, or null when no layer can render the message.</returns>
    public CatalogMessage? Render(string messageId, IReadOnlyDictionary<string, object?> arguments, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var result = _registry.Render(messageId, arguments, culture.Name);
        return result is { } match ? new(match.Text, match.Locale) : null;
    }
}
