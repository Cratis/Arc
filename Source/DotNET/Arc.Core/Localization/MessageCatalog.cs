// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>Renders compiled catalog messages for an explicit culture, independently of the HTTP host.</summary>
public sealed class MessageCatalog
{
    readonly CatalogRegistry _registry;

    MessageCatalog(CatalogRegistry registry) => _registry = registry;

    /// <summary>Loads a portable catalog produced by <c>cratis-l10n build --catalog-output</c>.</summary>
    /// <param name="input">The UTF-8 JSON artifact. The caller owns the stream.</param>
    /// <returns>An immutable catalog that can be shared across concurrent calls.</returns>
    /// <exception cref="JsonException">The artifact is malformed or its version is unsupported.</exception>
    public static MessageCatalog Load(Stream input)
    {
        using var document = JsonDocument.Parse(input);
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
