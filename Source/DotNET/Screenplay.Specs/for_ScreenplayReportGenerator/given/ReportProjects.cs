// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;

internal static class ReportProjects
{
    public static DotNetProjectCompilation For(Compilation compilation, string? sourceRoot = null) => new()
    {
        Name = compilation.AssemblyName!,
        Compilation = compilation,
        AuthoredSyntaxTrees = compilation.SyntaxTrees.ToHashSet(),
        SourceRoot = sourceRoot
    };

    public static DotNetProjectCompilation WithSourcePaths(Compilation compilation, string? sourceRoot = null) => For(compilation, sourceRoot) with
    {
        SourceContext = DotNetSourcePaths.Create(
            compilation.AssemblyName!,
            new() { DisplayRoot = DotNetSourceDisplayRoot.Project, CasePolicy = DotNetSourcePathCasePolicy.Ordinal },
            compilation.SyntaxTrees.Select(tree => DocumentFor(tree, sourceRoot)))
    };

    public static (string Path, string Text)[] LibrarySources() =>
    [
        ("Library/Authors/Registration/Registration.cs", LibrarySource.AuthorRegistration),
        ("Library/Authors/Listing/Listing.cs", LibrarySource.AuthorListing),
        ("Library/Lending/Reserving/Reserving.cs", LibrarySource.Reserving),
        ("Library/Lending/Notifications/Notifications.cs", LibrarySource.Notifications)
    ];

    static DotNetSourceDocument DocumentFor(SyntaxTree tree, string? sourceRoot)
    {
        var path = sourceRoot is null ? tree.FilePath : Path.GetRelativePath(sourceRoot, tree.FilePath).Replace('\\', '/');
        return new() { SyntaxTree = tree, ProjectRelativePath = path, WorkspaceRelativePath = path };
    }
}
