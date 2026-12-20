// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>Reads artifact ownership from a previous generation's saved state.</summary>
internal static class GenerationStateReader
{
    /// <summary>Reads the recorded output paths.</summary>
    /// <param name="stateFile">The saved state file, if configured.</param>
    /// <returns>The recorded output paths, or none when state is unavailable.</returns>
    internal static IReadOnlyCollection<string> ReadProducedFiles(string? stateFile) => ReadOwnership(stateFile).Files;

    /// <summary>Reads output paths and the separate record of barrels created by the generator.</summary>
    /// <param name="stateFile">The saved state file, if configured.</param>
    /// <returns>The recorded files and barrels, or empty collections when state is unavailable.</returns>
    internal static (IReadOnlyCollection<string> Files, HashSet<string> Barrels) ReadOwnership(string? stateFile)
    {
        if (string.IsNullOrEmpty(stateFile)) return ([], new(StringComparer.Ordinal));
        try
        {
            using var stream = File.OpenRead(stateFile);
            var state = JsonSerializer.Deserialize<GenerationState>(stream);
            if (state?.Outputs is not { } outputs || outputs.Any(output => string.IsNullOrEmpty(output?.Path))) return ([], new(StringComparer.Ordinal));
            var barrels = (state.CreatedBarrels ?? []).Where(path => Path.GetFileName(path) == "index.ts")
                .Select(Path.GetFullPath).Where(File.Exists).ToHashSet(StringComparer.Ordinal);
            return (outputs.Select(output => Path.GetFullPath(output.Path)).ToArray(), barrels);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return ([], new(StringComparer.Ordinal));
        }
    }
}
