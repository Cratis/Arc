// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>Lets an isolated request read the body, and gives the operation the same body afterward.</summary>
internal sealed class OperationBody : IDisposable
{
    const int MemoryThreshold = 30 * 1024;

    readonly HttpRequest _request;
    readonly FileBufferingReadStream? _buffer;
    readonly long? _position;

    /// <summary>Initializes a new instance of the <see cref="OperationBody"/> class.</summary>
    /// <param name="context">The original request context.</param>
    internal OperationBody(HttpContext context)
    {
        _request = context.Request;
        if (context.Response.HasStarted || context.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
        {
            // A started response can belong to a connection that overlapping operations share.
            Isolated = Stream.Null;
        }
        else if (_request.Body.CanSeek)
        {
            Isolated = _request.Body;
            _position = Isolated.Position;
        }
        else
        {
            // The reader can hold bytes that it has already taken from the stream. Reading the stream would miss them.
            Isolated = _buffer = new FileBufferingReadStream(_request.BodyReader.AsStream(leaveOpen: true), MemoryThreshold);
        }
    }

    /// <summary>Gets the body for the isolated request.</summary>
    internal Stream Isolated { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_position is { } position)
        {
            Isolated.Position = position;
        }
        else if (_buffer?.Length == 0)
        {
            // Nothing was read, so the operation keeps the original body.
            _buffer.Dispose();
        }
        else if (_buffer is not null)
        {
            _buffer.Position = 0;
            _request.Body = _buffer;
            _request.HttpContext.Response.RegisterForDispose(_buffer);
        }
    }
}
