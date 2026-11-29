// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.Specs;

namespace Cratis.Arc.Mcp.for_McpVectors.given;

/// <summary>Binds the bundle's base and overlay MCP cases to their published IDs.</summary>
internal static class McpVectorCases
{
    const string BaseFolder = "arc-mcp-authorization-v1/";
    const string OverlayFolder = "arc-mcp-authorization-v1-overlay-2.1.0/";
    const string Profiles = "profiles-and-discovery.json";
    const string OverlayProfiles = BaseFolder + Profiles;

    static readonly Lazy<McpVectorFile> _base = new(LoadBase);
    static readonly Lazy<IReadOnlyDictionary<string, McpVectorFile>> _overlay = new(LoadOverlay);

    internal static McpVectorFile Base => _base.Value;
    internal static McpVectorFile Overlay => _overlay.Value[OverlayProfiles];
    internal static McpVectorFile OverlayCatalog => _overlay.Value["arc-scope-catalog-v1/catalog-and-policy.json"];

    static McpVectorFile LoadBase()
    {
        var manifest = Manifest(BaseFolder, 1, "2.0.0");
        var files = manifest.GetProperty("files").EnumerateArray().ToArray();
        var cases = manifest.GetProperty("cases").EnumerateArray().ToArray();
        if (files.Length != 1 || !files[0].GetProperty("path").ValueEquals(Profiles) ||
            cases.Length != manifest.GetProperty("caseCount").GetInt32() || !CasesAreInFileOrder(cases))
        {
            throw new InvalidDataException("Invalid base MCP case index.");
        }
        return ReadCases(BaseFolder, files[0], cases.Select(item => item.GetProperty("id").GetString()!));
    }

    static bool CasesAreInFileOrder(JsonElement[] cases) => cases.Select((item, index) =>
        item.GetProperty("file").ValueEquals(Profiles) && item.GetProperty("index").GetInt32() == index).All(inOrder => inOrder);

    static Dictionary<string, McpVectorFile> LoadOverlay()
    {
        var manifest = Manifest(OverlayFolder, 2, "2.1.0");
        var inheritance = manifest.GetProperty("inherits");
        if (!inheritance.GetProperty("version").ValueEquals("2.0.0"))
        {
            throw new InvalidDataException("Unknown MCP overlay base version.");
        }
        const string baseManifest = BaseFolder + "manifest.json";
        IdentityVectorBundle.VerifyDigest(IdentityVectorBundle.Pinned.Read(baseManifest).Span, inheritance.GetProperty("sha256").GetString(), baseManifest);

        var byFile = manifest.GetProperty("caseIds");
        var files = manifest.GetProperty("files").EnumerateArray().ToDictionary(
            file => file.GetProperty("path").GetString()!,
            file => ReadCases(OverlayFolder, file, IdsForFile(byFile, file)),
            StringComparer.Ordinal);
        var ids = files.Values.SelectMany(file => file.Cases.Keys).ToArray();
        if (files.Count != byFile.EnumerateObject().Count() || ids.Length != manifest.GetProperty("caseCount").GetInt32() || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
        {
            throw new InvalidDataException("Invalid MCP overlay case index.");
        }
        return files;
    }

    static IEnumerable<string> IdsForFile(JsonElement caseIds, JsonElement file) =>
        caseIds.GetProperty(file.GetProperty("path").GetString()!).EnumerateArray().Select(id => id.GetString()!);

    static JsonElement Manifest(string folder, int schema, string version)
    {
        var manifest = IdentityVectorBundle.Pinned.Json(folder + "manifest.json");
        if (manifest.GetProperty("schema").GetInt32() != schema || !manifest.GetProperty("version").ValueEquals(version) ||
            !manifest.GetProperty("spec").ValueEquals("arc-mcp-authorization") || manifest.GetProperty("contractVersion").GetInt32() != 1)
        {
            throw new InvalidDataException($"Unknown MCP manifest format for '{folder}'.");
        }
        return manifest;
    }

    static McpVectorFile ReadCases(string folder, JsonElement file, IEnumerable<string> ids)
    {
        var path = folder + file.GetProperty("path").GetString();
        var bytes = IdentityVectorBundle.Pinned.Read(path);
        IdentityVectorBundle.VerifyDigest(bytes.Span, file.GetProperty("sha256").GetString(), path);
        var given = JsonNode.Parse(bytes.Span)!["given"]!;
        var cases = ids.ToArray();
        var vectors = given["vectors"]!.AsArray();
        if (cases.Length == 0 || cases.Length != vectors.Count || cases.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException($"Invalid MCP case count or ID in '{path}'.");
        }
        return new(given["fixtureDefaults"]!, cases.Select((id, index) => (id, vector: vectors[index]!)).ToDictionary(item => item.id, item => item.vector, StringComparer.Ordinal));
    }
}
