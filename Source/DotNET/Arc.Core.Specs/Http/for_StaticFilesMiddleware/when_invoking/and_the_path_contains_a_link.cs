// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Http.for_StaticFilesMiddleware.when_invoking;

public class and_the_path_contains_a_link
{
    const string PublicContent = "Public asset";

    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows may require an elevated process.", SkipWhen = nameof(IsWindows))]
    [InlineData("/linked.html", true)]
    [InlineData("/linked-directory/asset.html", true)]
    [InlineData("/defaults/", true)]
    [InlineData("/escaped.html", false)]
    [InlineData("/escaped-directory/asset.html", false)]
    [InlineData("/escaped-defaults/", false)]
    public async Task should_serve_only_assets_resolved_inside_the_root(string requestPath, bool expectedServed)
    {
        var workspace = Directory.CreateTempSubdirectory("arc_static_files_");
        try
        {
            var root = Directory.CreateDirectory(Path.Combine(workspace.FullName, "root"));
            ArrangeAssets(root.FullName);
            var middleware = new StaticFilesMiddleware(NullLogger<StaticFilesMiddleware>.Instance);
            middleware.AddConfiguration(new StaticFileOptions { FileSystemPath = root.FullName });

            var (server, port) = HttpListenerPorts.StartOnFreePort(candidatePort =>
            {
                var httpListener = new HttpListener();
                httpListener.Prefixes.Add($"http://127.0.0.1:{candidatePort}/");
                return httpListener;
            });
            using var listener = server;
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var responseTask = client.GetAsync($"http://127.0.0.1:{port}{requestPath}", timeout.Token);
            var request = await listener.GetContextAsync().WaitAsync(timeout.Token);
            var served = await middleware.InvokeAsync(request, context =>
            {
                context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                context.Response.Close();
                return Task.FromResult(false);
            });
            if (served)
            {
                request.Response.Close();
            }

            using var response = await responseTask;

            served.ShouldEqual(expectedServed);
            response.StatusCode.ShouldEqual(expectedServed ? HttpStatusCode.OK : HttpStatusCode.NotFound);
            if (expectedServed)
            {
                (await response.Content.ReadAsStringAsync(timeout.Token)).ShouldEqual(PublicContent);
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    static void ArrangeAssets(string root)
    {
        var version = Directory.CreateDirectory(Path.Combine(root, "..2026_x"));
        File.WriteAllText(Path.Combine(version.FullName, "asset.html"), PublicContent);
        Directory.CreateSymbolicLink(Path.Combine(root, "..data"), "..2026_x");
        File.CreateSymbolicLink(Path.Combine(root, "linked.html"), Path.Combine("..data", "asset.html"));
        Directory.CreateSymbolicLink(Path.Combine(root, "linked-directory"), "..data");
        var defaults = Directory.CreateDirectory(Path.Combine(root, "defaults"));
        File.CreateSymbolicLink(Path.Combine(defaults.FullName, "index.html"), Path.Combine("..", "..data", "asset.html"));

        var outside = Directory.CreateDirectory(root + "-outside");
        var secret = Path.Combine(outside.FullName, "asset.html");
        File.WriteAllText(secret, "Private asset");
        File.CreateSymbolicLink(Path.Combine(root, "escaped.html"), secret);
        Directory.CreateSymbolicLink(Path.Combine(root, "escaped-directory"), outside.FullName);
        var escapedDefaults = Directory.CreateDirectory(Path.Combine(root, "escaped-defaults"));
        File.CreateSymbolicLink(Path.Combine(escapedDefaults.FullName, "index.html"), secret);
    }
}
