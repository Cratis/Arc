// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Http.for_StaticFilesMiddleware.when_invoking;

public class and_the_path_contains_a_link
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows may require an elevated process.", SkipWhen = nameof(IsWindows))]
    [InlineData("/linked.html")]
    [InlineData("/linked-directory/asset.html")]
    [InlineData("/defaults/")]
    public async Task should_leave_linked_assets_unserved(string requestPath)
    {
        var root = Directory.CreateTempSubdirectory("arc_static_files_");
        try
        {
            ArrangePublicAssets(root.FullName);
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

            served.ShouldBeFalse();
            response.StatusCode.ShouldEqual(HttpStatusCode.NotFound);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    static void ArrangePublicAssets(string root)
    {
        var assets = Directory.CreateDirectory(Path.Combine(root, "assets"));
        var asset = Path.Combine(assets.FullName, "asset.html");
        File.WriteAllText(asset, "Public asset");
        File.CreateSymbolicLink(Path.Combine(root, "linked.html"), asset);
        Directory.CreateSymbolicLink(Path.Combine(root, "linked-directory"), assets.FullName);
        var defaults = Directory.CreateDirectory(Path.Combine(root, "defaults"));
        File.CreateSymbolicLink(Path.Combine(defaults.FullName, "index.html"), asset);
    }
}
