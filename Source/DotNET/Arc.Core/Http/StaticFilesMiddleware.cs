// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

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

    static string? FindDefaultFile(string root, string realRoot, string directory, IEnumerable<string> defaultFileNames)
    {
        foreach (var name in defaultFileNames)
        {
            var path = StaticFilePath.InRoot(root, realRoot, Path.Combine(directory, name));
            if (path is not null && File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    static async Task ServeFileAsync(HttpListenerContext context, string filePath, SafeFileHandle file)
    {
        context.Response.ContentType = MimeTypes.GetMimeTypeFromPath(filePath);
        context.Response.ContentLength64 = RandomAccess.GetLength(file);

        await using var fileStream = new FileStream(file, FileAccess.Read);
        await fileStream.CopyToAsync(context.Response.OutputStream);
    }

    async Task<bool> TryServeStaticFileAsync(HttpListenerContext context, string requestPath)
    {
        logger.CheckingConfigurations(_staticFileConfigurations.Count);

        foreach (var config in _staticFileConfigurations)
        {
            var relativePath = GetRelativePath(requestPath, config.RequestPath);
            if (relativePath is not null && await TryServeFromAsync(context, config, relativePath))
            {
                return true;
            }
        }

        return false;
    }

    async Task<bool> TryServeFromAsync(HttpListenerContext context, StaticFileOptions config, string relativePath)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(GetAbsoluteFileSystemPath(config.FileSystemPath)));
        var realRoot = StaticFilePath.RealRoot(root);
        if (realRoot is null)
        {
            logger.StaticFileRootUnavailable(root);
            return false;
        }

        var candidatePath = Path.Combine(root, relativePath.TrimStart('/'));
        var filePath = StaticFilePath.InRoot(root, realRoot, candidatePath);
        if (filePath is null)
        {
            logger.StaticFileNotFound(candidatePath, false, false);
            return false;
        }

        var directoryExists = Directory.Exists(filePath);
        if (directoryExists && config.ServeDefaultFiles)
        {
            filePath = FindDefaultFile(root, realRoot, filePath, config.DefaultFileNames) ?? filePath;
        }

        var fileExists = File.Exists(filePath);
        using var file = fileExists ? StaticFilePath.OpenInRoot(realRoot, filePath) : null;
        if (file is null)
        {
            logger.StaticFileNotFound(filePath, directoryExists, fileExists);
            return false;
        }

        logger.ServingStaticFile(filePath);
        await ServeFileAsync(context, filePath, file);
        return true;
    }
}
