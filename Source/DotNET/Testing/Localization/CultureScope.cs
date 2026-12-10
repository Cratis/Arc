// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Localization;

namespace Cratis.Arc.Testing.Localization;

/// <summary>
/// Controls the formatting and UI cultures in the current test flow.
/// </summary>
public static class CultureScope
{
    /// <summary>
    /// Sets the current formatting and UI cultures to the named culture.
    /// </summary>
    /// <param name="cultureName">The name of the culture to use, such as <c>nb</c>.</param>
    /// <returns>A scope that restores both previous cultures when disposed in the same flow.</returns>
    public static IDisposable For(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        return new RequestCultureScope(culture, culture);
    }
}
