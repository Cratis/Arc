// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Connections.for_ConnectionResolverFactory.when_an_endpoint_closes_the_connection.given;

public class an_endpoint_that_closes_connections : Specification
{
    protected const string Connection = """{"database":"tenant-acme"}""";
    protected const string Token = """{"access_token":"issued","expires_in":3600}""";

    protected async Task<(ResolvedConnection? Result, Exception? Error, IReadOnlyList<string> Requests)> Resolve(
        bool strict,
        bool authenticate,
        params Func<Socket, Task>[] answers)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var requests = new List<string>();
        var listening = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var serving = Serve(listening, requests, answers, timeout.Token);
        var port = await listening.Task.WaitAsync(timeout.Token);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var resolver = new ConnectionResolverFactory(services).Create(CreateOptions(port, strict, authenticate));
        ResolvedConnection? result = null;
        var error = await Catch.Exception(async () => result = await resolver.Resolve(
            new(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string>()),
            timeout.Token));

        await timeout.CancelAsync();
        await serving;
        return (result, error, requests);
    }

    protected static Task Close(Socket socket)
    {
        socket.Shutdown(SocketShutdown.Both);
        return Task.CompletedTask;
    }

    protected static Task Reset(Socket socket)
    {
        // Closing with a zero linger time sends a reset instead of an orderly close.
        socket.LingerState = new(true, 0);
        return Task.CompletedTask;
    }

    protected static Func<Socket, Task> Answer(string body) =>
        socket => Send(socket, $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}");

    protected static Func<Socket, Task> RedirectTo(string location) =>
        socket => Send(socket, $"HTTP/1.1 307 Temporary Redirect\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

    static async Task Send(Socket socket, string response)
    {
        await socket.SendAsync(Encoding.ASCII.GetBytes(response));
        socket.Shutdown(SocketShutdown.Send);
    }

    static async Task Serve(TaskCompletionSource<int> listening, List<string> requests, Func<Socket, Task>[] answers, CancellationToken cancellationToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        listening.SetResult(((IPEndPoint)listener.LocalEndpoint).Port);
        try
        {
            for (var i = 0; ; i++)
            {
                using var socket = await listener.AcceptSocketAsync(cancellationToken);
                requests.Add(await ReadRequest(socket, cancellationToken));
                await answers[Math.Min(i, answers.Length - 1)](socket);
            }
        }
        catch (OperationCanceledException)
        {
            // The resolution has completed, so no more requests are expected.
        }
    }

    static async Task<string> ReadRequest(Socket socket, CancellationToken cancellationToken)
    {
        var received = new StringBuilder();
        var buffer = new byte[4096];
        while (!IsComplete(received.ToString()))
        {
            var count = await socket.ReceiveAsync(buffer, cancellationToken);
            if (count == 0)
            {
                break;
            }

            received.Append(Encoding.ASCII.GetString(buffer, 0, count));
        }

        return received.ToString();
    }

    static bool IsComplete(string request)
    {
        var parts = request.Split("\r\n\r\n", 2);
        if (parts.Length < 2)
        {
            return false;
        }

        const string contentLength = "Content-Length: ";
        var length = parts[0].Split("\r\n").FirstOrDefault(line => line.StartsWith(contentLength, StringComparison.OrdinalIgnoreCase));
        return length is null
            ? parts[1].EndsWith("0\r\n\r\n", StringComparison.Ordinal)
            : parts[1].Length >= int.Parse(length[contentLength.Length..]);
    }

    static ConnectionResolutionOptions CreateOptions(int port, bool strict, bool authenticate)
    {
        var options = new ConnectionResolutionOptions();
        options.Connection.UseHttp(new($"http://127.0.0.1:{port}/resolve"));
        options.Connection.Http.StrictTransport = strict;
        options.Connection.Http.AllowLoopbackHttp = strict;
        if (authenticate)
        {
            options.Connection.Http.Authentication = new()
            {
                Type = HttpConnectionResolverAuthenticationType.ClientCredentials,
                TokenEndpoint = new($"http://127.0.0.1:{port}/token"),
                StrictTransport = strict,
                AllowLoopbackHttp = strict,
                ClientId = "client",
                ClientSecret = "not-a-secret"
            };
        }

        return options;
    }
}
