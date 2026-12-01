// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http.for_StaticFilePath.when_opening_in_root;

public class and_a_component_was_replaced_by_a_link
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows may require an elevated process.", SkipWhen = nameof(IsWindows))]
    [InlineData("swapped/secret.html", false)]
    [InlineData("assets/asset.html", true)]
    public void should_open_only_files_inside_the_real_root(string relativePath, bool expectedOpened)
    {
        var workspace = Directory.CreateTempSubdirectory("arc_static_files_");
        try
        {
            var root = Directory.CreateDirectory(Path.Combine(workspace.FullName, "root"));
            var assets = Directory.CreateDirectory(Path.Combine(root.FullName, "assets"));
            File.WriteAllText(Path.Combine(assets.FullName, "asset.html"), "Public asset");
            var outside = Directory.CreateDirectory(Path.Combine(workspace.FullName, "outside"));
            File.WriteAllText(Path.Combine(outside.FullName, "secret.html"), "Secret");

            // Stands in for a component swapped for a link after the path checks ran.
            Directory.CreateSymbolicLink(Path.Combine(root.FullName, "swapped"), outside.FullName);
            var realRoot = StaticFilePath.RealRoot(root.FullName);

            using var file = StaticFilePath.OpenInRoot(realRoot!, Path.Combine(root.FullName, relativePath));

            (file is not null).ShouldEqual(expectedOpened);
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
