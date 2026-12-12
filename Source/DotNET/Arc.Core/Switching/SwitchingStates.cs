// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// The values <c>/.cratis/me</c> reports for whether something can be switched.
/// </summary>
public static class SwitchingStates
{
    /// <summary>
    /// The caller may switch it.
    /// </summary>
    public const string Selectable = "selectable";

    /// <summary>
    /// There is nothing to switch, or it can never be switched on this host.
    /// </summary>
    public const string Fixed = "fixed";

    /// <summary>
    /// It could be switched, but the application does not allow it or the caller is not permitted to.
    /// </summary>
    public const string NotAllowed = "not-allowed";
}
