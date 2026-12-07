// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

/// <summary>
/// Returns, for each absolute file write, the same file spelled by its real path, when that spelling differs.
/// IncrementalClean compares file writes by spelling: a build through a symbolic link records the given spelling, while
/// a build through the real path records the real one, so each build otherwise sees the other's files as stale.
/// A real path is only returned when every directory on the way resolves, so it always names the very same file.
/// </summary>
public class CratisProxyGeneratorRealPathFileWrites : Task
{
    const int MaximumLinkDepth = 40;
    const string CharactersToEscape = "%*?@$();'";
    static readonly PropertyInfo LinkTargetProperty = typeof(FileSystemInfo).GetProperty("LinkTarget");

    /// <summary>Gets or sets the file writes to resolve.</summary>
    [Required]
    public ITaskItem[] FileWrites { get; set; }

    /// <summary>Gets the real path spelling of each file write whose spelling differs.</summary>
    [Output]
    public ITaskItem[] RealPathFileWrites { get; private set; }

    /// <inheritdoc/>
    public override bool Execute()
    {
        var realDirectories = new Dictionary<string, string>(StringComparer.Ordinal);
        var realPaths = new List<ITaskItem>();
        if (LinkTargetProperty is null)
        {
            RealPathFileWrites = realPaths.ToArray();
            return true;
        }

        foreach (var fileWrite in FileWrites)
        {
            // Relative file writes are resolved from the working directory, which is already the real path.
            var path = fileWrite.ItemSpec;
            if (!Path.IsPathRooted(path) || !IsSafe(path))
            {
                continue;
            }

            // MSBuild collapses '.' and '..' textually before it compares or deletes file writes, so resolve that same path.
            path = Path.GetFullPath(path);

            var directory = Path.GetDirectoryName(path);
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(name))
            {
                continue;
            }

            if (!realDirectories.TryGetValue(directory, out var realDirectory))
            {
                realDirectory = Resolve(directory, 0);
                realDirectories[directory] = realDirectory;
            }

            if (realDirectory is null)
            {
                continue;
            }

            var realPath = Path.Combine(realDirectory, name);
            if (IsSafe(realPath) && !string.Equals(realPath, path, StringComparison.Ordinal))
            {
                realPaths.Add(new TaskItem(Escape(realPath)));
            }
        }

        RealPathFileWrites = realPaths.ToArray();
        return true;
    }

    /// <summary>
    /// Resolves a directory to its real path the way the operating system does: segment by segment, following each
    /// symbolic link, with '..' taken relative to the resolved parent. Returns null when any segment cannot be resolved.
    /// </summary>
    static string Resolve(string path, int depth)
    {
        var root = Path.GetPathRoot(path);
        if (depth > MaximumLinkDepth || string.IsNullOrEmpty(root))
        {
            return null;
        }

        var current = root;
        foreach (var segment in path.Substring(root.Length).Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                current = Path.GetDirectoryName(current) ?? current;
                continue;
            }

            var next = Path.Combine(current, segment);
            if (LinkTargetProperty.GetValue(new FileInfo(next)) is string target)
            {
                current = Resolve(Path.IsPathRooted(target) ? target : Path.Combine(current, target), depth + 1);
                if (current is null)
                {
                    return null;
                }
            }
            else if (Directory.Exists(next))
            {
                current = next;
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    /// <summary>
    /// A link target may hold characters that MSBuild does not carry through unchanged: it turns a backslash into a
    /// directory separator, and the file write list is stored one path per line. Such a path is never recorded.
    /// </summary>
    static bool IsSafe(string path)
    {
        foreach (var character in path)
        {
            if (character == '\\' || char.IsControl(character))
            {
                return false;
            }
        }

        return true;
    }

    static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (CharactersToEscape.IndexOf(character) >= 0)
            {
                escaped.Append('%').Append(((int)character).ToString("x2"));
            }
            else
            {
                escaped.Append(character);
            }
        }

        return escaped.ToString();
    }
}
