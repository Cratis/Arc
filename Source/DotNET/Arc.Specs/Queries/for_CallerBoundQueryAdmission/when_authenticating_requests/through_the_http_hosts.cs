// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reactive.Subjects;
using System.Reflection;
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
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ArcAuthentication = Cratis.Arc.Authentication;
using IHttpContextAccessor = Microsoft.AspNetCore.Http.IHttpContextAccessor;
using MvcAllowAnonymous = Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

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
    const string _policyCommandRoute = "/spec/policy-command";
    const string _policyQueryRoute = "/spec/policy-query";
    const string _policyFailure = "SensitivePolicyStore is unavailable";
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

    [Theory]
    [InlineData("GET", "either", true, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "either", true, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "either", false, HttpStatusCode.OK)]
    [InlineData("GET", "session", true, HttpStatusCode.OK)]
    [InlineData("GET", "public", true, HttpStatusCode.OK)]
    public async Task should_honor_the_mvc_actions_credential_policy(string method, string action, bool rejectedBearer, HttpStatusCode expected)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var probe = new ExecutionProbe();
        var (host, _) = BuildAspNet(probe, withControllers: true);
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync(deadline.Token);
        using var client = CreateClient(host);
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/admission-mvc/{action}");
        request.Headers.Add("Cookie", "spec=valid");
        if (rejectedBearer)
        {
            request.Headers.Add("Authorization", "Bearer Rejected");
        }

        using var result = await client.SendAsync(request, deadline.Token);
        (result.StatusCode, probe.QueryCalls).ShouldEqual((expected, expected == HttpStatusCode.OK ? 1 : 0));
    }

    [Fact]
    public async Task should_check_a_handler_that_opts_out_of_public_endpoints_when_the_subscription_is_protected()
    {
        var token = global::Xunit.TestContext.Current.CancellationToken;
        var probe = new ExecutionProbe();
        var (host, address) = BuildStandalone(probe, bearerAppliesToAnonymous: false);
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync(token);
        using var client = new HttpClient { BaseAddress = address };
        client.DefaultRequestHeaders.Add("Cookie", "spec=valid");
        client.DefaultRequestHeaders.Add("Authorization", "Bearer Rejected");
        var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;

        await VerifyWebSocket(client, ObservableQueryHubMessageType.Unauthorized, closes: true, json, token);
        probe.QueryCalls.ShouldEqual(0);
    }

    [Fact]
    public async Task should_keep_the_live_sse_revision_after_refusing_a_replacement_credential()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        using var updates = new BehaviorSubject<string>("initial");
        var (host, _) = BuildAspNet(new ExecutionProbe(), updates: updates);
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync(token);
        using var client = CreateClient(host);
        client.DefaultRequestHeaders.Add("Cookie", "spec=valid");
        var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        using var stream = await client.GetAsync(ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpCompletionOption.ResponseHeadersRead, token);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(token));
        var connectionId = ((JsonElement)(await ReadSse(reader, json, token)).Payload!).GetString()!;
        var query = new ObservableQuerySubscriptionRequest($"{typeof(Queries).FullName}.{nameof(Queries.Live)}");
        var live = new ObservableQuerySSESubscribeRequest(connectionId, _queryId, query, 1);
        using var initial = await client.PostAsJsonAsync(ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute, live, json, token);
        initial.StatusCode.ShouldEqual(HttpStatusCode.OK);
        var first = await ReadSse(reader, json, token);
        (first.QueryId, first.Revision, first.Type).ShouldEqual((_queryId, 1, ObservableQueryHubMessageType.QueryResult));

        using var replacement = new HttpRequestMessage(HttpMethod.Post, ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute);
        replacement.Headers.Add("Authorization", "Bearer Rejected");
        replacement.Content = JsonContent.Create(live with { Revision = 2 }, options: json);
        using var rejected = await client.SendAsync(replacement, token);
        rejected.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
        updates.OnNext("after the refusal");

        ObservableQueryHubMessage next;
        do
        {
            next = await ReadSse(reader, json, token);
        }
        while (next.Type != ObservableQueryHubMessageType.QueryResult);

        (next.QueryId, next.Revision, ((JsonElement)next.Payload!).GetProperty("data").GetString()).ShouldEqual((_queryId, 1, "after the refusal"));
    }

    [Theory]
    [InlineData("POST", _policyCommandRoute, false)]
    [InlineData("GET", _policyQueryRoute, false)]
    [InlineData("POST", _policyCommandRoute, true)]
    [InlineData("GET", _policyQueryRoute, true)]
    public async Task should_refuse_a_rejected_credential_when_only_the_first_policy_lookup_fails(string method, string route, bool timesOut)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var probe = new ExecutionProbe();
        Exception failure = timesOut ? new TaskCanceledException(_policyFailure) : new InvalidOperationException(_policyFailure);
        var (host, _) = BuildAspNet(probe, policyLookupFailure: failure);
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync(deadline.Token);
        using var client = CreateClient(host);
        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        request.Headers.Add("Authorization", "Bearer Rejected");
        request.Headers.Add("Cookie", "spec=valid");
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { });
        }

        using var response = await client.SendAsync(request, deadline.Token);
        var body = await response.Content.ReadAsStringAsync(deadline.Token);

        (response.StatusCode, probe.QueryCalls, probe.CommandCalls).ShouldEqual((HttpStatusCode.InternalServerError, 0, 0));
        JsonDocument.Parse(body).RootElement.GetProperty("isSuccess").GetBoolean().ShouldBeFalse();
        body.ShouldNotContain(_policyFailure);
    }

    static HttpClient CreateClient(IHost host) => new()
    {
        BaseAddress = new Uri(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single())
    };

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

    static (IHost Host, Uri? Address) BuildAspNet(ExecutionProbe probe, bool withControllers = false, BehaviorSubject<string>? updates = null, Exception? policyLookupFailure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(configureBuilder: arc =>
        {
            if (!withControllers)
            {
                arc.WithoutControllers();
            }
        });
        if (withControllers)
        {
            builder.Services.AddControllers().ConfigureApplicationPartManager(parts =>
            {
                parts.ApplicationParts.Clear();
                parts.FeatureProviders.Add(new AdmissionControllerFeature());
            });
        }

        builder.Services.AddAuthentication(options =>
        {
            if (withControllers)
            {
                options.DefaultAuthenticateScheme = _bearer;
            }
        })
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_bearer, _ => { })
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_cookies, _ => { })
            .AddScheme<AuthenticationSchemeOptions, Credentials>(_throwingScheme, _ => { });
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(_bearer, _cookies).RequireAuthenticatedUser().Build())
            .AddPolicy("either", policy => policy.AddAuthenticationSchemes(_bearer, _cookies).RequireAuthenticatedUser());
        RegisterArtifacts(builder.Services, probe, aspNetSchemesAndPolicies: true, updates: updates);
        if (policyLookupFailure is not null)
        {
            builder.Services.Configure<ArcOptions>(options => options.ExposeExceptionDetails = true);
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<IAuthorizationPolicyProvider>(provider => new FirstPolicyLookupFails(
                provider.GetRequiredService<IOptions<AuthorizationOptions>>(),
                provider.GetRequiredService<IHttpContextAccessor>(),
                policyLookupFailure));
        }

        var app = builder.Build();
        app.UseWebSockets();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseCratisArc();
        if (withControllers)
        {
            app.MapControllers();
        }
        return (app, null);
    }

    static (IHost Host, Uri Address) BuildStandalone(ExecutionProbe probe, bool bearerAppliesToAnonymous = true)
    {
        using var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)portProbe.LocalEndpoint).Port}/");
        portProbe.Stop();

        var builder = ArcApplication.CreateBuilder();
        builder.AddCratisArc(options => options.Hosting.ApplicationUrl = address.AbsoluteUri);
        var handlers = Substitute.For<IInstancesOf<ArcAuthentication.IAuthenticationHandler>>();
        handlers.GetEnumerator().Returns(_ => new ArcAuthentication.IAuthenticationHandler[] { new StandaloneSession(), new StandaloneCredentials(bearerAppliesToAnonymous) }.AsEnumerable().GetEnumerator());
        builder.Services.AddSingleton(handlers);
        RegisterArtifacts(builder.Services, probe);
        return (builder.Build().UseCratisArc(), address);
    }

    static void RegisterArtifacts(IServiceCollection services, ExecutionProbe probe, bool aspNetSchemesAndPolicies = false, BehaviorSubject<string>? updates = null)
    {
        services.Configure<ArcOptions>(options => options.Query.SingleRequestSubscribe = true);
        services.AddSingleton(probe);
        if (updates is not null)
        {
            services.AddSingleton(updates);
        }
        Type[] hostCommands = aspNetSchemesAndPolicies ? [typeof(PolicyCommand)] : [];
        var handlers = new[] { typeof(AnonymousCommand), typeof(ProtectedCommand), typeof(CallerCommand) }
            .Concat(hostCommands)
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
            if (aspNetSchemesAndPolicies)
            {
                names.Add(nameof(Queries.Throwing));
                names.Add(nameof(Queries.PolicyProtected));
            }

            if (updates is not null)
            {
                names.Add(nameof(Queries.Live));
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

    [Path(_policyCommandRoute), Authorization.Authorize(Policy = "either")]
    public record PolicyCommand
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

        [Path(_policyQueryRoute), Authorization.Authorize(Policy = "either")]
        public static string PolicyProtected(ExecutionProbe probe) => Protected(probe);

        [Path(_protectedQueryRoute), Authorization.Authorize]
        public static string Protected(ExecutionProbe probe)
        {
            probe.RecordQuery();
            return "protected";
        }

        [Authorization.Authorize]
        public static BehaviorSubject<string> Live(BehaviorSubject<string> updates) => updates;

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

    [Route("admission-mvc"), AspNetResult]
    public class AdmissionController(ExecutionProbe probe) : ControllerBase
    {
        [Route("either"), AcceptVerbs("GET", "POST"), MvcAuthorize(Policy = "either")]
        public IActionResult Either() => RecordAdmission();

        [HttpGet("session"), MvcAuthorize(AuthenticationSchemes = _cookies)]
        public IActionResult Session() => RecordAdmission();

        [HttpGet("public"), MvcAuthorize(Policy = "either"), MvcAllowAnonymous]
        public IActionResult Public() => RecordAdmission();

        IActionResult RecordAdmission()
        {
            probe.RecordQuery();
            return Ok();
        }
    }

    sealed class AdmissionControllerFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
            feature.Controllers.Add(typeof(AdmissionController).GetTypeInfo());
    }

    /// <summary>Fails the first named lookup of each request, as a policy store with a short outage does.</summary>
    /// <param name="options">The host's configured policies.</param>
    /// <param name="http">The active request.</param>
    /// <param name="failure">The failure of the first lookup.</param>
    sealed class FirstPolicyLookupFails(IOptions<AuthorizationOptions> options, IHttpContextAccessor http, Exception failure)
        : DefaultAuthorizationPolicyProvider(options)
    {
        public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
            http.HttpContext?.Items.TryAdd(typeof(FirstPolicyLookupFails), true) == true
                ? Task.FromException<AuthorizationPolicy?>(failure)
                : base.GetPolicyAsync(policyName);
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

    class StandaloneCredentials(bool appliesToAnonymousEndpoints) : ArcAuthentication.IAuthenticationHandler
    {
        public bool AppliesToAnonymousEndpoints => appliesToAnonymousEndpoints;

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
