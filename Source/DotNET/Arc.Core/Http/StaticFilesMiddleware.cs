// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Http;

/// <summary>
/// Middleware for serving static files.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="StaticFilesMiddleware"/> class.
/// </remarks>
/// <param name="logger">The logger for the middleware.</param>
public class StaticFilesMiddleware(ILogger<StaticFilesMiddleware> logger) : IHttpRequestMiddleware
{
    readonly List<StaticFileOptions> _staticFileConfigurations = [];

    /// <summary>
    /// Adds a static file configuration to the middleware.
    /// </summary>
    /// <param name="options">The options for static file serving.</param>
    public void AddConfiguration(StaticFileOptions options)
    {
        MimeTypes.AddMappings(options.ContentTypeMappings);
        _staticFileConfigurations.Add(options);
    }

    /// <inheritdoc/>
    public async Task<bool> InvokeAsync(HttpListenerContext context, HttpRequestDelegate next)
    {
        var method = context.Request.HttpMethod;
        var requestPath = context.Request.Url?.AbsolutePath ?? "/";

        // Only handle GET requests
        if (method != "GET")
        {
            return await next(context);
        }

        logger.AttemptingStaticFile(requestPath);

        if (await TryServeStaticFileAsync(context, requestPath))
        {
            return true;
        }

        return await next(context);
    }

    static string? GetRelativePath(string requestPath, string configuredRequestPath)
    {
        if (string.IsNullOrEmpty(configuredRequestPath) || configuredRequestPath == "/")
        {
            return requestPath;
        }

        var normalizedConfigPath = configuredRequestPath.TrimEnd('/');
        if (requestPath.Equals(normalizedConfigPath, StringComparison.OrdinalIgnoreCase) ||
            requestPath.StartsWith(normalizedConfigPath + "/", StringComparison.OrdinalIgnoreCase))
        {
            return requestPath[normalizedConfigPath.Length..];
        }

        return null;
    }

    static string GetAbsoluteFileSystemPath(string fileSystemPath)
    {
        if (Path.IsPathRooted(fileSystemPath))
        {
            return fileSystemPath;
        }

        // Use current directory first (typical for development with dotnet run)
        // Fall back to AppContext.BaseDirectory if not found
        var currentDirPath = Path.Combine(Directory.GetCurrentDirectory(), fileSystemPath);
        if (Directory.Exists(currentDirPath))
        {
            return currentDirPath;
        }

        return Path.Combine(AppContext.BaseDirectory, fileSystemPath);
    }

    static string? FindDefaultFile(string root, string directory, IEnumerable<string> defaultFileNames)
    {
        foreach (var name in defaultFileNames)
        {
            var path = StaticFilePath.InRoot(root, Path.Combine(directory, name));
            if (path is not null && File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    static async Task ServeFileAsync(HttpListenerContext context, string filePath)
    {
        context.Response.ContentType = MimeTypes.GetMimeTypeFromPath(filePath);
        context.Response.ContentLength64 = new FileInfo(filePath).Length;

        await using var fileStream = File.OpenRead(filePath);
        await fileStream.CopyToAsync(context.Response.OutputStream);
    }

    async Task<bool> TryServeStaticFileAsync(HttpListenerContext context, string requestPath)
    {
        logger.CheckingConfigurations(_staticFileConfigurations.Count);

        foreach (var config in _staticFileConfigurations)
        {
            var relativePath = GetRelativePath(requestPath, config.RequestPath);
            if (relativePath is null)
            {
                continue;
            }

            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(GetAbsoluteFileSystemPath(config.FileSystemPath)));
            var candidatePath = Path.Combine(root, relativePath.TrimStart('/'));
            var filePath = StaticFilePath.InRoot(root, candidatePath);
            if (filePath is null)
            {
                logger.StaticFileNotFound(candidatePath, false, false);
                continue;
            }

            var directoryExists = Directory.Exists(filePath);
            if (directoryExists && config.ServeDefaultFiles)
            {
                filePath = FindDefaultFile(root, filePath, config.DefaultFileNames) ?? filePath;
            }

            var fileExists = File.Exists(filePath);
            if (fileExists)
            {
                logger.ServingStaticFile(filePath);
                await ServeFileAsync(context, filePath);
                return true;
            }

            logger.StaticFileNotFound(filePath, directoryExists, fileExists);
        }

        return false;
    }
}
