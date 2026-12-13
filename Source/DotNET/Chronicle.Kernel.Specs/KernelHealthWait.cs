// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace Cratis.Arc.Chronicle;

/// <summary>
/// Waits until the kernel answers its health endpoint over HTTPS, with the self-signed certificate of the development image.
/// </summary>
/// <param name="port">The port of the kernel inside the container.</param>
public sealed class KernelHealthWait(ushort port) : IWaitUntil
{
    /// <inheritdoc/>
    public async Task<bool> UntilAsync(IContainer container)
    {
        var uri = new UriBuilder(Uri.UriSchemeHttps, container.Hostname, container.GetMappedPublicPort(port), "/health").Uri;

#pragma warning disable MA0039 // Do not write your own certificate validation method
        using var handler = new HttpClientHandler
        {
            // Accept the self-signed development certificate the kernel generates (specifications only).
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
#pragma warning restore MA0039 // Do not write your own certificate validation method

#pragma warning disable CA5400 // HttpClient may be created without enabling CheckCertificateRevocationList
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };
#pragma warning restore CA5400 // HttpClient may be created without enabling CheckCertificateRevocationList

        try
        {
            using var response = await client.GetAsync(uri);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }
}
