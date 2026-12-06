// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>A rendered catalog message, tagged with the language that supplied its template.</summary>
/// <param name="Text">The rendered plain text, which may be empty.</param>
/// <param name="Locale">The supplying locale, not necessarily the requested culture.</param>
public sealed record CatalogMessage(string Text, string Locale);
