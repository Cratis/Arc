// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.RegularExpressions;
using Cratis.Arc.ProxyGenerator.Templates;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>
/// Writes the availability tree: the modules, features, sub-features and slices of the application as nested objects, with
/// each command and read model as the full name the server knows it by. A client derives what is available at every level from
/// the parts the server reports, so it needs this structure to know which parts sit below which level.
/// </summary>
internal static partial class AvailabilityTreeWriter
{
    static readonly string[] _reservedNames = ["isAvailable", "reason"];

    /// <summary>
    /// Builds the tree from the commands and read models the generator found.
    /// </summary>
    /// <param name="commands">The command descriptors.</param>
    /// <param name="queries">The query descriptors.</param>
    /// <returns>The <see cref="Result"/>.</returns>
    internal static Result Build(IEnumerable<CommandDescriptor> commands, IEnumerable<QueryDescriptor> queries)
    {
        var root = new SortedDictionary<string, object>(StringComparer.Ordinal);
        var errors = new List<string>();
        var parts = commands.Where(_ => AvailabilityManifestWriter.HasAttribute(_.Type, "CommandAttribute"))
            .Select(_ => (_.Type, _.PartName, _.SliceLocation))
            .Concat(queries.Where(_ => AvailabilityManifestWriter.HasAttribute(_.Type, "ReadModelAttribute"))
                .Select(_ => (_.Type, _.PartName, _.SliceLocation)))
            .DistinctBy(_ => _.PartName)
            .OrderBy(_ => _.PartName, StringComparer.Ordinal);

        foreach (var (type, partName, location) in parts)
        {
            Add(root, [.. SegmentsOf(location), type.Name], partName, errors);
        }

        if (errors.Count > 0)
        {
            return new(string.Empty, errors);
        }

        var content = new StringBuilder()
            .AppendLine("/**")
            .AppendLine(" * The structure of the application for availability: modules, features, sub-features and slices, with the")
            .AppendLine(" * commands and read models as the full names the server knows them by.")
            .AppendLine(" * Pass it to `useAvailability` to navigate what is available.")
            .AppendLine(" */")
            .Append("export const availability = ");
        Write(content, root, 0);
        content.AppendLine(" as const;");
        return new(content.ToString(), errors);
    }

    static IEnumerable<string> SegmentsOf(SliceLocationDescriptor location) =>
        new[] { location.Module }
            .Concat(location.Feature.Split('.'))
            .Append(location.Slice)
            .Where(_ => _.Length > 0);

    static void Add(SortedDictionary<string, object> level, string[] segments, string partName, List<string> errors)
    {
        var path = new List<string>();
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            path.Add(segment);
            var isLeaf = index == segments.Length - 1;
            var where = string.Join('.', path);

            if (_reservedNames.Contains(segment))
            {
                errors.Add($"'{where}' (for {partName}) cannot be part of the availability tree: '{segment}' is a member of every node. Rename it.");
                return;
            }

            if (isLeaf)
            {
                if (level.ContainsKey(segment))
                {
                    errors.Add($"'{where}' is both a part ({partName}) and the name of a module, feature or slice in the availability tree. Rename one.");
                    return;
                }

                level[segment] = partName;
                return;
            }

            if (!level.TryGetValue(segment, out var child))
            {
                child = new SortedDictionary<string, object>(StringComparer.Ordinal);
                level[segment] = child;
            }

            if (child is not SortedDictionary<string, object> next)
            {
                errors.Add($"'{where}' is both a part ({child}) and the name of a module, feature or slice in the availability tree. Rename one.");
                return;
            }

            level = next;
        }
    }

    static void Write(StringBuilder content, SortedDictionary<string, object> level, int depth)
    {
        var indent = new string(' ', (depth + 1) * 4);
        content.AppendLine("{");
        var entries = level.ToList();
        for (var index = 0; index < entries.Count; index++)
        {
            var (name, value) = entries[index];
            content.Append(indent).Append(Key(name)).Append(": ");
            if (value is SortedDictionary<string, object> child)
            {
                Write(content, child, depth + 1);
            }
            else
            {
                content.Append('\'').Append(((string)value).Replace("\\", "\\\\").Replace("'", "\\'")).Append('\'');
            }

            content.AppendLine(index < entries.Count - 1 ? "," : string.Empty);
        }

        content.Append(' ', depth * 4).Append('}');
    }

    static string Key(string name) => Identifier().IsMatch(name) ? name : $"'{name.Replace("\\", "\\\\").Replace("'", "\\'")}'";

    [GeneratedRegex("^[A-Za-z_$][A-Za-z0-9_$]*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Identifier();

    /// <summary>
    /// The result of building the tree.
    /// </summary>
    /// <param name="Content">The TypeScript module; empty when there are errors.</param>
    /// <param name="Errors">What prevents a tree from being written, such as a name a node uses itself.</param>
    internal sealed record Result(string Content, IReadOnlyList<string> Errors);
}
