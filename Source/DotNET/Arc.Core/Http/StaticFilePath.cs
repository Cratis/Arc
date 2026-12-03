// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Win32.SafeHandles;

namespace Cratis.Arc.Http;

/// <summary>
/// Resolves existing paths contained in a trusted static file root.
/// </summary>
/// <remarks>
/// The root and its contents must not be writable by untrusted users. The path checks alone do not prevent a
/// concurrent replacement of a path component; <see cref="OpenInRoot"/> closes that gap by checking where the opened
/// file really is before it is served.
/// </remarks>
static class StaticFilePath
{
    /// <summary>
    /// Gets the absolute path if it is the root or an existing descendant within the real root.
    /// </summary>
    /// <param name="root">The trusted, normalized root.</param>
    /// <param name="realRoot">The resolved location of the trusted root.</param>
    /// <param name="path">The candidate path.</param>
    /// <returns>The checked path, or null if it cannot be served.</returns>
    internal static string? InRoot(string root, string realRoot, string path)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (fullPath == root)
        {
            return root;
        }

        if (!IsBeneath(root, fullPath))
        {
            return null;
        }

        var resolved = OpenedFilePath.OfExistingPath(fullPath);
        return resolved is not null && (resolved == realRoot || IsBeneath(realRoot, resolved)) ? fullPath : null;
    }

    /// <summary>
    /// Gets the real location of the configured root, including when it is itself a link.
    /// </summary>
    /// <param name="root">The trusted, normalized root.</param>
    /// <returns>The real root, or null if the directory cannot be resolved.</returns>
    internal static string? RealRoot(string root) => Directory.Exists(root) ? OpenedFilePath.OfExistingPath(root) : null;

    /// <summary>
    /// Opens a file for reading only if the file the operating system opened lies beneath the real root.
    /// </summary>
    /// <param name="realRoot">The real root from <see cref="RealRoot"/>.</param>
    /// <param name="path">The checked path of the file.</param>
    /// <returns>The open file, or null if it cannot be opened or was found outside the root.</returns>
    internal static SafeFileHandle? OpenInRoot(string realRoot, string path)
    {
        SafeFileHandle? handle = null;
        try
        {
            handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var openedPath = OpenedFilePath.Of(handle);
            if (openedPath is null || !IsBeneath(realRoot, openedPath))
            {
                return null;
            }

            var opened = handle;
            handle = null;
            return opened;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            handle?.Dispose();
        }
    }

    /// <summary>
    /// Checks whether a real path lies beneath the real root.
    /// </summary>
    /// <param name="realRoot">The real root.</param>
    /// <param name="path">The real path to check.</param>
    /// <returns>True if the path lies beneath the root.</returns>
    static bool IsBeneath(string realRoot, string path)
    {
        // Even Windows and macOS can have case-sensitive directories.
        var prefix = Path.EndsInDirectorySeparator(realRoot) ? realRoot : realRoot + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.Ordinal);
    }
}
