// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Sockets;

namespace Cratis.Arc.Connections;

/// <summary>
/// Represents a <see cref="DelegatingHandler"/> that sends a request once more when the connection closed before a response arrived.
/// </summary>
/// <remarks>
/// A server can close an idle connection just as it is reused, and .NET does not resend a request whose body has been sent.
/// The endpoint can therefore receive the same request twice. A response counts as arrived when all of its headers have been read.
/// A proxy that closes the connection before answering is treated the same way.
/// </remarks>
/// <param name="innerHandler">The handler that sends the request.</param>
class ResendOnClosedConnectionHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
{
    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var requestUri = request.RequestUri;
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException error) when (ClosedBeforeResponse(error) && ReferenceEquals(request.RequestUri, requestUri) && !cancellationToken.IsCancellationRequested)
        {
            // The inner handler assigns a new URI when it follows a redirect, even to the same address. Then the endpoint has answered,
            // and the request is not sent again.
            return await base.SendAsync(request, cancellationToken);
        }
    }

    static bool ClosedBeforeResponse(HttpRequestException error) => error.HttpRequestError switch
    {
        HttpRequestError.ResponseEnded => true,
        HttpRequestError.Unknown => error.InnerException is IOException
        {
            InnerException: SocketException
            {
                SocketErrorCode: SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown
            }
        },
        _ => false
    };
}
