// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Screens;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.Emission.Slices;

/// <summary>
/// Arranges slices into the module and feature tree of a Screenplay document.
/// </summary>
/// <param name="naming">The <see cref="IScreenplayNaming"/> used for name conversion.</param>
public class SliceTreeBuilder(IScreenplayNaming naming)
{
    /// <summary>
    /// Gets the reporter for screen references withheld during emission.
    /// </summary>
    public ScreenplayDiagnostics Diagnostics { get; init; } = new();

    /// <summary>Gets the module and features each namespace was placed under while building.</summary>
    internal Dictionary<string, string[]> Containers { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Builds the module holding every slice, nesting features after the namespace segments of each slice.
    /// </summary>
    /// <param name="slices">The slices to arrange, keyed on the namespace they live in.</param>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <returns>The modules of the document.</returns>
    public IEnumerable<ModuleSyntax> Build(IEnumerable<PlacedSlice> slices, string moduleName, int segmentsToSkip)
    {
        var scoped = slices.Select(placed => (Placed: placed, Scope: ScopeOf(placed, moduleName, segmentsToSkip))).ToList();

        return BuildTree(new ScreenReferenceScopes(scoped, naming, Diagnostics).Apply(), moduleName, segmentsToSkip);
    }

    /// <summary>
    /// Builds one module per outermost namespace segment, nesting features after the segments below it.
    /// </summary>
    /// <param name="slices">The slices to arrange, keyed on the namespace they live in.</param>
    /// <param name="fallbackName">The name a slice with nothing left of its namespace is gathered under.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <returns>The modules of the document, ordered by name.</returns>
    /// <remarks>
    /// A slice belongs to a namespace rather than to a project - the same namespace is deliberately joined across
    /// every project declaring a part of it - so the outermost segment is what an application written as several
    /// projects is actually divided by, and the assembly names are not. It is also the division a reader already
    /// sees, because the segment every namespace of one bounded context begins with is the name that context goes by.
    /// </remarks>
    public IEnumerable<ModuleSyntax> BuildPerNamespaceRoot(IEnumerable<PlacedSlice> slices, string fallbackName, int segmentsToSkip)
    {
        var scoped = slices.Select(placed => (Placed: placed, Scope: ScopeOf(placed, RootOf(placed.Namespace, fallbackName, segmentsToSkip), segmentsToSkip))).ToList();

        return
        [
            .. new ScreenReferenceScopes(scoped, naming, Diagnostics).Apply()
                .GroupBy(_ => RootOf(_.Namespace, fallbackName, segmentsToSkip), StringComparer.Ordinal)
                .OrderBy(_ => _.Key, StringComparer.Ordinal)
                .SelectMany(group => BuildTree(group, group.Key, segmentsToSkip))
        ];
    }

    IEnumerable<ModuleSyntax> BuildTree(IEnumerable<PlacedSlice> slices, string moduleName, int segmentsToSkip)
    {
        var root = new FeatureNode();

        foreach (var placed in slices)
        {
            var path = GetFeaturePath(placed.Namespace, moduleName, segmentsToSkip);
            root.Resolve(path).Slices.Add(placed.Slice);
            Containers[placed.Namespace] = [moduleName, .. path];
        }

        var features = root.BuildChildren();

        return features.Length == 0 ? [] : [new ModuleSyntax(moduleName, [], features, SourceLocation.Start)];
    }

    string[] ScopeOf(PlacedSlice placed, string moduleName, int segmentsToSkip) =>
        [moduleName, .. GetFeaturePath(placed.Namespace, moduleName, segmentsToSkip), placed.Slice.Name];

    /// <summary>
    /// Resolves the module a slice is gathered under.
    /// </summary>
    /// <param name="namespace">The namespace of the slice.</param>
    /// <param name="fallbackName">The name to use when the namespace has no segment left.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <returns>The name of the module.</returns>
    string RootOf(string @namespace, string fallbackName, int segmentsToSkip)
    {
        var segments = @namespace
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Skip(segmentsToSkip)
            .ToArray();

        return segments.Length == 0 ? fallbackName : naming.ToDeclarationName(segments[0]);
    }

    /// <summary>
    /// Resolves the feature path a slice is placed under, excluding the slice itself.
    /// </summary>
    /// <param name="namespace">The namespace of the slice.</param>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <returns>The feature names, outermost first.</returns>
    string[] GetFeaturePath(string @namespace, string moduleName, int segmentsToSkip)
    {
        var segments = @namespace
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Skip(segmentsToSkip)
            .Select(naming.ToDeclarationName)
            .ToArray();

        if (segments.Length > 1 && string.Equals(segments[0], moduleName, StringComparison.Ordinal))
        {
            segments = [.. segments.Skip(1)];
        }

        return segments.Length switch
        {
            0 => [moduleName],
            1 => [segments[0]],
            _ => [.. segments[..^1]]
        };
    }

    /// <summary>
    /// Represents a node while the feature tree is being assembled.
    /// </summary>
    sealed class FeatureNode
    {
        public SortedDictionary<string, FeatureNode> Children { get; } = new(StringComparer.Ordinal);

        public List<SliceSyntax> Slices { get; } = [];

        public FeatureNode Resolve(IEnumerable<string> path)
        {
            var current = this;
            foreach (var segment in path)
            {
                if (!current.Children.TryGetValue(segment, out var child))
                {
                    child = new FeatureNode();
                    current.Children[segment] = child;
                }

                current = child;
            }

            return current;
        }

        public FeatureSyntax[] BuildChildren() =>
            [.. Children.Select(_ => new FeatureSyntax(
                _.Key,
                _.Value.BuildChildren(),
                [.. SliceDependencyOrder.Apply(_.Value.Slices)],
                SourceLocation.Start))];
    }
}
