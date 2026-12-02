// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Localization;

/// <summary>
/// Sets both ambient cultures for an asynchronous request and restores them when the request ends.
/// </summary>
internal readonly struct RequestCultureScope : IDisposable
{
    readonly CultureInfo _previousCulture;
    readonly CultureInfo _previousUICulture;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestCultureScope"/> struct.
    /// </summary>
    /// <param name="formattingCulture">The formatting culture.</param>
    /// <param name="uiCulture">The UI culture.</param>
    internal RequestCultureScope(CultureInfo formattingCulture, CultureInfo uiCulture)
    {
        _previousCulture = CultureInfo.CurrentCulture;
        _previousUICulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = formattingCulture;
        CultureInfo.CurrentUICulture = uiCulture;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        CultureInfo.CurrentCulture = _previousCulture;
        CultureInfo.CurrentUICulture = _previousUICulture;
    }
}
