// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Represents what a query reads read models through: the read models of a rehearsal or branch on top of production's.
/// </summary>
/// <param name="Layers">The <see cref="ReadModelOverlayLayer">layers</see> above production, nearest first. Empty for production.</param>
/// <param name="ForkPoint">The sequence number production is read at, for a branch of production; <see langword="null"/> reads production as it is now.</param>
/// <remarks>
/// <para>
/// Chronicle keeps the read models of a rehearsal or branch next to production's, in the same database, named with a
/// suffix: <c>{name}~{suffix}</c>. The suffix of a rehearsal is its lowercased name, that of a branch ten characters of
/// lowercase base32 derived from its identifier, and a branch of a rehearsal combines both. What a layer removed is kept
/// with its event store data; see <see cref="ReadModelOverlayLayer"/>.
/// </para>
/// <para>
/// An instance a layer has is read from it; one it removed is hidden from the layers below, and the rest is read from
/// the layer below. A branch of production reads production as it was at its fork point.
/// </para>
/// </remarks>
public sealed record ReadModelOverlay(IReadOnlyList<ReadModelOverlayLayer> Layers, ulong? ForkPoint)
{
    /// <summary>
    /// The character that joins a physical name and its suffix.
    /// </summary>
    public const char Separator = '~';

    /// <summary>
    /// The number of characters in a branch suffix.
    /// </summary>
    public const int BranchSuffixLength = 10;

    const string Base32Alphabet = "abcdefghijklmnopqrstuvwxyz234567";

    /// <summary>
    /// Gets the overlay of production: no layer at all.
    /// </summary>
    public static ReadModelOverlay Production { get; } = new([], null);

    /// <summary>
    /// Gets a value indicating whether this reads production only.
    /// </summary>
    public bool IsProduction => Layers.Count == 0;

    /// <summary>
    /// Gets the suffixes the read models of the layers are named with, nearest first.
    /// </summary>
    public IReadOnlyList<string> Suffixes => [.. Layers.Select(_ => _.Suffix)];

    /// <summary>
    /// Get the overlay of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="ReadModelOverlay"/> reading the rehearsal on top of production.</returns>
    public static ReadModelOverlay ForRehearsal(RehearsalName rehearsal) => new([ReadModelOverlayLayer.ForRehearsal(rehearsal)], null);

    /// <summary>
    /// Get the overlay of a branch.
    /// </summary>
    /// <param name="branchId">The identifier of the branch.</param>
    /// <param name="rehearsal">The rehearsal the branch was started from, or <see langword="null"/> for a branch of production.</param>
    /// <param name="forkPoint">The sequence number of production the branch was forked at, for a branch of production.</param>
    /// <returns>The <see cref="ReadModelOverlay"/> reading the branch on top of its origin.</returns>
    /// <remarks>A branch of a rehearsal sees the rehearsal live, so it has no fork point.</remarks>
    public static ReadModelOverlay ForBranch(string branchId, RehearsalName? rehearsal, ulong? forkPoint)
    {
        var branch = BranchSuffixFor(branchId);
        return rehearsal is null
            ? new([ReadModelOverlayLayer.ForBranch(branch, null)], forkPoint)
            : new([ReadModelOverlayLayer.ForBranch(branch, rehearsal), ReadModelOverlayLayer.ForRehearsal(rehearsal)], null);
    }

    /// <summary>
    /// Get the suffix of a branch, derived from its identifier the way Chronicle derives it.
    /// </summary>
    /// <remarks>
    /// Chronicle's client does not expose the suffix, so this repeats Chronicle's <c>BranchSuffix.For(BranchId)</c>; its
    /// specifications pin the vectors Chronicle's own specifications use.
    /// </remarks>
    /// <param name="branchId">The identifier of the branch.</param>
    /// <returns>Ten characters of lowercase base32 of the SHA-256 of the identifier.</returns>
    public static string BranchSuffixFor(string branchId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(branchId));
        var result = new StringBuilder(BranchSuffixLength);
        var buffer = 0;
        var bits = 0;
        foreach (var value in hash)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5 && result.Length < BranchSuffixLength)
            {
                result.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }

            if (result.Length == BranchSuffixLength)
            {
                break;
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Apply the suffix of a layer to a physical name.
    /// </summary>
    /// <param name="name">The name production has.</param>
    /// <param name="layer">The index of the layer, nearest first.</param>
    /// <returns>The name followed by the separator and the suffix of the layer.</returns>
    public string Apply(string name, int layer) => $"{name}{Separator}{Layers[layer].Suffix}";

    /// <inheritdoc/>
    public bool Equals(ReadModelOverlay? other) =>
        other is not null && ForkPoint == other.ForkPoint && Layers.SequenceEqual(other.Layers);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var layer in Layers)
        {
            hash.Add(layer);
        }

        hash.Add(ForkPoint);
        return hash.ToHashCode();
    }
}
