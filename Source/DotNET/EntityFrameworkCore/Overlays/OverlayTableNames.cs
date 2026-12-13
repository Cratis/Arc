// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Names the tables of a rehearsal or branch the way Chronicle names them.
/// </summary>
/// <remarks>
/// The table of a rehearsal or branch is the production table's name followed by <c>~</c> and the suffix. A name that
/// does not fit the provider's limit (63 bytes for PostgreSQL, 128 characters otherwise) is clipped and keeps the first
/// 16 hex digits of the SHA-256 of the full name before the suffix: <c>{clipped}~{hash}~{suffix}</c>. This is Chronicle's
/// <c>DatabaseName.WithSuffix</c>, which names a rehearsal's own database the same way.
/// </remarks>
public static class OverlayTableNames
{
    /// <summary>
    /// Get the name of the table of a rehearsal or branch.
    /// </summary>
    /// <param name="table">The name production has for the table.</param>
    /// <param name="suffix">The suffix of the rehearsal or branch.</param>
    /// <param name="databaseType">The <see cref="DatabaseType"/>.</param>
    /// <returns>The physical table name.</returns>
    public static string For(string table, string suffix, DatabaseType databaseType)
    {
        var suffixed = $"{table}~{suffix}";
        if (Size(suffixed, databaseType) <= Limit(databaseType))
        {
            return suffixed;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(suffixed)))[..16];
        var tail = $"~{hash}~{suffix}";
        return $"{Clip(table, databaseType, Limit(databaseType) - Size(tail, databaseType))}{tail}";
    }

    static int Limit(DatabaseType databaseType) => databaseType == DatabaseType.PostgreSql ? 63 : 128;

    static int Size(string name, DatabaseType databaseType) =>
        databaseType == DatabaseType.PostgreSql ? Encoding.UTF8.GetByteCount(name) : name.Length;

    static string Clip(string name, DatabaseType databaseType, int limit)
    {
        var result = new StringBuilder();
        var size = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            var next = databaseType == DatabaseType.PostgreSql ? rune.Utf8SequenceLength : rune.Utf16SequenceLength;
            if (size + next > limit)
            {
                break;
            }

            result.Append(rune);
            size += next;
        }

        return result.ToString();
    }
}
