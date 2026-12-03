// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using Cratis.Arc.Localization;

namespace Cratis.Arc.OptionsBinding;

/// <summary>
/// The binding table of <see cref="LocalizationOptions"/>.
/// </summary>
internal static class LocalizationOptionsBinding
{
    /// <summary>
    /// Gets how <see cref="LocalizationOptions"/> is bound.
    /// </summary>
    internal static readonly ObjectType Bound = new(typeof(LocalizationOptions), static () => new LocalizationOptions(), Members);

    static readonly LeafType _provider = new(typeof(RequestCultureProvider), new EnumConverter(typeof(RequestCultureProvider)), static () => default(RequestCultureProvider));

    static Member[] Members() =>
    [
        Member.Of<LocalizationOptions, IList<string>>("SupportedUICultures", new ListType<string>(Leaves.String, ignoreElementFailures: false), static _ => _.SupportedUICultures, static (o, v) => o.SupportedUICultures = v),
        Member.Of<LocalizationOptions, string>("DefaultUICulture", Leaves.String, static _ => _.DefaultUICulture, static (o, v) => o.DefaultUICulture = v),
        Member.Of<LocalizationOptions, string?>("FormattingCulture", Leaves.String, static _ => _.FormattingCulture, static (o, v) => o.FormattingCulture = v),
        Member.Of<LocalizationOptions, IList<RequestCultureProvider>?>("Providers", new ListType<RequestCultureProvider>(_provider, ignoreElementFailures: false), static _ => _.Providers, static (o, v) => o.Providers = v),
        Member.Of<LocalizationOptions, IDictionary<string, string>>("Aliases", new DictionaryType<string>(Leaves.String), static _ => _.Aliases, static (o, v) => o.Aliases = v)
    ];
}
