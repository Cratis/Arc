// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Encodes and decodes availability overrides in the v1 text form: <c>v1.&lt;manifestVersion&gt;.&lt;base64url bits&gt;</c>.
/// </summary>
/// <remarks>
/// Every entry of the <see cref="AvailabilityOverrideManifest"/> gets two bits, in entry order, packed least significant bit first
/// into bytes: <c>00</c> none, <c>01</c> on, <c>10</c> off and <c>11</c> reserved. The bytes are base64url encoded without padding,
/// and trailing zero bytes may be omitted.
/// </remarks>
public static class AvailabilityOverrideEncoding
{
    /// <summary>
    /// The version of the encoding.
    /// </summary>
    public const string Version = "v1";

    /// <summary>
    /// The longest text accepted, which bounds the work done for a request.
    /// </summary>
    public const int MaximumLength = 16384;

    /// <summary>
    /// Encodes switched entries against a manifest.
    /// </summary>
    /// <param name="manifest">The <see cref="AvailabilityOverrideManifest"/>.</param>
    /// <param name="switches">The switched entries, as they appear in <see cref="AvailabilityOverrideManifest.Entries"/>. Entries the manifest does not hold are left out.</param>
    /// <returns>The text form.</returns>
    public static string Encode(AvailabilityOverrideManifest manifest, IReadOnlyDictionary<string, AvailabilitySwitch> switches)
    {
        var bytes = new byte[((manifest.Entries.Count * 2) + 7) / 8];
        for (var index = 0; index < manifest.Entries.Count; index++)
        {
            if (switches.TryGetValue(manifest.Entries[index], out var value) && value != AvailabilitySwitch.None)
            {
                var shift = ShiftOf(index);
                bytes[index / 4] |= (byte)((int)value << shift);
            }
        }

        var length = bytes.Length;
        while (length > 0 && bytes[length - 1] == 0)
        {
            length--;
        }

        return $"{Version}.{manifest.Version}.{Convert.ToBase64String(bytes, 0, length).TrimEnd('=').Replace('+', '-').Replace('/', '_')}";
    }

    /// <summary>
    /// Decodes the text form against a manifest.
    /// </summary>
    /// <param name="text">The text form.</param>
    /// <param name="manifest">The <see cref="AvailabilityOverrideManifest"/> of the application.</param>
    /// <param name="overrides">The decoded overrides, when the text could be decoded.</param>
    /// <param name="failure">Why the text could not be decoded, when it could not.</param>
    /// <returns><see langword="true"/> if the text was decoded; otherwise <see langword="false"/>.</returns>
    public static bool TryDecode(
        string? text,
        AvailabilityOverrideManifest manifest,
        [NotNullWhen(true)] out AvailabilityOverrides? overrides,
        out OverrideDecodeFailure failure)
    {
        overrides = null;
        failure = OverrideDecodeFailure.Malformed;
        if (text is null || text.Length > MaximumLength)
        {
            return false;
        }

        var parts = text.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        if (!string.Equals(parts[0], Version, StringComparison.Ordinal))
        {
            failure = OverrideDecodeFailure.UnsupportedEncoding;
            return false;
        }

        if (parts[1].Length != 16 || parts[1].Any(_ => _ is not ((>= '0' and <= '9') or (>= 'a' and <= 'f'))))
        {
            return false;
        }

        if (!string.Equals(parts[1], manifest.Version, StringComparison.Ordinal))
        {
            failure = OverrideDecodeFailure.ManifestVersionMismatch;
            return false;
        }

        if (!TryDecodeBase64Url(parts[2], out var bytes) || bytes.Length > ((manifest.Entries.Count * 2) + 7) / 8 || HasBitsBeyondEntries(bytes, manifest.Entries.Count))
        {
            return false;
        }

        var enabledAudiences = new List<string>();
        var disabledAudiences = new List<string>();
        var enabledPaths = new List<string>();
        var disabledPaths = new List<string>();
        for (var index = 0; index < manifest.Entries.Count && index / 4 < bytes.Length; index++)
        {
            var value = (bytes[index / 4] >> ShiftOf(index)) & 3;
            if (value == 3)
            {
                failure = OverrideDecodeFailure.UnassignedSwitchValue;
                return false;
            }

            if (value == 0)
            {
                continue;
            }

            var on = value == (int)AvailabilitySwitch.On;
            var entry = manifest.Entries[index];
            if (entry.StartsWith(AvailabilityOverrideManifest.AudiencePrefix, StringComparison.Ordinal))
            {
                (on ? enabledAudiences : disabledAudiences).Add(entry[AvailabilityOverrideManifest.AudiencePrefix.Length..]);
            }
            else if (entry.StartsWith(AvailabilityOverrideManifest.PartPrefix, StringComparison.Ordinal))
            {
                (on ? enabledPaths : disabledPaths).Add(entry[AvailabilityOverrideManifest.PartPrefix.Length..]);
            }
        }

        overrides = AvailabilityOverrides.Normalize(new(enabledAudiences, disabledAudiences, enabledPaths, disabledPaths));
        return true;
    }

    static int ShiftOf(int index)
    {
        var slot = index % 4;
        return slot * 2;
    }

    static bool HasBitsBeyondEntries(byte[] bytes, int entries)
    {
        var usedBits = entries * 2;
        if (bytes.Length * 8 <= usedBits)
        {
            return false;
        }

        var lastByte = bytes[^1];
        var usedInLast = usedBits - ((bytes.Length - 1) * 8);
        return usedInLast <= 0 ? lastByte != 0 : (lastByte >> usedInLast) != 0;
    }

    static bool TryDecodeBase64Url(string value, out byte[] bytes)
    {
        bytes = [];
        if (value.Length % 4 == 1 || value.Any(_ => _ is not ((>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_')))
        {
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/') + new string('=', (4 - (value.Length % 4)) % 4));
        }
        catch (FormatException)
        {
            return false;
        }

        // Only the canonical spelling is accepted: the unused bits of the last character must be zero.
        return string.Equals(Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'), value, StringComparison.Ordinal);
    }
}
