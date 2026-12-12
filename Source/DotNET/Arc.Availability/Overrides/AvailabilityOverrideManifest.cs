// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Represents the ordered entries availability overrides are indexed against, and the version that names them.
/// </summary>
/// <remarks>
/// The entries are the declared audiences sorted ordinal, prefixed <c>audience:</c>, followed by the module, feature and slice
/// paths sorted ordinal, prefixed <c>part:</c>. The version is the first 16 lowercase hexadecimal characters of the SHA-256 of the
/// entries joined with a line feed, encoded as UTF-8. A client encodes its overrides against exactly these entries.
/// </remarks>
/// <param name="Entries">The ordered entries.</param>
/// <param name="Version">The manifest version.</param>
public record AvailabilityOverrideManifest(IReadOnlyList<string> Entries, string Version)
{
    /// <summary>
    /// The prefix of an audience entry.
    /// </summary>
    public const string AudiencePrefix = "audience:";

    /// <summary>
    /// The prefix of a part entry.
    /// </summary>
    public const string PartPrefix = "part:";

    /// <summary>
    /// Gets the manifest of an application that declares nothing.
    /// </summary>
    public static AvailabilityOverrideManifest Empty { get; } = From([], []);

    /// <summary>
    /// Creates the manifest from the declared audiences and the part paths.
    /// </summary>
    /// <param name="audiences">The declared audience names.</param>
    /// <param name="partPaths">The module, feature and slice paths, separated by '/'.</param>
    /// <returns>The <see cref="AvailabilityOverrideManifest"/>.</returns>
    public static AvailabilityOverrideManifest From(IEnumerable<string> audiences, IEnumerable<string> partPaths)
    {
        string[] entries =
        [
            .. audiences.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(_ => AudiencePrefix + _),
            .. partPaths.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(_ => PartPrefix + _)
        ];
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', entries)));
        return new(entries, Convert.ToHexStringLower(hash)[..16]);
    }
}
