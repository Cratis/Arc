// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Localization;

/// <summary>
/// Rejects invalid request localization options before serving requests.
/// </summary>
internal sealed class LocalizationOptionsValidator : IValidateOptions<ArcOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, ArcOptions options)
    {
        if (options.Localization is not { } localization)
        {
            return ValidateOptionsResult.Success;
        }

        var known = CultureInfo.GetCultures(CultureTypes.AllCultures).Select(culture => culture.Name).ToHashSet(StringComparer.Ordinal);
        var supported = localization.SupportedUICultures;
        if (supported is not { Count: > 0 } || supported.Any(tag => string.IsNullOrEmpty(tag) || !AcceptLanguage.IsBasicRange(tag) || !known.Contains(tag)) ||
            supported.Distinct(StringComparer.OrdinalIgnoreCase).Count() != supported.Count)
        {
            return ValidateOptionsResult.Fail("Arc Localization:SupportedUICultures must contain distinct canonical culture names and cannot be empty.");
        }

        if (!supported.Contains(localization.DefaultUICulture, StringComparer.Ordinal))
        {
            return ValidateOptionsResult.Fail("Arc Localization:DefaultUICulture must be a member of SupportedUICultures.");
        }

        if (!string.IsNullOrEmpty(localization.FormattingCulture) && !known.Contains(localization.FormattingCulture))
        {
            return ValidateOptionsResult.Fail("Arc Localization:FormattingCulture must be a canonical culture name or empty for invariant culture.");
        }

        var providers = localization.Providers;
        if (providers is not null && (providers.Count == 0 || providers.Any(provider => !Enum.IsDefined(provider)) || providers.Distinct().Count() != providers.Count))
        {
            return ValidateOptionsResult.Fail("Arc Localization:Providers must contain distinct request culture providers and cannot be empty when specified.");
        }

        if (LanguageAliases.Create(localization.Aliases) is null)
        {
            return ValidateOptionsResult.Fail("Arc Localization:Aliases must contain distinct base tags and cannot contain cycles.");
        }

        return ValidateOptionsResult.Success;
    }
}
