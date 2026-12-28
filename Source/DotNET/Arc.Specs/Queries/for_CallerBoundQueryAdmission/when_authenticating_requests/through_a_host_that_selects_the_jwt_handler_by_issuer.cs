// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace Cratis.Arc.Queries.for_CallerBoundQueryAdmission.when_authenticating_requests;

public partial class through_the_http_hosts
{
    const string _issuerA = "https://issuer-a.example/";
    const string _issuerB = "https://issuer-b.example/";
    const string _unknownIssuer = "https://unknown-issuer.example/";
    const string _issuerSelector = "issuer-selector";
    const string _jwtCommandRoute = "/spec/jwt-command";
    const string _jwtQueryRoute = "/spec/jwt-query";
    const string _jwtMvcRoute = "/spec/jwt-mvc";
    static readonly SymmetricSecurityKey _keyA = new("jwt-a signing key for specs only"u8.ToArray());
    static readonly SymmetricSecurityKey _keyB = new("jwt-b signing key for specs only"u8.ToArray());

    public enum JwtOperation
    {
        Command = 0,
        Query = 1,
        Mvc = 2,
        WebSocket = 3
    }

    public enum JwtToken
    {
        FromIssuerA = 0,
        FromIssuerB = 1,
        NamingIssuerAWithAnotherKey = 2,
        FromUnknownIssuer = 3,
        MalformedWithTheShapeOfAJwt = 4
    }

    [Theory]
    [InlineData(JwtOperation.Command, JwtToken.FromIssuerA, HttpStatusCode.OK, "caller-a")]
    [InlineData(JwtOperation.Command, JwtToken.FromIssuerB, HttpStatusCode.OK, "caller-b")]
    [InlineData(JwtOperation.Command, JwtToken.NamingIssuerAWithAnotherKey, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Command, JwtToken.FromUnknownIssuer, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Command, JwtToken.MalformedWithTheShapeOfAJwt, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Query, JwtToken.FromIssuerA, HttpStatusCode.OK, "caller-a")]
    [InlineData(JwtOperation.Query, JwtToken.FromIssuerB, HttpStatusCode.OK, "caller-b")]
    [InlineData(JwtOperation.Query, JwtToken.NamingIssuerAWithAnotherKey, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Query, JwtToken.FromUnknownIssuer, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Query, JwtToken.MalformedWithTheShapeOfAJwt, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Mvc, JwtToken.FromIssuerA, HttpStatusCode.OK, "caller-a")]
    [InlineData(JwtOperation.Mvc, JwtToken.FromIssuerB, HttpStatusCode.OK, "caller-b")]
    [InlineData(JwtOperation.Mvc, JwtToken.NamingIssuerAWithAnotherKey, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Mvc, JwtToken.FromUnknownIssuer, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.Mvc, JwtToken.MalformedWithTheShapeOfAJwt, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.WebSocket, JwtToken.FromIssuerA, HttpStatusCode.OK, "caller-a")]
    [InlineData(JwtOperation.WebSocket, JwtToken.FromIssuerB, HttpStatusCode.OK, "caller-b")]
    [InlineData(JwtOperation.WebSocket, JwtToken.NamingIssuerAWithAnotherKey, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.WebSocket, JwtToken.FromUnknownIssuer, HttpStatusCode.Unauthorized, "")]
    [InlineData(JwtOperation.WebSocket, JwtToken.MalformedWithTheShapeOfAJwt, HttpStatusCode.Unauthorized, "")]
    public async Task should_run_the_operation_only_for_a_token_that_the_handler_of_its_issuer_accepts(
        JwtOperation operation, JwtToken token, HttpStatusCode expectedStatus, string expectedCallers)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var probe = new JwtExecutionProbe();
        await using var host = BuildIssuerSelectingHost(probe);
        await host.StartAsync(timeout.Token);
        using var client = CreateClient(host);
        var authorization = $"Bearer {token switch
        {
            JwtToken.FromIssuerA => IssueJwt(_issuerA, _keyA, "caller-a"),
            JwtToken.FromIssuerB => IssueJwt(_issuerB, _keyB, "caller-b"),
            JwtToken.NamingIssuerAWithAnotherKey => IssueJwt(_issuerA, _keyB, "caller-a"),
            JwtToken.FromUnknownIssuer => IssueJwt(_unknownIssuer, _keyB, "caller-b"),
            _ => "e30.not-json.c2ln"
        }}";
        client.DefaultRequestHeaders.Add("Authorization", authorization);

        var status = await InvokeJwtOperation(host, client, operation, timeout.Token);

        (status, string.Join(',', probe.Callers)).ShouldEqual((expectedStatus, expectedCallers));
    }

    [Theory]
    [InlineData(JwtOperation.Command, _issuerA)]
    [InlineData(JwtOperation.Command, _issuerB)]
    [InlineData(JwtOperation.Query, _issuerA)]
    [InlineData(JwtOperation.Query, _issuerB)]
    [InlineData(JwtOperation.Mvc, _issuerA)]
    [InlineData(JwtOperation.Mvc, _issuerB)]
    [InlineData(JwtOperation.WebSocket, _issuerA)]
    [InlineData(JwtOperation.WebSocket, _issuerB)]
    public async Task should_refuse_a_valid_token_when_the_policy_names_the_handlers_of_both_issuers(JwtOperation operation, string issuer)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var probe = new JwtExecutionProbe();
        await using var host = BuildIssuerSelectingHost(probe, _issuerA, _issuerB);
        await host.StartAsync(timeout.Token);
        using var client = CreateClient(host);
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {IssueJwt(issuer, issuer == _issuerA ? _keyA : _keyB, "caller")}");

        var status = await InvokeJwtOperation(host, client, operation, timeout.Token);

        (status, string.Join(',', probe.Callers)).ShouldEqual((HttpStatusCode.Unauthorized, string.Empty));
    }

    static WebApplication BuildIssuerSelectingHost(JwtExecutionProbe probe, params string[] policySchemes)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc();
        builder.Services.AddControllers().ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new JwtControllerFeature());
        });
        builder.Services.AddAuthentication(_issuerSelector)
            .AddPolicyScheme(_issuerSelector, null, options => options.ForwardDefaultSelector = SelectSchemeByIssuer)
            .AddJwtBearer(_issuerA, options => ConfigureJwt(options, _issuerA, _keyA))
            .AddJwtBearer(_issuerB, options => ConfigureJwt(options, _issuerB, _keyB));
        var authorization = builder.Services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder(_issuerSelector).RequireAuthenticatedUser().Build());
        if (policySchemes.Length > 0)
        {
            // MVC takes schemes from the default policy, Arc's model-bound operations from the fallback policy.
            var policy = new AuthorizationPolicyBuilder(policySchemes).RequireAuthenticatedUser().Build();
            authorization.SetDefaultPolicy(policy).SetFallbackPolicy(policy);
        }

        RegisterJwtArtifacts(builder.Services, probe);

        var app = builder.Build();
        app.UseWebSockets();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseCratisArc();
        app.MapControllers();
        return app;
    }

    static string SelectSchemeByIssuer(Microsoft.AspNetCore.Http.HttpContext context) =>
        ReadIssuer(context.Request.Headers.Authorization.ToString()) == _issuerB ? _issuerB : _issuerA;

    static string? ReadIssuer(string authorization)
    {
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return new JsonWebToken(authorization["Bearer ".Length..].Trim()).Issuer;
        }
        catch (ArgumentException)
        {
            // Not a readable JWT. The handler that gets it refuses it.
            return null;
        }
    }

    static void ConfigureJwt(JwtBearerOptions options, string issuer, SymmetricSecurityKey key)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = "spec",
            IssuerSigningKey = key
        };
    }

    static string IssueJwt(string issuer, SymmetricSecurityKey key, string subject) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = issuer,
        Audience = "spec",
        Subject = new ClaimsIdentity([new Claim("sub", subject)]),
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
    });

    static async Task<HttpStatusCode> InvokeJwtOperation(IHost host, HttpClient client, JwtOperation operation, CancellationToken cancellation)
    {
        if (operation == JwtOperation.WebSocket)
        {
            return await SubscribeWithJwt(host, client, cancellation);
        }

        using var response = operation switch
        {
            JwtOperation.Command => await client.PostAsJsonAsync(_jwtCommandRoute, new { }, cancellation),
            JwtOperation.Mvc => await client.GetAsync(_jwtMvcRoute, cancellation),
            _ => await client.GetAsync(_jwtQueryRoute, cancellation)
        };
        return response.StatusCode;
    }

    static async Task<HttpStatusCode> SubscribeWithJwt(IHost host, HttpClient client, CancellationToken cancellation)
    {
        var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        socket.Options.SetRequestHeader("Authorization", client.DefaultRequestHeaders.GetValues("Authorization").Single());
        var uri = new UriBuilder(client.BaseAddress!) { Scheme = "ws", Path = ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute }.Uri;
        try
        {
            await socket.ConnectAsync(uri, cancellation);
        }
        catch (WebSocketException) when (socket.HttpStatusCode == HttpStatusCode.Unauthorized)
        {
            return socket.HttpStatusCode;
        }

        (await Receive(socket, json, cancellation)).Type.ShouldEqual(ObservableQueryHubMessageType.Connected);
        var message = new ObservableQueryHubMessage
        {
            Type = ObservableQueryHubMessageType.Subscribe,
            QueryId = _queryId,
            Payload = new ObservableQuerySubscriptionRequest($"{typeof(JwtQueries).FullName}.{nameof(JwtQueries.Caller)}")
        };
        await socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message, json)), System.Net.WebSockets.WebSocketMessageType.Text, true, cancellation);
        var reply = await Receive(socket, json, cancellation);
        return reply.Type switch
        {
            ObservableQueryHubMessageType.QueryResult => HttpStatusCode.OK,
            ObservableQueryHubMessageType.Unauthorized => HttpStatusCode.Unauthorized,
            _ => HttpStatusCode.InternalServerError
        };
    }

    static void RegisterJwtArtifacts(IServiceCollection services, JwtExecutionProbe probe)
    {
        services.AddSingleton(probe);
        services.Configure<ArcOptions>(options => options.Query.SingleRequestSubscribe = true);
        var handler = new ModelBoundCommandHandler(typeof(JwtCommand), typeof(JwtCommand).GetMethod(nameof(JwtCommand.Handle))!);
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
            var type = typeof(JwtQueries);
            var performer = new ModelBoundQueryPerformer(
                type,
                type.FullName!,
                type.GetMethod(nameof(JwtQueries.Caller))!,
                provider.GetRequiredService<IServiceProviderIsService>(),
                provider.GetRequiredService<Authorization.IAuthorizationEvaluator>());
            var catalog = Substitute.For<IQueryPerformerProviders>();
            catalog.Performers.Returns([performer]);
            catalog.TryGetPerformersFor(Arg.Any<FullyQualifiedQueryName>(), out Arg.Any<IQueryPerformer?>()).Returns(call =>
            {
                call[1] = performer;
                return true;
            });
            return catalog;
        });
    }

    [Path(_jwtCommandRoute), Authorization.Authorize]
    public record JwtCommand
    {
        public void Handle(JwtExecutionProbe probe, ICurrentPrincipalAccessor principal) => probe.Record(principal.Current?.FindFirst("sub")?.Value);
    }

    public record JwtQueries
    {
        [Path(_jwtQueryRoute), Authorization.Authorize]
        public static string Caller(JwtExecutionProbe probe, [CallerIdentity(CallerIdentityPart.Id)] string id) => probe.Record(id);
    }

    public class JwtExecutionProbe
    {
        public ConcurrentQueue<string> Callers { get; } = new();

        public string Record(string? caller)
        {
            Callers.Enqueue(caller ?? string.Empty);
            return caller ?? string.Empty;
        }
    }

    [Route(_jwtMvcRoute), AspNetResult]
    public class JwtController(JwtExecutionProbe probe) : ControllerBase
    {
        [HttpGet, MvcAuthorize]
        public IActionResult Get() => Ok(probe.Record(User.FindFirst("sub")?.Value));
    }

    sealed class JwtControllerFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) => feature.Controllers.Add(typeof(JwtController).GetTypeInfo());
    }
}
