// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Http;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ArcAuthentication = Cratis.Arc.Authentication;

namespace Cratis.Arc.Queries.for_CallerBoundQueryAdmission.when_authenticating_requests;

[Collection("UsesCurrentDirectory")]
public class through_the_http_hosts
{
    const string _route = "/spec/caller-bound";
    const string _anonymousRoute = "/spec/ordinary-anonymous";
    const string _commandRoute = "/spec/anonymous-command";
    const string _protectedCommandRoute = "/spec/protected-command";
    const string _callerCommandRoute = "/spec/caller-command";
    const string _protectedQueryRoute = "/spec/protected-query";
    const string _throwingScheme = "Throwing";
    const string _throwingQueryRoute = "/spec/throwing-query";
    const string _queryId = "caller-bound";
    const string _bearer = "Bearer";
    const string _cookies = "Cookies";
    static readonly ObservableQuerySubscriptionRequest _bound = new($"{typeof(Queries).FullName}.{nameof(Queries.CallerBound)}");
    static readonly ObservableQuerySubscriptionRequest _anonymous = new($"{typeof(Queries).FullName}.{nameof(Queries.Anonymous)}");

    public enum Credential
    {
        Missing = 0,
        Rejected = 1,
        Valid = 2,
        CookieOnly = 3,
        HandlerThrows = 4
    }

    [Theory]
    [InlineData(true, Credential.Rejected, HttpStatusCode.Unauthorized)]
    [InlineData(false, Credential.Rejected, HttpStatusCode.Unauthorized)]
    [InlineData(true, Credential.Missing, HttpStatusCode.Forbidden)]
    [InlineData(false, Credential.Missing, HttpStatusCode.Forbidden)]
    [InlineData(true, Credential.Valid, HttpStatusCode.OK)]
    [InlineData(false, Credential.Valid, HttpStatusCode.OK)]
    [InlineData(true, Credential.CookieOnly, HttpStatusCode.OK)]
    [InlineData(false, Credential.CookieOnly, HttpStatusCode.OK)]
    [InlineData(true, Credential.HandlerThrows, HttpStatusCode.Unauthorized)]
    [InlineData(false, Credential.HandlerThrows, HttpStatusCode.Unauthorized)]
    public async Task should_admit_only_a_query_with_an_authenticated_caller(bool aspNet, Credential credential, HttpStatusCode expectedDirectStatus)
    {
        var token = global::Xunit.TestContext.Current.CancellationToken;
        var probe = new ExecutionProbe();
        var (host, address) = aspNet ? BuildAspNet(probe) : BuildStandalone(probe);
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync(token);
        try
        {
            var uri = address ?? new Uri(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
            using var client = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(10) };
            if (credential is Credential.Rejected or Credential.Valid or Credential.HandlerThrows)
            {
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {credential}");
            }
            if (credential is Credential.Rejected or Credential.CookieOnly or Credential.HandlerThrows)
            {
                client.DefaultRequestHeaders.Add("Cookie", "spec=valid");
            }

            if (credential == Credential.HandlerThrows)
            {
                using var refused = await client.GetAsync(aspNet ? _throwingQueryRoute : _protectedQueryRoute, token);
                refused.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
                probe.QueryCalls.ShouldEqual(0);
                return;
            }

            using var direct = await client.GetAsync(_route, token);
            direct.StatusCode.ShouldEqual(expectedDirectStatus);
            using var ordinary = await client.GetAsync(_anonymousRoute, token);
            ordinary.StatusCode.ShouldEqual(HttpStatusCode.OK);

            using var command = await client.PostAsJsonAsync(_commandRoute, new { }, token);
            command.StatusCode.ShouldEqual(HttpStatusCode.OK);
            if (credential == Credential.Rejected)
            {
                await VerifyRejectedOperations(client, token);
            }

            var allowed = expectedDirectStatus == HttpStatusCode.OK;
            var expectedFrame = allowed ? ObservableQueryHubMessageType.QueryResult : ObservableQueryHubMessageType.Unauthorized;
            var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
            await VerifyWebSocket(client, expectedFrame, credential == Credential.Rejected, json, token);
            await VerifySsePost(client, expectedFrame, json, token);
            await VerifySseGet(client, expectedFrame, credential == Credential.Rejected, json, token);
            probe.QueryCalls.ShouldEqual(allowed ? 4 : 0);
            probe.CommandCalls.ShouldEqual(1);
        }
        finally
        {
#pragma warning disable xUnit1051 // Finish teardown even if the test was canceled.
            await host.StopAsync();
#pragma warning restore xUnit1051
        }
    }

    static async Task VerifyRejectedOperations(HttpClient client, CancellationToken token)
    {
        using var protectedCommand = await client.PostAsJsonAsync(_protectedCommandRoute, new { }, token);
        using var callerCommand = await client.PostAsJsonAsync(_callerCommandRoute, new { }, token);
        using var protectedQuery = await client.GetAsync(_protectedQueryRoute, token);
        protectedCommand.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
        callerCommand.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
        protectedQuery.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);

        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        foreach (var header in client.DefaultRequestHeaders)
        {
            socket.Options.SetRequestHeader(header.Key, header.Value.Single());
        }

        var uri = new UriBuilder(client.BaseAddress!) { Scheme = "ws", Path = _route }.Uri;
        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(uri, token));
        socket.HttpStatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
    }

    static (IHost Host, Uri? Address) BuildAspNet(ExecutionProbe probe)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(configureBuilder: arc => arc.WithoutControllers());
        builder.Services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_bearer, _ => { })
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_cookies, _ => { })
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_throwingScheme, _ => { });
        builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder(_bearer, _cookies).RequireAuthenticatedUser().Build());
        RegisterArtifacts(builder.Services, probe, includeThrowingScheme: true);

        var app = builder.Build();
        app.UseWebSockets();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseCratisArc();
        return (app, null);
    }

    static (IHost Host, Uri Address) BuildStandalone(ExecutionProbe probe)
    {
        using var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)portProbe.LocalEndpoint).Port}/");
        portProbe.Stop();

        var builder = ArcApplication.CreateBuilder();
        builder.AddCratisArc(options => options.Hosting.ApplicationUrl = address.AbsoluteUri);
        var handlers = Substitute.For<IInstancesOf<ArcAuthentication.IAuthenticationHandler>>();
        handlers.GetEnumerator().Returns(_ => new ArcAuthentication.IAuthenticationHandler[] { new StandaloneSession(), new StandaloneCredentials() }.AsEnumerable().GetEnumerator());
        builder.Services.AddSingleton(handlers);
        RegisterArtifacts(builder.Services, probe);
        return (builder.Build().UseCratisArc(), address);
    }

    static void RegisterArtifacts(IServiceCollection services, ExecutionProbe probe, bool includeThrowingScheme = false)
    {
        services.Configure<ArcOptions>(options => options.Query.SingleRequestSubscribe = true);
        services.AddSingleton(probe);
        var handlers = new[] { typeof(AnonymousCommand), typeof(ProtectedCommand), typeof(CallerCommand) }
            .Select(type => new ModelBoundCommandHandler(type, type.GetMethod(nameof(AnonymousCommand.Handle))!)).ToArray();
        var commands = Substitute.For<ICommandHandlerProviders>();
        commands.Handlers.Returns(handlers);
        commands.TryGetHandlerFor(Arg.Any<object>(), out Arg.Any<ICommandHandler?>()).Returns(call =>
        {
            var handler = handlers.SingleOrDefault(candidate => candidate.CommandType == call[0].GetType());
            call[1] = handler;
            return handler is not null;
        });
        services.AddSingleton(commands);
        services.AddSingleton(Substitute.For<ICommandKeys>());
        services.AddSingleton<IQueryPerformerProviders>(provider =>
        {
            var type = typeof(Queries);
            var names = new List<string> { nameof(Queries.CallerBound), nameof(Queries.Anonymous), nameof(Queries.Protected) };
            if (includeThrowingScheme)
            {
                names.Add(nameof(Queries.Throwing));
            }

            var performers = names.Select(name => new ModelBoundQueryPerformer(
                type,
                type.FullName!,
                type.GetMethod(name)!,
                provider.GetRequiredService<IServiceProviderIsService>(),
                provider.GetRequiredService<Authorization.IAuthorizationEvaluator>())).ToArray();
            var catalog = Substitute.For<IQueryPerformerProviders>();
            catalog.Performers.Returns(performers);
            catalog.TryGetPerformersFor(Arg.Any<FullyQualifiedQueryName>(), out Arg.Any<IQueryPerformer?>()).Returns(call =>
            {
                var found = performers.SingleOrDefault(performer => performer.FullyQualifiedName == (FullyQualifiedQueryName)call[0]);
                call[1] = found;
                return found is not null;
            });
            return catalog;
        });
    }

    static async Task VerifyWebSocket(HttpClient client, ObservableQueryHubMessageType expected, bool closes, JsonSerializerOptions json, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var socket = new ClientWebSocket();
        foreach (var header in client.DefaultRequestHeaders)
        {
            socket.Options.SetRequestHeader(header.Key, header.Value.Single());
        }
        var uri = new UriBuilder(client.BaseAddress!) { Scheme = "ws", Path = ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute }.Uri;
        await socket.ConnectAsync(uri, timeout.Token);
        (await Receive(socket, json, timeout.Token)).Type.ShouldEqual(ObservableQueryHubMessageType.Connected);
        await SubscribeSocket(socket, "ordinary", _anonymous, ObservableQueryHubMessageType.QueryResult, json, timeout.Token);
        await SubscribeSocket(socket, _queryId, _bound, expected, json, timeout.Token);
        if (closes)
        {
            var close = await socket.ReceiveAsync(new ArraySegment<byte>(new byte[128]), timeout.Token);
            close.MessageType.ShouldEqual(System.Net.WebSockets.WebSocketMessageType.Close);
        }
        else
        {
            await SubscribeSocket(socket, "still-connected", _anonymous, ObservableQueryHubMessageType.QueryResult, json, timeout.Token);
        }

        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, timeout.Token);
    }

    static async Task SubscribeSocket(ClientWebSocket socket, string id, ObservableQuerySubscriptionRequest request, ObservableQueryHubMessageType expected, JsonSerializerOptions json, CancellationToken token)
    {
        var message = new ObservableQueryHubMessage { Type = ObservableQueryHubMessageType.Subscribe, QueryId = id, Payload = request };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, json);
        await socket.SendAsync(new ArraySegment<byte>(bytes), System.Net.WebSockets.WebSocketMessageType.Text, true, token);
        var reply = await Receive(socket, json, token);
        (reply.QueryId, reply.Type).ShouldEqual((id, expected));
    }

    static async Task<ObservableQueryHubMessage> Receive(ClientWebSocket socket, JsonSerializerOptions json, CancellationToken token)
    {
        await using var data = new MemoryStream();
        var buffer = new byte[4096];
        WebSocketReceiveResult received;
        do
        {
            received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            await data.WriteAsync(buffer.AsMemory(0, received.Count), token);
        }
        while (!received.EndOfMessage);

        return JsonSerializer.Deserialize<ObservableQueryHubMessage>(data.ToArray(), json)!;
    }

    static async Task VerifySsePost(HttpClient client, ObservableQueryHubMessageType expected, JsonSerializerOptions json, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var stream = await client.GetAsync(ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(timeout.Token));
        var connectionId = ((JsonElement)(await ReadSse(reader, json, timeout.Token)).Payload!).GetString()!;
        using var subscribe = await client.PostAsJsonAsync(
            ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute,
            new ObservableQuerySSESubscribeRequest(connectionId, _queryId, _bound),
            json,
            timeout.Token);
        subscribe.StatusCode.ShouldEqual(expected == ObservableQueryHubMessageType.Unauthorized ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
        (await ReadSse(reader, json, timeout.Token)).Type.ShouldEqual(expected);
    }

    static async Task VerifySseGet(HttpClient client, ObservableQueryHubMessageType expected, bool closes, JsonSerializerOptions json, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var body = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { queryId = _queryId, request = _bound }, json));
        using var stream = await client.GetAsync($"{ObservableQueryDemultiplexerEndpointMapper.SseRoute}?subscribe={body}", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        stream.StatusCode.ShouldEqual(HttpStatusCode.OK);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(timeout.Token));
        (await ReadSse(reader, json, timeout.Token)).Type.ShouldEqual(ObservableQueryHubMessageType.Connected);
        (await ReadSse(reader, json, timeout.Token)).Type.ShouldEqual(expected);
        if (closes)
        {
            (await reader.ReadToEndAsync(timeout.Token)).Trim().ShouldEqual(string.Empty);
        }
    }

    static async Task<ObservableQueryHubMessage> ReadSse(StreamReader reader, JsonSerializerOptions json, CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return JsonSerializer.Deserialize<ObservableQueryHubMessage>(line.AsSpan("data: ".Length), json)!;
            }
        }

        throw new EndOfStreamException("The stream ended before replying to the subscription.");
    }

    static ClaimsPrincipal Principal(string scheme) => new(new ClaimsIdentity([new Claim("sub", "caller")], scheme));

    [Path(_commandRoute), Authorization.AllowAnonymous]
    public record AnonymousCommand
    {
        public void Handle(ExecutionProbe probe) => probe.RecordCommand();
    }

    [Path(_protectedCommandRoute), Authorization.Authorize]
    public record ProtectedCommand
    {
        public void Handle(ExecutionProbe probe) => probe.RecordCommand();
    }

    [Path(_callerCommandRoute), Authorization.AllowAnonymous]
    public record CallerCommand
    {
        public void Handle([CallerIdentity(CallerIdentityPart.Id)] string callerId, ExecutionProbe probe) => probe.RecordCommand();
    }

    public record Queries
    {
        [Path(_route), Authorization.AllowAnonymous]
        public static string CallerBound([CallerIdentity(CallerIdentityPart.Id)] string callerId, ExecutionProbe probe)
        {
            probe.RecordQuery();
            return callerId;
        }

        [Path(_throwingQueryRoute), Authorization.Authorize(AuthenticationSchemes = _throwingScheme)]
        public static string Throwing(ExecutionProbe probe) => Protected(probe);

        [Path(_protectedQueryRoute), Authorization.Authorize]
        public static string Protected(ExecutionProbe probe)
        {
            probe.RecordQuery();
            return "protected";
        }

        [Path(_anonymousRoute), Authorization.AllowAnonymous]
        public static string Anonymous() => "anonymous";
    }

    public class ExecutionProbe
    {
        int _queryCalls;
        int _commandCalls;

        public int QueryCalls => Volatile.Read(ref _queryCalls);
        public int CommandCalls => Volatile.Read(ref _commandCalls);

        public void RecordQuery() => Interlocked.Increment(ref _queryCalls);
        public void RecordCommand() => Interlocked.Increment(ref _commandCalls);
    }

    class Credentials(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(Scheme.Name switch
        {
            _throwingScheme when Request.Headers.Authorization == "Bearer HandlerThrows" => throw new InvalidOperationException(),
            _bearer when Request.Headers.Authorization == "Bearer Rejected" => AuthenticateResult.Fail("Rejected"),
            _bearer when Request.Headers.Authorization == "Bearer Valid" => AuthenticateResult.Success(new AuthenticationTicket(Principal(Scheme.Name), Scheme.Name)),
            _cookies when Request.Cookies["spec"] == "valid" => AuthenticateResult.Success(new AuthenticationTicket(Principal(Scheme.Name), Scheme.Name)),
            _ => AuthenticateResult.NoResult()
        });
    }

    class StandaloneSession : ArcAuthentication.IAuthenticationHandler
    {
        public Task<ArcAuthentication.AuthenticationResult> HandleAuthentication(IHttpRequestContext context) => Task.FromResult(
            context.Cookies.GetValueOrDefault("spec") == "valid"
                ? ArcAuthentication.AuthenticationResult.Succeeded(Principal(_cookies))
                : ArcAuthentication.AuthenticationResult.Anonymous);
    }

    class StandaloneCredentials : ArcAuthentication.IAuthenticationHandler
    {
        public Task<ArcAuthentication.AuthenticationResult> HandleAuthentication(IHttpRequestContext context) => Task.FromResult(
            context.Headers.GetValueOrDefault("Authorization") switch
            {
                "Bearer HandlerThrows" => throw new InvalidOperationException(),
                "Bearer Rejected" => ArcAuthentication.AuthenticationResult.Failed("Rejected"),
                "Bearer Valid" => ArcAuthentication.AuthenticationResult.Succeeded(Principal(_bearer)),
                _ => ArcAuthentication.AuthenticationResult.Anonymous
            });
    }
}
