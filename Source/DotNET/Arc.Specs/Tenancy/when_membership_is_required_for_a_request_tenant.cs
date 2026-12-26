// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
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

    [Theory]
    [InlineData(CommandRoute)]
    [InlineData(QueryRoute)]
    [InlineData(ControllerRoute)]
    [InlineData(ObservableQueryDemultiplexerEndpointMapper.SseRoute)]
    [InlineData(ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute)]
    public async Task should_refuse_without_using_tenant_data(string route)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(options =>
        {
            options.UseHeaderTenancy();
            options.Tenancy.RequireTenantMembership = true;
            options.Query.SingleRequestSubscribe = true;
        }, configureBuilder: arc => arc.WithoutControllers());
        builder.Services.AddControllers(options => options.AddCQRS()).ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new TenantControllerFeature());
        });
        var storage = new TenantStorageProbe();
        builder.Services.AddSingleton(storage);
        RegisterOperations(builder.Services);
        await using var app = builder.Build();
        app.UseWebSockets();
        app.UseCratisArc();
        app.MapControllers();
        await app.StartAsync(deadline.Token);

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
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
            (await response.Content.ReadAsStringAsync(deadline.Token)).ShouldBeEmpty();
        }
    }

    static HttpRequestMessage RequestFor(string route)
    {
        var path = route;
        if (route == ObservableQueryDemultiplexerEndpointMapper.SseRoute)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                queryId = "tenant-query",
                request = new { queryName = $"{typeof(TenantQueries).FullName}.{nameof(TenantQueries.Read)}" }
            });
            path += $"?subscribe={Base64Url.EncodeToString(payload)}";
        }
        var request = new HttpRequestMessage(route == CommandRoute ? HttpMethod.Post : HttpMethod.Get, path);
        switch (route)
        {
            case CommandRoute:
                request.Content = JsonContent.Create(new RecordTenantData("note"));
                break;
            case ObservableQueryDemultiplexerEndpointMapper.SseRoute:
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
