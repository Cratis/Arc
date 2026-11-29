// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Cratis.Arc.Specs;

/// <summary>Loads and validates the checked-in Identity vector bundle once per spec assembly.</summary>
internal sealed class IdentityVectorBundle
{
    const string Name = "identity-contract-vectors";
    const string Version = "1.0.0";
    const string Manifest = "manifest.json";

    static readonly Lazy<IdentityVectorBundle> _bundle = new(Load);

    readonly Dictionary<string, byte[]> _members;

    IdentityVectorBundle(Dictionary<string, byte[]> members) => _members = members;

    /// <summary>Gets the validated spec inputs.</summary>
    internal static IdentityVectorBundle Pinned => _bundle.Value;

    /// <summary>Gets the member paths listed and verified against the root manifest.</summary>
    internal IEnumerable<string> Paths => _members.Keys;

    /// <summary>Checks bytes against a published SHA-256 digest.</summary>
    /// <param name="bytes">The bytes to check.</param>
    /// <param name="sha256">The expected digest.</param>
    /// <param name="path">The name of the checked artifact.</param>
    /// <exception cref="InvalidDataException">The SHA-256 digest does not match.</exception>
    internal static void VerifyDigest(ReadOnlySpan<byte> bytes, string? sha256, string path)
    {
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Unexpected SHA-256 for Identity vector artifact '{path}'.");
        }
    }

    /// <summary>Reads a member listed and verified against the root manifest.</summary>
    /// <param name="path">The exact archive entry name.</param>
    /// <returns>The original member bytes.</returns>
    internal ReadOnlyMemory<byte> Read(string path) => Member(_members, path);

    /// <summary>Reads an authenticated JSON member.</summary>
    /// <param name="path">The exact archive entry name.</param>
    /// <returns>The parsed member.</returns>
    internal JsonElement Json(string path)
    {
        using var document = JsonDocument.Parse(Read(path));
        return document.RootElement.Clone();
    }

    static IdentityVectorBundle Load()
    {
        using var pinStream = OpenResource("IdentityVectorPin.json");
        using var pinDocument = JsonDocument.Parse(pinStream);
        var pin = pinDocument.RootElement;
        var tag = $"vectors/{Name}/v{Version}";
        if (!pin.GetProperty("bundle").ValueEquals(Name) || !pin.GetProperty("version").ValueEquals(Version) ||
            !pin.GetProperty("tag").ValueEquals(tag) ||
            !pin.GetProperty("archiveUrl").ValueEquals($"https://github.com/Cratis/Identity/releases/download/{tag}/{Name}-{Version}.tar.gz"))
        {
            throw new InvalidDataException("Unsupported Identity vector bundle pin.");
        }

        var entries = ReadArchive(pin.GetProperty("archiveSha256").GetString());
        var bytes = Member(entries, Manifest);
        VerifyDigest(bytes, pin.GetProperty("manifestSha256").GetString(), Manifest);
        using var manifest = JsonDocument.Parse(bytes);
        return new(ValidateInventory(manifest.RootElement, entries));
    }

    static Dictionary<string, byte[]> ReadArchive(string? digest)
    {
        using var resource = OpenResource("IdentityVectorBundle.tar.gz");
        using var archive = new MemoryStream();
        resource.CopyTo(archive);
        VerifyDigest(archive.GetBuffer().AsSpan(0, (int)archive.Length), digest, $"{Name}-{Version}.tar.gz");
        archive.Position = 0;
        return ReadEntries(archive);
    }

    static Dictionary<string, byte[]> ReadEntries(Stream archive)
    {
        using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        while (tar.GetNextEntry() is { } entry)
        {
            if (entry.DataStream is not { } data || !entries.TryAdd(entry.Name, ReadEntry(data)))
            {
                throw new InvalidDataException($"Invalid or duplicate Identity vector archive entry '{entry.Name}'.");
            }
        }
        return entries;
    }

    static byte[] ReadEntry(Stream data)
    {
        using var buffer = new MemoryStream();
        data.CopyTo(buffer);
        return buffer.ToArray();
    }

    static Dictionary<string, byte[]> ValidateInventory(JsonElement root, Dictionary<string, byte[]> entries)
    {
        var files = root.GetProperty("files");
        if (root.GetProperty("schema").GetInt32() != 1 || !root.GetProperty("bundle").ValueEquals(Name) ||
            !root.GetProperty("version").ValueEquals(Version) || files.GetArrayLength() != root.GetProperty("fileCount").GetInt32() ||
            files.GetArrayLength() == 0)
        {
            throw new InvalidDataException("Invalid Identity vector bundle manifest.");
        }

        var members = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in files.EnumerateArray())
        {
            var path = file.GetProperty("path").GetString()!;
            var bytes = Member(entries, path);
            VerifyDigest(bytes, file.GetProperty("sha256").GetString(), path);
            members.Add(path, bytes);
        }
        return members;
    }

    static byte[] Member(Dictionary<string, byte[]> members, string path) =>
        members.TryGetValue(path, out var bytes) ? bytes : throw new InvalidDataException($"Missing Identity vector member '{path}'.");

    static Stream OpenResource(string name) => typeof(IdentityVectorBundle).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidDataException($"Missing Identity vector resource '{name}'.");
}
