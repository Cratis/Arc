// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.WebSockets;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Hosting;
using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WebSocketMessageType = System.Net.WebSockets.WebSocketMessageType;

namespace Cratis.Arc.Capabilities.for_CapabilityGateMiddleware.given;

[Collection("UsesCurrentDirectory")]
public class a_concurrent_pat_hub : Specification
{
    protected const string Authorization = "Bearer direct_pat_example";
    const string _otherCredential = "X-Other-Credential";
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    readonly TransportProbe _probe = new();
    WebApplication _host;
    int _port;

    static WebApplication CreateHost(int[] ports, TransportProbe probe)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://127.0.0.1:{ports[0]}", $"http://127.0.0.1:{ports[1]}");
        builder.AddCratisArc(options => options.EndpointGroups.Assign("capabilities", ports[0]), configureBuilder: arc => arc.WithoutControllers().WithCapabilities());
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = "product";
            options.AddScheme<ProductScheme>("product", displayName: null);
        });
        builder.Services.AddSingleton(probe);
        builder.Services.AddSingleton(new PatCapableCallerInstallation());
        builder.Services.AddSingleton<CredentialPresentationGate>();
        builder.Services.AddSingleton(new VerifiedCallerInstallation("https://resource.example", "test"));
        builder.Services.AddSingleton(new CallerResourceCatalog(new Dictionary<string, string> { ["https://resource.example"] = "audience" }));
        var source = Substitute.For<VerifiedCredentialSourceForSpecs>();
        source.Shape.Returns(PresentedCredentialShape.PatBearer);
        builder.Services.AddSingleton<IVerifiedCredentialSource>(source);
        var verified = Substitute.For<IVerifiedCallerAccessor>();
        verified.GetCurrent().Returns(new CallerResolution(new VerifiedCaller("1", CallerPrincipalKind.Person, CallerCredentialKind.PersonalAccessToken, new("credential"), null, new("person"), null, null, null, null, null, "resource", null, null, null, "test", new HashSet<string>(), new HashSet<string>(), null), null));
        builder.Services.AddScoped(_ => verified);
        RegisterQuery(builder.Services);

        var host = builder.Build();
        host.UseWebSockets();
        host.UseAuthentication();
        host.UseAuthorization();
        host.Use(async (context, next) =>
        {
            var originalServices = context.RequestServices;
            var missingItemIsNull = ReadsMissingItemAsNull(context);
            probe.TransportStarted = true;
            try
            {
                await next(context);
            }
            finally
            {
                probe.TransportFinished.TrySetResult(new(context.Request.Headers.Authorization.ToString(), ReferenceEquals(originalServices, context.RequestServices), missingItemIsNull));
            }
        });
        host.UseCratisArc();
        return host;
    }

    static bool ReadsMissingItemAsNull(HttpContext context)
    {
        try
        {
            return context.Items["missing"] is null;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    static void RegisterQuery(IServiceCollection services) => services.AddSingleton<IQueryPerformerProviders>(provider =>
    {
        var performer = new ModelBoundQueryPerformer(
            typeof(HubReadModel),
            typeof(HubReadModel).FullName!,
            typeof(HubReadModel).GetMethod(nameof(HubReadModel.Snapshot))!,
            provider.GetRequiredService<IServiceProviderIsService>(),
            provider.GetRequiredService<IAuthorizationEvaluator>());
        var catalog = Substitute.For<IQueryPerformerProviders>();
        catalog.Performers.Returns([performer]);
        catalog.TryGetPerformersFor(Arg.Any<FullyQualifiedQueryName>(), out Arg.Any<IQueryPerformer?>()).Returns(call =>
        {
            call[1] = performer;
            return performer.FullyQualifiedName == (FullyQualifiedQueryName)call[0];
        });
        return catalog;
    });

    static Task SendSubscription(ClientWebSocket socket, string id, JsonSerializerOptions json, CancellationToken token)
    {
        var message = new ObservableQueryHubMessage
        {
            Type = ObservableQueryHubMessageType.Subscribe,
            QueryId = id,
            Payload = new ObservableQuerySubscriptionRequest($"{typeof(HubReadModel).FullName}.{nameof(HubReadModel.Snapshot)}")
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, json);
        return socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
    }

    static async Task<ObservableQueryHubMessage?> Receive(ClientWebSocket socket, JsonSerializerOptions json, CancellationToken token)
    {
        await using var data = new MemoryStream();
        var buffer = new byte[4096];
        WebSocketReceiveResult received;
        do
        {
            received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            if (received.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }
            await data.WriteAsync(buffer.AsMemory(0, received.Count), token);
        }
        while (!received.EndOfMessage);

        return JsonSerializer.Deserialize<ObservableQueryHubMessage>(data.ToArray(), json);
    }

    async Task Establish()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        deadline.CancelAfter(_timeout);
        _host = await KestrelPorts.Start(2, CreateHostOnPorts, deadline.Token).WaitAsync(deadline.Token);

        WebApplication CreateHostOnPorts(int[] ports)
        {
            _port = ports[0];
            return CreateHost(ports, _probe);
        }
    }

    private protected async Task<Admission> SubscribeConcurrently(bool otherCredential)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        deadline.CancelAfter(_timeout);
        var token = deadline.Token;
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", Authorization);
        if (otherCredential)
        {
            socket.Options.SetRequestHeader(_otherCredential, "rejected");
        }

        var json = _host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{_port}{ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute}"), token);
        ((await Receive(socket, json, token))?.Type).ShouldEqual((ObservableQueryHubMessageType?)ObservableQueryHubMessageType.Connected);

        ObservableQueryHubMessage? first;
        ObservableQueryHubMessage? second = null;
        try
        {
            // Both original asks must see the bearer, before either retry could remove it.
            await SendSubscription(socket, "first", json, token);
            await _probe.OriginalAsks[0].Entered.Task.WaitAsync(token);
            await SendSubscription(socket, "second", json, token);
            await _probe.OriginalAsks[1].Entered.Task.WaitAsync(token);
            _probe.OriginalAsks[0].Release.TrySetResult();
            await _probe.Retries[0].Entered.Task.WaitAsync(token);
            _probe.OriginalAsks[1].Release.TrySetResult();
            await _probe.Retries[1].Entered.Task.WaitAsync(token);

            // In the broken version, the first retry restores Authorization while the second one is still suspended.
            _probe.Retries[0].Release.TrySetResult();
            first = await Receive(socket, json, token);
            if (first?.Type == ObservableQueryHubMessageType.Unauthorized)
            {
                // Keep the second retry suspended until the first subscription's refusal closes the socket.
                await Receive(socket, json, token);
            }
            else if (first is not null)
            {
                _probe.Retries[1].Release.TrySetResult();
                second = await Receive(socket, json, token);
                if (second?.Type == ObservableQueryHubMessageType.Unauthorized)
                {
                    await Receive(socket, json, token);
                }
            }
        }
        finally
        {
            foreach (var ask in _probe.OriginalAsks.Concat(_probe.Retries))
            {
                ask.Release.TrySetResult();
            }
        }

        var state = socket.State;
        var status = socket.CloseStatus;
        if (state is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", token);
        }
        var transport = await _probe.TransportFinished.Task.WaitAsync(token);
        return new(first, second, state, status, transport);
    }

    async Task Destroy()
    {
        if (_host is not null)
        {
            using var deadline = new CancellationTokenSource(_timeout);
            try
            {
                await _host.StopAsync(deadline.Token).WaitAsync(deadline.Token);
            }
            finally
            {
                await _host.DisposeAsync().AsTask().WaitAsync(_timeout);
            }
        }
    }

    private protected sealed record Admission(
        ObservableQueryHubMessage? First,
        ObservableQueryHubMessage? Second,
        WebSocketState State,
        WebSocketCloseStatus? CloseStatus,
        TransportState Transport);

    private protected sealed record TransportState(string Authorization, bool HasOriginalServices, bool ReadsMissingItemAsNull);

    sealed class TransportProbe
    {
        int _originalAsks;
        int _retries;
        public bool TransportStarted { get; set; }
        public Ask[] OriginalAsks { get; } = [new(), new()];
        public Ask[] Retries { get; } = [new(), new()];
        public TaskCompletionSource<TransportState> TransportFinished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task HoldAsk(bool hasBearer, CancellationToken requestAborted)
        {
            var ask = hasBearer
                ? OriginalAsks[Interlocked.Increment(ref _originalAsks) - 1]
                : Retries[Interlocked.Increment(ref _retries) - 1];
            ask.Entered.TrySetResult();
            return ask.Release.Task.WaitAsync(_timeout, requestAborted);
        }
    }

    sealed class Ask
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Implements the handler interface directly, as a product may, instead of caching one result per instance.</summary>
    /// <param name="probe">The probe that holds each authentication.</param>
    sealed class ProductScheme(TransportProbe probe) : IAuthenticationHandler
    {
        HttpContext _context = null!;

        public Task InitializeAsync(AuthenticationScheme scheme, HttpContext context)
        {
            _context = context;
            return Task.CompletedTask;
        }

        public async Task<AuthenticateResult> AuthenticateAsync()
        {
            var hasBearer = _context.Request.Headers.Authorization.Count > 0;
            if (probe.TransportStarted)
            {
                await probe.HoldAsk(hasBearer, _context.RequestAborted);
            }

            // Products read optional items this way, and ASP.NET Core gives null for a missing one.
            var rejectedEarlier = _context.Items["missing"] is not null;

            return rejectedEarlier || hasBearer || _context.Request.Headers.Authorization.Count > 0 || _context.Request.Headers.ContainsKey(_otherCredential)
                ? AuthenticateResult.Fail("Product credential rejected")
                : AuthenticateResult.NoResult();
        }

        public Task ChallengeAsync(AuthenticationProperties? properties) => Task.CompletedTask;

        public Task ForbidAsync(AuthenticationProperties? properties) => Task.CompletedTask;
    }

    public record HubReadModel
    {
        [Path("/capability-pat-probe")]
        [EndpointGroup("capabilities")]
        public static int Snapshot() => 1;
    }
}
