// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator;

/// <summary>Enumerates the files of an output tree without leaving it through a link.</summary>
static class OutputTreeScan
{
    /// <summary>
    /// Finds files below a root, skipping every descendant directory that is a symbolic link or reparse point.
    /// </summary>
    /// <param name="root">The output root. The root itself may be a link.</param>
    /// <param name="searchPattern">The file name pattern.</param>
    /// <returns>The files that live inside the tree.</returns>
    internal static IEnumerable<string> GetFiles(string root, string searchPattern)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            foreach (var file in Directory.GetFiles(directory, searchPattern).Where(_ => !IsLinkedFile(_))) yield return file;
            foreach (var child in Directory.GetDirectories(directory).Where(_ => !IsLink(_))) pending.Push(child);
        }
    }

    /// <summary>
    /// Checks whether a file path is a symbolic link or reparse point, whatever it points at.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns><see langword="true"/> if the path itself is a link; otherwise <see langword="false"/>.</returns>
    internal static bool IsLinkedFile(string path)
    {
        var info = new FileInfo(path);
        return (int)info.Attributes != -1 && (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null);
    }

    static bool IsLink(string directory) =>
        new DirectoryInfo(directory).Attributes.HasFlag(FileAttributes.ReparsePoint) || new DirectoryInfo(directory).LinkTarget is not null;
}
