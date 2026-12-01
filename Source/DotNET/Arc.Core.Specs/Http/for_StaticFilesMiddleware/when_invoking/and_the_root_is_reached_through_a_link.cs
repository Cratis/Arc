// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Http.for_StaticFilesMiddleware.when_invoking;

public class and_the_root_is_reached_through_a_link
{
    const string Content = "Public asset";

    public static bool IsWindows => OperatingSystem.IsWindows();

    [Theory(Skip = "Creating symbolic links on Windows may require an elevated process.", SkipWhen = nameof(IsWindows))]
    [InlineData("linked-root", false)]
    [InlineData("linked-parent/site", true)]
    public async Task should_serve_only_from_a_root_that_is_not_itself_a_link(string configuredRoot, bool expectedServed)
    {
        var workspace = Directory.CreateTempSubdirectory("arc_static_files_");
        try
        {
            var site = Directory.CreateDirectory(Path.Combine(workspace.FullName, "real", "site"));
            await File.WriteAllTextAsync(Path.Combine(site.FullName, "asset.html"), Content, TestContext.Current.CancellationToken);
            Directory.CreateSymbolicLink(Path.Combine(workspace.FullName, "linked-root"), site.FullName);
            Directory.CreateSymbolicLink(Path.Combine(workspace.FullName, "linked-parent"), site.Parent!.FullName);
            var middleware = new StaticFilesMiddleware(NullLogger<StaticFilesMiddleware>.Instance);
            middleware.AddConfiguration(new StaticFileOptions { FileSystemPath = Path.Combine(workspace.FullName, configuredRoot) });

            var (served, status, content) = await Request(middleware, "/asset.html");

            served.ShouldEqual(expectedServed);
            status.ShouldEqual(expectedServed ? HttpStatusCode.OK : HttpStatusCode.NotFound);
            if (expectedServed)
            {
                content.ShouldEqual(Content);
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    static async Task<(bool Served, HttpStatusCode Status, string Content)> Request(StaticFilesMiddleware middleware, string requestPath)
    {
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
        return (served, response.StatusCode, await response.Content.ReadAsStringAsync(timeout.Token));
    }
}
