// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Arc.Screenplay.Embedded.Build;

/// <summary>
/// Remembers what generating the documents produced and what it was produced from, so an unchanged project can reuse it.
/// </summary>
/// <remarks>
/// A generation that reported warnings is remembered together with those warnings, so a build that reuses it
/// reports the same warnings again rather than staying quiet about them. A generation that failed is never remembered.
/// </remarks>
public static class ReusableGeneration
{
    /// <summary>
    /// The name of the file the fingerprint and the files it produced are remembered in.
    /// </summary>
    public const string FileName = "generation.fingerprint";

    const string WarningPrefix = "!warning|";

    /// <summary>
    /// Gets what a previous generation produced when it was produced from exactly the same inputs.
    /// </summary>
    /// <param name="directory">The directory the generated files are written to.</param>
    /// <param name="fingerprint">The fingerprint of the current inputs.</param>
    /// <param name="files">The files to embed, when they can be reused.</param>
    /// <returns>True when nothing changed and every file is still there, false otherwise.</returns>
    public static bool TryReuse(string directory, string fingerprint, out IReadOnlyList<EmbeddedResourceFile> files) =>
        TryReuse(directory, fingerprint, out files, out _);

    /// <summary>
    /// Gets what a previous generation produced, and the warnings it reported, when it was produced from exactly the same inputs.
    /// </summary>
    /// <param name="directory">The directory the generated files are written to.</param>
    /// <param name="fingerprint">The fingerprint of the current inputs.</param>
    /// <param name="files">The files to embed, when they can be reused.</param>
    /// <param name="warnings">The warnings the previous generation reported, to be reported again.</param>
    /// <returns>True when nothing changed, every file is still there and the remembered warnings can be read, false otherwise.</returns>
    public static bool TryReuse(string directory, string fingerprint, out IReadOnlyList<EmbeddedResourceFile> files, out IReadOnlyList<ReplayableWarning> warnings)
    {
        files = [];
        warnings = [];
        var path = Path.Join(directory, FileName);

        if (!File.Exists(path))
        {
            return false;
        }

        var lines = File.ReadAllLines(path);
        if (lines.Length < 2 || !string.Equals(lines[0], fingerprint, StringComparison.Ordinal))
        {
            return false;
        }

        var reused = new List<EmbeddedResourceFile>();
        var replayed = new List<ReplayableWarning>();
        foreach (var line in lines.Skip(1))
        {
            if (line.StartsWith(WarningPrefix, StringComparison.Ordinal))
            {
                if (!ReplayableWarning.TryDecode(line[WarningPrefix.Length..], out var warning))
                {
                    return false;
                }

                replayed.Add(warning);
                continue;
            }

            var separator = line.IndexOf('|', StringComparison.Ordinal);
            if (separator <= 0)
            {
                return false;
            }

            var file = new EmbeddedResourceFile(Path.Join(directory, Path.GetFileName(line[..separator])), line[(separator + 1)..]);
            if (!File.Exists(file.Path))
            {
                return false;
            }

            reused.Add(file);
        }

        files = reused;
        warnings = replayed;

        return true;
    }

    /// <summary>
    /// Remembers what was produced from the inputs with the given fingerprint.
    /// </summary>
    /// <param name="directory">The directory the generated files were written to.</param>
    /// <param name="fingerprint">The fingerprint of the inputs.</param>
    /// <param name="files">The files that were produced.</param>
    public static void Remember(string directory, string fingerprint, IEnumerable<EmbeddedResourceFile> files) =>
        Remember(directory, fingerprint, files, []);

    /// <summary>
    /// Remembers what was produced from the inputs with the given fingerprint, and the warnings that were reported.
    /// </summary>
    /// <param name="directory">The directory the generated files were written to.</param>
    /// <param name="fingerprint">The fingerprint of the inputs.</param>
    /// <param name="files">The files that were produced.</param>
    /// <param name="warnings">The warnings that were reported while producing them.</param>
    public static void Remember(string directory, string fingerprint, IEnumerable<EmbeddedResourceFile> files, IEnumerable<ReplayableWarning> warnings)
    {
        var content = new StringBuilder().Append(fingerprint).Append('\n');
        foreach (var file in files)
        {
            content.Append(Path.GetFileName(file.Path)).Append('|').Append(file.LogicalName).Append('\n');
        }

        foreach (var warning in warnings)
        {
            content.Append(WarningPrefix).Append(warning.Encode()).Append('\n');
        }

        // Written beside the real file and renamed over it, so an interrupted write can never leave a record that
        // is complete enough to be reused but has lost its trailing warnings.
        var path = Path.Join(directory, FileName);
        var temporary = Path.Join(directory, $"{FileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, content.ToString(), new UTF8Encoding(false));
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>
    /// Forgets what was remembered, so the next build generates again.
    /// </summary>
    /// <param name="directory">The directory the generated files are written to.</param>
    public static void Forget(string directory)
    {
        var path = Path.Join(directory, FileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
