// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Converts <see cref="RehearsalAccess"/> and <see cref="RehearsalRefusal"/> to the wire forms clients and AuthProxy read.
/// </summary>
public static class RehearsalWireForms
{
    /// <summary>
    /// The wire form of <see cref="RehearsalAccess.Selectable"/>.
    /// </summary>
    public const string Selectable = "selectable";

    /// <summary>
    /// The wire form of <see cref="RehearsalAccess.NotAvailable"/> and <see cref="RehearsalRefusal.NotAvailable"/>.
    /// </summary>
    public const string NotAvailable = "not-available";

    /// <summary>
    /// The wire form of <see cref="RehearsalAccess.Forbidden"/> and <see cref="RehearsalRefusal.NotPermitted"/>.
    /// </summary>
    public const string Forbidden = "forbidden";

    /// <summary>
    /// The wire form of <see cref="RehearsalRefusal.SwitchingNotAllowed"/>.
    /// </summary>
    public const string SwitchingNotAllowed = "switching-not-allowed";

    /// <summary>
    /// The wire form of <see cref="RehearsalRefusal.Undeclared"/> and <see cref="RehearsalRefusal.Malformed"/>.
    /// </summary>
    public const string Undeclared = "undeclared";

    /// <summary>
    /// The wire form of <see cref="RehearsalRefusal.NotProven"/>.
    /// </summary>
    public const string NotProven = "not-proven";

    /// <summary>
    /// The wire form of production, in <see cref="RehearsalHeaders.ExpectedRehearsal"/> and as the effective rehearsal of a <see cref="RehearsalMismatchResponse"/>.
    /// </summary>
    public const string Production = "production";

    /// <summary>
    /// The refusal of a request whose expected rehearsal differs from the one it runs in.
    /// </summary>
    public const string RehearsalMismatch = "rehearsal-mismatch";

    /// <summary>
    /// Gets the wire form of an access.
    /// </summary>
    /// <param name="access">The <see cref="RehearsalAccess"/>.</param>
    /// <returns><c>selectable</c>, <c>not-available</c> or <c>forbidden</c>.</returns>
    public static string ToWire(this RehearsalAccess access) => access switch
    {
        RehearsalAccess.Selectable => Selectable,
        RehearsalAccess.NotAvailable => NotAvailable,
        _ => Forbidden
    };

    /// <summary>
    /// Gets the wire form of a refusal.
    /// </summary>
    /// <param name="refusal">The <see cref="RehearsalRefusal"/>.</param>
    /// <returns><c>not-available</c>, <c>forbidden</c>, <c>switching-not-allowed</c>, <c>undeclared</c> or <c>not-proven</c>.</returns>
    public static string ToWire(this RehearsalRefusal refusal) => refusal switch
    {
        RehearsalRefusal.NotAvailable => NotAvailable,
        RehearsalRefusal.SwitchingNotAllowed => SwitchingNotAllowed,
        RehearsalRefusal.NotProven => NotProven,
        RehearsalRefusal.Undeclared or RehearsalRefusal.Malformed => Undeclared,
        _ => Forbidden
    };

    /// <summary>
    /// Gets the refusal of a caller that may not select a rehearsal.
    /// </summary>
    /// <param name="access">The <see cref="RehearsalAccess"/> the policy decided.</param>
    /// <returns>The <see cref="RehearsalRefusal"/>, or <see langword="null"/> when the rehearsal is selectable.</returns>
    public static RehearsalRefusal? ToRefusal(this RehearsalAccess access) => access switch
    {
        RehearsalAccess.Selectable => null,
        RehearsalAccess.NotAvailable => RehearsalRefusal.NotAvailable,
        _ => RehearsalRefusal.NotPermitted
    };
}
