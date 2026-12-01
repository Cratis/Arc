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
    const int MaxLinkDepth = 40;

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

    /// <summary>
    /// Gets the real location of a root, with links in the directories above it resolved.
    /// </summary>
    /// <param name="root">The trusted, normalized root.</param>
    /// <returns>The real root, or null if the root is itself a link or reparse point or cannot be resolved.</returns>
    internal static string? RealRoot(string root)
    {
        try
        {
            if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
            {
                return null;
            }

            return OperatingSystem.IsWindows() ? OpenedFilePath.OfWindowsDirectory(root) : RealPath(root, 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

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
    /// <remarks>
    /// The operating system reports the opened file's name as stored on disk. Windows and macOS file systems ignore
    /// case by default, so a root configured with a case variant still contains it.
    /// </remarks>
    /// <param name="realRoot">The real root.</param>
    /// <param name="path">The real path to check.</param>
    /// <returns>True if the path lies beneath the root.</returns>
    static bool IsBeneath(string realRoot, string path)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var prefix = Path.EndsInDirectorySeparator(realRoot) ? realRoot : realRoot + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, comparison);
    }

    static string RealPath(string path, int depth)
    {
        if (depth > MaxLinkDepth)
        {
            throw new IOException($"Too many levels of links while resolving '{path}'.");
        }

        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var resolved = Path.GetPathRoot(fullPath) ?? string.Empty;
        foreach (var component in fullPath[resolved.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            resolved = Path.Combine(resolved, component);
            var target = Directory.ResolveLinkTarget(resolved, returnFinalTarget: true);
            if (target is not null)
            {
                resolved = RealPath(target.FullName, depth + 1);
            }
        }

        return Path.TrimEndingDirectorySeparator(resolved);
    }
}
