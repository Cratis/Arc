// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http;

/// <summary>
/// Resolves existing paths contained in a trusted static file root.
/// </summary>
/// <remarks>
/// The root and its contents must not be writable by untrusted users. This check does not prevent a concurrent replacement of a path component.
/// </remarks>
static class StaticFilePath
{
    /// <summary>
    /// Gets the absolute path if it is the root or an existing descendant without links or reparse points.
    /// </summary>
    /// <param name="root">The trusted, normalized root.</param>
    /// <param name="path">The candidate path.</param>
    /// <returns>The checked path, or null if it cannot be served.</returns>
    internal static string? InRoot(string root, string path)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (fullPath == root)
        {
            return root;
        }

        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

        // The candidate is built from the same root. Do not assume that a case variant names the same directory.
        if (!fullPath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var current = root;
            foreach (var component in fullPath[prefix.Length..].Split(Path.DirectorySeparatorChar))
            {
                current = Path.Combine(current, component);
                if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                {
                    return null;
                }
            }

            return fullPath;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
