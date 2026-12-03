// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cratis.DependencyInjection;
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.ControllerBased.for_ControllerQueryPerformer.when_checking_mvc_authorization;

[Collection("UsesCurrentDirectory")]
public class with_a_role_protected_query_on_the_hub
{
    const string ReaderRole = "Reader";
    const string TestScheme = "ControllerQueryTest";

    [Theory]
    [InlineData(nameof(RoleQueries.ReadArc), ReaderRole, HttpStatusCode.OK)]
    [InlineData(nameof(RoleQueries.ReadArc), "Writer", HttpStatusCode.Unauthorized)]
    [InlineData(nameof(RoleQueries.ReadArc), null, HttpStatusCode.Unauthorized)]
    [InlineData(nameof(RoleQueries.ReadAspNet), ReaderRole, HttpStatusCode.OK)]
    [InlineData(nameof(RoleQueries.ReadAspNet), "Writer", HttpStatusCode.Unauthorized)]
    [InlineData(nameof(RoleQueries.ReadAspNet), null, HttpStatusCode.Unauthorized)]
    public async Task should_only_allow_a_caller_in_the_required_role(string action, string? role, HttpStatusCode expected)
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc(configureBuilder: arc => arc.WithoutControllers());
        builder.Services.AddAuthentication(TestScheme).AddScheme<AuthenticationSchemeOptions, Credentials>(TestScheme, _ => { });
        builder.Services.AddControllers(options => options.AddCQRS()).ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new RoleQueryFeature());
        });
        builder.Services.AddSingleton<IInstancesOf<IQueryPerformerProvider>>(services =>
            new KnownInstancesOf<IQueryPerformerProvider>(services.GetRequiredService<QueryPerformerProvider>()));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseCratisArc();
        app.MapControllers();
        await app.StartAsync(token);

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        if (role is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        using var stream = await client.GetAsync(ObservableQueryDemultiplexerEndpointMapper.SseRoute, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        stream.StatusCode.ShouldEqual(HttpStatusCode.OK);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(deadline.Token));
        var json = app.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        var connected = await ReadSse(reader, json, deadline.Token);
        var query = new ObservableQuerySubscriptionRequest($"{typeof(RoleQueries).FullName}.{action}");
        using var subscribe = await client.PostAsJsonAsync(
            ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute,
            new ObservableQuerySSESubscribeRequest(((JsonElement)connected.Payload!).GetString()!, "role-query", query),
            json,
            deadline.Token);

        subscribe.StatusCode.ShouldEqual(expected);
        var result = await ReadSse(reader, json, deadline.Token);
        result.QueryId.ShouldEqual("role-query");
        result.Type.ShouldEqual(expected == HttpStatusCode.OK ? ObservableQueryHubMessageType.QueryResult : ObservableQueryHubMessageType.Unauthorized);
    }

    static async Task<ObservableQueryHubMessage> ReadSse(StreamReader reader, JsonSerializerOptions json, CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return JsonSerializer.Deserialize<ObservableQueryHubMessage>(line["data: ".Length..], json)!;
            }
        }

        throw new EndOfStreamException("The hub closed before sending its subscription result.");
    }

    [NonController]
    [ApiController]
    [Route("role-query")]
    public class RoleQueries : ControllerBase
    {
        [HttpGet("arc")]
        [Authorization.Roles(ReaderRole)]
        public string ReadArc() => "read";

        [HttpGet("aspnet")]
        [Reader]
        public string ReadAspNet() => "read";
    }

    sealed class ReaderAttribute : AuthorizeAttribute
    {
        public ReaderAttribute() => Roles = ReaderRole;
    }

    sealed class RoleQueryFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
            feature.Controllers.Add(typeof(RoleQueries).GetTypeInfo());
    }

    sealed class Credentials(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Request.Headers["X-Test-Role"].FirstOrDefault() is { } role
                ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "reader-spec"), new Claim(ClaimTypes.Role, role)], TestScheme)), TestScheme))
                : AuthenticateResult.NoResult());
    }
}
