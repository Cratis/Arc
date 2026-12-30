// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json;
using System.Threading.Channels;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.given;

/// <summary>An SSE stream being read, frame by frame.</summary>
/// <param name="response">The response that carries the stream.</param>
/// <param name="json">The serializer options of the server.</param>
public sealed class OpenStream(HttpResponseMessage response, JsonSerializerOptions json) : IDisposable
{
    readonly Channel<ObservableQueryHubMessage> _frames = Channel.CreateUnbounded<ObservableQueryHubMessage>();
    Task? _reading;

    /// <summary>Gets the status the replica answered with.</summary>
    public HttpStatusCode Status => response.StatusCode;

    /// <summary>
    /// Reads frames until one matches, or fails after ten seconds.
    /// </summary>
    /// <param name="matches">What the frame must be.</param>
    /// <returns>The frame.</returns>
    public async Task<ObservableQueryHubMessage> Next(Func<ObservableQueryHubMessage, bool> matches)
    {
        _reading ??= Read();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        for (; ;)
        {
            var frame = await _frames.Reader.ReadAsync(timeout.Token);
            if (matches(frame)) return frame;
        }
    }

    /// <summary>
    /// Reads until the result of a query carries the given value.
    /// </summary>
    /// <param name="queryId">The query.</param>
    /// <param name="value">The first value of its data.</param>
    /// <returns>Awaitable task.</returns>
    public Task Result(string queryId, int value) => Next(frame =>
        frame.Type == ObservableQueryHubMessageType.QueryResult && frame.QueryId == queryId &&
        ((JsonElement)frame.Payload!).GetProperty("data").EnumerateArray().Select(item => item.GetInt32()).Contains(value));

    /// <inheritdoc/>
    public void Dispose() => response.Dispose();

    async Task Read()
    {
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var frame = JsonSerializer.Deserialize<ObservableQueryHubMessage>(line.AsSpan(5).Trim(), json);
                if (frame is not null) await _frames.Writer.WriteAsync(frame);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or HttpRequestException)
        {
            // The stream was closed.
        }
        _frames.Writer.TryComplete();
    }
}
