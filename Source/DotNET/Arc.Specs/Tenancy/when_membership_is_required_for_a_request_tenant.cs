// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Path = Cratis.Arc.Queries.ModelBound.PathAttribute;

namespace Cratis.Arc.Tenancy;

[Collection("UsesCurrentDirectory")]
public class when_membership_is_required_for_a_request_tenant
{
    const string CommandRoute = "/membership-setting/command";
    const string QueryRoute = "/membership-setting/query";
    const string ControllerRoute = "/membership-setting/controller";
    const string ControllerStreamRoute = "/membership-setting/controller-stream";

    [Theory]
    [InlineData(CommandRoute)]
    [InlineData(QueryRoute)]
    [InlineData(ControllerRoute)]
    [InlineData(ObservableQueryDemultiplexerEndpointMapper.SseRoute)]
    [InlineData(ObservableQueryDemultiplexerEndpointMapper.SseRoute + "?subscribe")]
    [InlineData(ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute)]
    public async Task should_refuse_without_using_tenant_data(string route)
    {
        using var deadline = CreateDeadline();
        var storage = new TenantStorageProbe();
        await using var app = CreateHost(storage, TenantResolverType.Header);
        await app.StartAsync(deadline.Token);
        using var client = CreateClient(app);
        using var request = RequestFor(route);
        request.Headers.Add("x-cratis-tenant-id", "north");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);

        response.StatusCode.ShouldEqual(HttpStatusCode.Forbidden);
        storage.Accesses.ShouldBeEmpty();
        if (route is CommandRoute or QueryRoute or ControllerRoute)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            body.RootElement.GetProperty("isAuthorized").GetBoolean().ShouldBeFalse();
        }
        else
        {
            response.Headers.Upgrade.ShouldBeEmpty();
            response.Content.Headers.ContentType.ShouldBeNull();
            (await response.Content.ReadAsStringAsync(deadline.Token)).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task should_refuse_a_controller_stream_before_sending_headers()
    {
        using var deadline = CreateDeadline();
        var storage = new TenantStorageProbe();
        await using var app = CreateHost(storage, TenantResolverType.Header);
        await app.StartAsync(deadline.Token);
        using var client = CreateClient(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, ControllerStreamRoute);
        request.Headers.Add("x-cratis-tenant-id", "north");
        request.Headers.Add("Accept", "text/event-stream, application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        (response.Content.Headers.ContentType?.MediaType).ShouldEqual("application/json");
        response.Headers.Contains("X-Accel-Buffering").ShouldBeFalse();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
        body.RootElement.GetProperty("isAuthorized").GetBoolean().ShouldBeFalse();
        storage.Accesses.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(TenantResolverType.Header, ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpStatusCode.OK)]
    [InlineData(TenantResolverType.Claim, ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpStatusCode.OK)]
    [InlineData(TenantResolverType.Fixed, ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpStatusCode.OK)]
    [InlineData(TenantResolverType.Development, ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpStatusCode.OK)]
    [InlineData(TenantResolverType.Header, ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute, HttpStatusCode.SwitchingProtocols)]
    [InlineData(TenantResolverType.Claim, ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute, HttpStatusCode.SwitchingProtocols)]
    [InlineData(TenantResolverType.Fixed, ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute, HttpStatusCode.SwitchingProtocols)]
    [InlineData(TenantResolverType.Development, ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute, HttpStatusCode.SwitchingProtocols)]
    public async Task should_admit_connections_when_membership_is_not_required(TenantResolverType resolver, string route, HttpStatusCode expected)
    {
        using var deadline = CreateDeadline();
        await using var app = CreateHost(new TenantStorageProbe(), resolver);
        await app.StartAsync(deadline.Token);
        using var client = CreateClient(app);
        using var request = RequestFor(route);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);

        response.StatusCode.ShouldEqual(expected);
    }

    [Fact]
    public async Task should_refuse_a_separate_sse_subscription_that_selects_a_tenant()
    {
        using var deadline = CreateDeadline();
        var storage = new TenantStorageProbe();
        await using var app = CreateHost(storage, TenantResolverType.Header);
        await app.StartAsync(deadline.Token);
        using var client = CreateClient(app);
        using var stream = await client.GetAsync(ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        stream.StatusCode.ShouldEqual(HttpStatusCode.OK);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(deadline.Token));
        using var connected = await ReadSse(reader, deadline.Token);
        var connectionId = connected.RootElement.GetProperty("payload").GetString()!;
        var body = new ObservableQuerySSESubscribeRequest(connectionId, "tenant-query", new ObservableQuerySubscriptionRequest(QueryName));
        using var request = new HttpRequestMessage(HttpMethod.Post, ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("x-cratis-tenant-id", "north");
        using var response = await client.SendAsync(request, deadline.Token);

        response.StatusCode.ShouldEqual(HttpStatusCode.Unauthorized);
        using var refused = await ReadSse(reader, deadline.Token);
        refused.RootElement.GetProperty("type").GetString().ShouldEqual("Unauthorized");
        storage.Accesses.ShouldBeEmpty();
    }

    static string QueryName => $"{typeof(TenantQueries).FullName}.{nameof(TenantQueries.Read)}";

    static CancellationTokenSource CreateDeadline()
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        return deadline;
    }

    static WebApplication CreateHost(TenantStorageProbe storage, TenantResolverType resolver)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(options =>
        {
            options.Tenancy.ResolverType = resolver;
            options.Tenancy.FixedTenantId = "north";
            options.Tenancy.RequireTenantMembership = true;
            options.Query.SingleRequestSubscribe = true;
        }, configureBuilder: arc => arc.WithoutControllers());
        builder.Services.AddControllers(options => options.AddCQRS()).ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new TenantControllerFeature());
        });
        builder.Services.AddSingleton(storage);
        RegisterOperations(builder.Services);
        var app = builder.Build();
        if (resolver == TenantResolverType.Claim)
        {
            app.Use((HttpContext context, RequestDelegate next) =>
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant_id", "north")], "spec"));
                return next(context);
            });
        }
        app.UseWebSockets();
        app.UseCratisArc();
        app.MapControllers();
        return app;
    }

    static HttpClient CreateClient(WebApplication app)
    {
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HttpClient { BaseAddress = new Uri(address) };
    }

    static async Task<JsonDocument> ReadSse(StreamReader reader, CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return JsonDocument.Parse(line["data: ".Length..]);
            }
        }
        throw new EndOfStreamException("The hub closed before sending its subscription result.");
    }

    static HttpRequestMessage RequestFor(string route)
    {
        var path = route;
        if (route == ObservableQueryDemultiplexerEndpointMapper.SseRoute + "?subscribe")
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                queryId = "tenant-query",
                request = new { queryName = QueryName }
            });
            path = $"{route}={Base64Url.EncodeToString(payload)}";
        }
        var request = new HttpRequestMessage(route == CommandRoute ? HttpMethod.Post : HttpMethod.Get, path);
        switch (route)
        {
            case CommandRoute:
                request.Content = JsonContent.Create(new RecordTenantData("note"));
                break;
            case ObservableQueryDemultiplexerEndpointMapper.SseRoute:
            case ObservableQueryDemultiplexerEndpointMapper.SseRoute + "?subscribe":
                request.Headers.Add("Accept", "text/event-stream");
                break;
            case ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute:
                request.Headers.Add("Connection", "Upgrade");
                request.Headers.Add("Upgrade", "websocket");
                request.Headers.Add("Sec-WebSocket-Version", "13");
                request.Headers.Add("Sec-WebSocket-Key", Convert.ToBase64String(new byte[16]));
                break;
        }
        return request;
    }

    static void RegisterOperations(IServiceCollection services)
    {
        var type = typeof(RecordTenantData);
        var handler = new ModelBoundCommandHandler(type, type.GetMethod(nameof(RecordTenantData.Handle))!);
        var commands = Substitute.For<ICommandHandlerProviders>();
        commands.Handlers.Returns([handler]);
        commands.TryGetHandlerFor(Arg.Any<object>(), out Arg.Any<ICommandHandler?>()).Returns(call =>
        {
            call[1] = handler;
            return true;
        });
        services.AddSingleton(commands);
        services.AddSingleton(Substitute.For<ICommandKeys>());
        services.AddSingleton<IQueryPerformerProviders>(provider =>
        {
            var method = typeof(TenantQueries).GetMethod(nameof(TenantQueries.Read))!;
            var performer = new ModelBoundQueryPerformer(
                method.DeclaringType!,
                method.DeclaringType!.FullName!,
                method,
                provider.GetRequiredService<IServiceProviderIsService>(),
                provider.GetRequiredService<IAuthorizationEvaluator>());
            var queries = Substitute.For<IQueryPerformerProviders>();
            queries.Performers.Returns([performer]);
            queries.TryGetPerformersFor(Arg.Any<FullyQualifiedQueryName>(), out Arg.Any<IQueryPerformer?>()).Returns(call =>
            {
                call[1] = performer;
                return true;
            });
            return queries;
        });
    }

    [AllowAnonymous]
    [Path(CommandRoute)]
    public record RecordTenantData(string Text)
    {
        public void Handle(ITenantIdAccessor tenants, TenantStorageProbe storage) => storage.Accesses.Enqueue((tenants.Current, Text));
    }

    public record TenantQueries
    {
        [AllowAnonymous]
        [Path(QueryRoute)]
        public static string Read(ITenantIdAccessor tenants, TenantStorageProbe storage) => storage.Read(tenants.Current);
    }

    [NonController]
    [ApiController]
    public class TenantController(ITenantIdAccessor tenants, TenantStorageProbe storage) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet(ControllerRoute)]
        public string Read() => storage.Read(tenants.Current);

        [AllowAnonymous]
        [HttpGet(ControllerStreamRoute)]
        public ISubject<string> Stream() => Subject.Create<string>(
            Observer.Create<string>(_ => { }),
            Observable.Defer(() => Observable.Return(storage.Read(tenants.Current))));
    }

    public class TenantStorageProbe
    {
        public ConcurrentQueue<(TenantId Tenant, string Operation)> Accesses { get; } = new();

        public string Read(TenantId tenant)
        {
            Accesses.Enqueue((tenant, "read"));
            return "tenant data";
        }
    }

    sealed class TenantControllerFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) => feature.Controllers.Add(typeof(TenantController).GetTypeInfo());
    }
}
