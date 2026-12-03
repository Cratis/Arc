// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>
/// Options for negotiating a request's UI culture independently of its formatting culture.
/// </summary>
public sealed class LocalizationOptions
{
    /// <summary>
    /// Gets or sets the nonempty list of supported, canonical .NET culture names.
    /// </summary>
    public IList<string> SupportedUICultures { get; set; } = [];

    /// <summary>
    /// Gets or sets the supported UI culture used when no provider selects a culture.
    /// </summary>
    public string DefaultUICulture { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the fixed formatting culture. Null or empty means invariant culture.
    /// </summary>
    public string? FormattingCulture { get; set; }

    /// <summary>
    /// Gets or sets the providers in priority order. If omitted, only Accept-Language is used.
    /// </summary>
    public IList<RequestCultureProvider>? Providers { get; set; }

    /// <summary>
    /// Gets or sets the explicit, cycle-free UI language or whole-tag aliases. Language aliases retain the tag suffix.
    /// </summary>
    public IDictionary<string, string> Aliases { get; set; } = new Dictionary<string, string>();
}
