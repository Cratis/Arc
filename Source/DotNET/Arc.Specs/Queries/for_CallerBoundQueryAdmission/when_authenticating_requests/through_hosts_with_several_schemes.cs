// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace Cratis.Arc.Queries.for_CallerBoundQueryAdmission.when_authenticating_requests;

public partial class through_the_http_hosts
{
    const string _jwtA = "https://issuer-a.example/";
    const string _jwtB = "https://issuer-b.example/";
    const string _jwtPolicy = "multi-jwt";
    const string _selector = "selector";
    const string _identityBearer = "identity-token";
    const string _singleUse = "single-use";
    const string _storedLogin = "stored-login";
    const string _partner = "partner";
    const string _jwtCaller = "token-caller";
    const string _jwtCommand = "/spec/jwt-command";
    const string _jwtQuery = "/spec/jwt-query";
    const string _jwtCallerQuery = "/spec/jwt-caller-query";
    const string _jwtMvc = "/spec/jwt-mvc";
    const string _openIddict = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
    static readonly SymmetricSecurityKey _keyA = new("jwt-a signing key for specs only"u8.ToArray());
    static readonly SymmetricSecurityKey _keyB = new("jwt-b signing key for specs only"u8.ToArray());
    static readonly ObservableQuerySubscriptionRequest _jwtSubscription = new($"{typeof(JwtQueries).FullName}.{nameof(JwtQueries.Caller)}");

    public enum JwtOperation
    {
        Command = 0,
        Query = 1,
        CallerQuery = 2,
        WebSocket = 3,
        SsePost = 4,
        SseGet = 5,
        Mvc = 6,
        MvcForm = 7
    }

    public enum JwtPresentation
    {
        Header = 0,
        Query = 1,
        DifferentHeader = 2,
        CookieAndRejectedBearer = 3,
        CookieAndOneRejection = 4,
        RejectedBearer = 5,
        DuplicateHeader = 6,
        HeaderAndQuery = 7,
        RejectedCookieToken = 8,
        Throwing = 9,
        Selector = 10,
        SelectorWithCookie = 11,
        OpenIddict = 12,
        IdentityBearer = 13,
        DefaultSchemeToken = 14,
        SingleUseHeader = 15,
        CookieAndRefusedCaller = 16,
        StoredFailure = 17,
        HttpAccessor = 18,
        OpenIddictWithoutSelector = 19,
        PeekedForm = 20,
        StoredLoginAndRejectedBearer = 21,
        RejectedPartner = 22
    }

    [Theory]
    [InlineData(JwtOperation.Command, false)]
    [InlineData(JwtOperation.Command, true)]
    [InlineData(JwtOperation.Query, false)]
    [InlineData(JwtOperation.Query, true)]
    [InlineData(JwtOperation.CallerQuery, false)]
    [InlineData(JwtOperation.CallerQuery, true)]
    [InlineData(JwtOperation.WebSocket, false)]
    [InlineData(JwtOperation.WebSocket, true)]
    [InlineData(JwtOperation.SsePost, false)]
    [InlineData(JwtOperation.SsePost, true)]
    [InlineData(JwtOperation.SseGet, false)]
    [InlineData(JwtOperation.SseGet, true)]
    [InlineData(JwtOperation.Mvc, false)]
    [InlineData(JwtOperation.Mvc, true)]
    public async Task should_admit_one_bearer_accepted_by_either_jwt_scheme(JwtOperation operation, bool reverse) =>
        (await RequestWithSeveralSchemes(operation, JwtPresentation.Header, reverse)).ShouldEqual((HttpStatusCode.OK, _jwtCaller));

    [Theory]
    [InlineData(JwtOperation.Command)]
    [InlineData(JwtOperation.Query)]
    public async Task should_admit_a_bearer_for_the_operation_scheme_when_the_default_scheme_rejects_it(JwtOperation operation) =>
        (await RequestWithSeveralSchemes(operation, JwtPresentation.Header, defaultSchemeA: true)).ShouldEqual((HttpStatusCode.OK, _jwtCaller));

    [Theory]
    [InlineData(JwtOperation.Command)]
    [InlineData(JwtOperation.Query)]
    [InlineData(JwtOperation.CallerQuery)]
    [InlineData(JwtOperation.Mvc)]
    public async Task should_refuse_a_bearer_when_only_the_default_scheme_accepts_it(JwtOperation operation) =>
        (await RequestWithSeveralSchemes(operation, JwtPresentation.DefaultSchemeToken, defaultSchemeA: true)).ShouldEqual((HttpStatusCode.Unauthorized, string.Empty));

    [Theory]
    [InlineData(JwtPresentation.Query)]
    [InlineData(JwtPresentation.Selector)]
    [InlineData(JwtPresentation.SelectorWithCookie)]
    [InlineData(JwtPresentation.OpenIddict)]
    [InlineData(JwtPresentation.IdentityBearer)]
    [InlineData(JwtPresentation.HttpAccessor)]
    public async Task should_admit_the_only_accepted_bearer(JwtPresentation presentation) =>
        (await RequestWithSeveralSchemes(JwtOperation.Query, presentation)).ShouldEqual((HttpStatusCode.OK, _jwtCaller));

    [Theory]
    [InlineData(JwtPresentation.DifferentHeader)]
    [InlineData(JwtPresentation.CookieAndRejectedBearer)]
    [InlineData(JwtPresentation.CookieAndOneRejection)]
    [InlineData(JwtPresentation.RejectedBearer)]
    [InlineData(JwtPresentation.DuplicateHeader)]
    [InlineData(JwtPresentation.HeaderAndQuery)]
    [InlineData(JwtPresentation.RejectedCookieToken)]
    [InlineData(JwtPresentation.Throwing)]
    [InlineData(JwtPresentation.SingleUseHeader)]
    [InlineData(JwtPresentation.CookieAndRefusedCaller)]
    public async Task should_refuse_a_separate_rejected_credential_or_an_ambiguous_presentation(JwtPresentation presentation) =>
        (await RequestWithSeveralSchemes(JwtOperation.Query, presentation)).ShouldEqual((HttpStatusCode.Unauthorized, string.Empty));

    [Theory]
    [InlineData(JwtOperation.Command)]
    [InlineData(JwtOperation.Query)]
    [InlineData(JwtOperation.CallerQuery)]
    [InlineData(JwtOperation.Mvc)]
    public async Task should_refuse_a_failure_that_the_application_stored(JwtOperation operation) =>
        (await RequestWithSeveralSchemes(operation, JwtPresentation.StoredFailure)).ShouldEqual((HttpStatusCode.Unauthorized, string.Empty));

    [Theory]
    [InlineData(JwtPresentation.OpenIddictWithoutSelector)]
    [InlineData(JwtPresentation.PeekedForm)]
    public async Task should_give_the_operation_the_whole_form_when_a_scheme_looks_for_a_token_in_it(JwtPresentation presentation) =>
        (await RequestWithSeveralSchemes(JwtOperation.MvcForm, presentation)).ShouldEqual((HttpStatusCode.OK, $"{_jwtCaller},submitted"));

    [Theory]
    [InlineData(JwtOperation.Query, JwtPresentation.RejectedPartner)]
    [InlineData(JwtOperation.Mvc, JwtPresentation.RejectedPartner)]
    [InlineData(JwtOperation.Mvc, JwtPresentation.StoredLoginAndRejectedBearer)]
    public async Task should_refuse_when_a_scheme_depends_on_state_that_only_the_live_request_has(JwtOperation operation, JwtPresentation presentation) =>
        (await RequestWithSeveralSchemes(operation, presentation)).ShouldEqual((HttpStatusCode.Unauthorized, string.Empty));

    [Fact]
    public async Task should_admit_overlapping_subscriptions_when_another_subscription_writes_request_items()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var cancellation = timeout.Token;
        var probe = new JwtExecutionProbe();
        var overlap = new RetryOverlap();
        await using var host = BuildJwtHost(probe, JwtPresentation.Header, reverse: false, defaultSchemeA: false, overlap);
        await host.StartAsync(cancellation);
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var uri = new UriBuilder(address) { Scheme = "ws", Path = ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute }.Uri;
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", $"Bearer {IssueJwt(_jwtB, _keyB)}");
        await socket.ConnectAsync(uri, cancellation);
        var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        (await Receive(socket, json, cancellation)).Type.ShouldEqual(ObservableQueryHubMessageType.Connected);
        await SendJwtSubscription(socket, "first", json, cancellation);
        await overlap.FirstRetry.Task.WaitAsync(cancellation);
        await SendJwtSubscription(socket, "second", json, cancellation);
        var first = await Receive(socket, json, cancellation);
        var second = await Receive(socket, json, cancellation);
        new[] { first, second }.OrderBy(frame => frame.QueryId).Select(frame => (frame.QueryId!, frame.Type)).ToArray().ShouldEqual(
            new[] { ("first", ObservableQueryHubMessageType.QueryResult), ("second", ObservableQueryHubMessageType.QueryResult) });
        probe.Callers.ToArray().ShouldEqual(new[] { _jwtCaller, _jwtCaller });
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, cancellation);
    }

    static Task SendJwtSubscription(ClientWebSocket socket, string id, JsonSerializerOptions json, CancellationToken cancellation)
    {
        var message = new ObservableQueryHubMessage
        {
            Type = ObservableQueryHubMessageType.Subscribe,
            QueryId = id,
            Payload = _jwtSubscription
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, json);
        return socket.SendAsync(new ArraySegment<byte>(bytes), System.Net.WebSockets.WebSocketMessageType.Text, true, cancellation);
    }

    static async Task<HttpStatusCode> SendTwoAuthorizationValues(Uri address, CancellationToken cancellation)
    {
        using var connection = new TcpClient();
        await connection.ConnectAsync(address.Host, address.Port, cancellation);
        await using var stream = connection.GetStream();
        var request = $"GET {_jwtQuery} HTTP/1.1\r\nHost: {address.Authority}\r\nAuthorization: Bearer {IssueJwt(_jwtB, _keyB)}\r\nAuthorization: Bearer untrusted\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(request), cancellation);
        using var reader = new StreamReader(stream);
        var response = await reader.ReadLineAsync(cancellation);
        return (HttpStatusCode)int.Parse(response!.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
    }

    static async Task<(HttpStatusCode, string)> RequestWithSeveralSchemes(
        JwtOperation operation, JwtPresentation presentation, bool reverse = false, bool defaultSchemeA = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(global::Xunit.TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var probe = new JwtExecutionProbe();
        await using var host = BuildJwtHost(probe, presentation, reverse, defaultSchemeA);
        await host.StartAsync(timeout.Token);
        var address = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var query = PresentCredentials(client, host.Services, presentation);
        var status = presentation == JwtPresentation.DuplicateHeader
            ? await SendTwoAuthorizationValues(client.BaseAddress, timeout.Token)
            : await InvokeJwtOperation(host, client, operation, query, timeout.Token);
        return (status, string.Join(',', probe.Callers));
    }

    static WebApplication BuildJwtHost(JwtExecutionProbe probe, JwtPresentation presentation, bool reverse, bool defaultSchemeA, RetryOverlap? overlap = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCratisArc();
        builder.Services.AddControllers().ConfigureApplicationPartManager(parts =>
        {
            parts.ApplicationParts.Clear();
            parts.FeatureProviders.Add(new JwtControllerFeature());
        });
        var authentication = builder.Services.AddAuthentication(options =>
        {
            if (defaultSchemeA)
            {
                options.DefaultAuthenticateScheme = _jwtA;
            }
            else if (presentation is JwtPresentation.Throwing or JwtPresentation.StoredFailure)
            {
                options.DefaultAuthenticateScheme = _jwtB;
            }
            else if (presentation == JwtPresentation.StoredLoginAndRejectedBearer)
            {
                options.DefaultAuthenticateScheme = _cookies;
            }
        });
        authentication.AddJwtBearer(_jwtA, options => ConfigureJwt(options, _jwtA, _keyA, presentation))
            .AddJwtBearer(_jwtB, options => ConfigureJwt(options, _jwtB, _keyB, presentation, overlap))
            .AddCookie(_cookies, options => options.Cookie.Name = "spec-session")
            .AddPolicyScheme(_selector, null, options => options.ForwardDefaultSelector = context =>
            context.Request.Headers.Authorization.Count > 0 ?
                presentation is JwtPresentation.OpenIddict or JwtPresentation.IdentityBearer ? _openIddict : _jwtB : _cookies);
        var schemes = JwtPolicySchemes(presentation, reverse, defaultSchemeA);
        var authorization = builder.Services.AddAuthorizationBuilder()
            .AddPolicy(_jwtPolicy, policy => policy.AddAuthenticationSchemes(schemes).RequireAuthenticatedUser());
        if (!defaultSchemeA)
        {
            authorization.SetFallbackPolicy(new AuthorizationPolicyBuilder(presentation == JwtPresentation.Throwing ? [_jwtB] : schemes)
                .RequireAuthenticatedUser().Build());
        }

        if (presentation == JwtPresentation.SingleUseHeader)
        {
            builder.Services.AddSingleton<SingleUse>();
            authentication.AddScheme<AuthenticationSchemeOptions, SingleUseHandler>(_singleUse, null);
        }
        else if (presentation == JwtPresentation.CookieAndRefusedCaller)
        {
            builder.Services.AddSingleton<IClaimsTransformation, RefuseTokenCallers>();
        }
        else if (presentation == JwtPresentation.StoredLoginAndRejectedBearer)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, StoredLoginHandler>(_storedLogin, null);
        }
        else if (presentation == JwtPresentation.RejectedPartner)
        {
            builder.Services.AddScoped<PartnerCheck>();
            authentication.AddScheme<AuthenticationSchemeOptions, PartnerHandler>(_partner, null);
        }

        if (presentation is JwtPresentation.OpenIddict or JwtPresentation.IdentityBearer or JwtPresentation.OpenIddictWithoutSelector or JwtPresentation.PeekedForm)
        {
            authentication.AddBearerToken(_identityBearer);
            var configuration = new OpenIddictConfiguration { Issuer = new Uri(_jwtB) };
            configuration.SigningKeys.Add(_keyB);
            builder.Services.AddOpenIddict().AddValidation(options => options.SetIssuer(_jwtB).SetConfiguration(configuration).UseAspNetCore());
        }

        RegisterJwtArtifacts(builder.Services, probe);
        var app = builder.Build();
        app.UseWebSockets();
        if (overlap is not null)
        {
            app.Use(async (context, next) =>
            {
                if (context.WebSockets.IsWebSocketRequest)
                {
                    overlap.Original = context;
                }

                await next(context);
            });
        }

        if (presentation == JwtPresentation.PeekedForm)
        {
            app.Use(async (context, next) =>
            {
                // The reader keeps the bytes that it has taken from the stream, as with a decompressed request.
                context.Request.Body = new BufferedStream(context.Request.Body);
                var peeked = await context.Request.BodyReader.ReadAsync(context.RequestAborted);
                context.Request.BodyReader.AdvanceTo(peeked.Buffer.Start, peeked.Buffer.End);
                await next(context);
            });
        }
        else if (presentation == JwtPresentation.RejectedPartner)
        {
            app.Use((context, next) =>
            {
                context.RequestServices.GetRequiredService<PartnerCheck>().Rejected = true;
                return next(context);
            });
        }

        app.UseAuthentication();
        app.UseAuthorization();
        if (presentation == JwtPresentation.StoredFailure)
        {
            app.Use((context, next) =>
            {
                context.Features.Set<IAuthenticateResultFeature>(new FailureFromApplication());
                return next(context);
            });
        }

        app.UseCratisArc();
        app.MapControllers();
        return app;
    }

    static string[] JwtPolicySchemes(JwtPresentation presentation, bool reverse, bool defaultSchemeA) => presentation switch
    {
        JwtPresentation.OpenIddict or JwtPresentation.IdentityBearer => [_selector, _identityBearer],
        JwtPresentation.OpenIddictWithoutSelector or JwtPresentation.PeekedForm => [_openIddict, _identityBearer],
        JwtPresentation.StoredLoginAndRejectedBearer => [_storedLogin, _jwtA],
        JwtPresentation.RejectedPartner => [_partner, _jwtB],
        JwtPresentation.Selector or JwtPresentation.SelectorWithCookie => [_selector, _jwtA],
        JwtPresentation.StoredFailure => [],
        JwtPresentation.SingleUseHeader => [_singleUse, _jwtA],
        JwtPresentation.CookieAndRejectedBearer or JwtPresentation.CookieAndOneRejection or JwtPresentation.CookieAndRefusedCaller => [_cookies, _jwtA, _jwtB],
        _ when defaultSchemeA => [_jwtB],
        _ when reverse => [_jwtB, _jwtA],
        _ => [_jwtA, _jwtB]
    };

    static void ConfigureJwt(JwtBearerOptions options, string issuer, SymmetricSecurityKey key, JwtPresentation presentation, RetryOverlap? overlap = null)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = "spec",
            IssuerSigningKey = key,
            NameClaimType = "sub"
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = async message =>
            {
                var request = message.Request;
                if (presentation == JwtPresentation.HttpAccessor &&
                    !ReferenceEquals(message.HttpContext.RequestServices.GetRequiredService<IHttpContextAccessor>().HttpContext, message.HttpContext))
                {
                    throw new InvalidOperationException();
                }

                if (issuer == _jwtA && presentation == JwtPresentation.Throwing)
                {
                    throw new InvalidOperationException();
                }

                if (issuer == _jwtB && presentation == JwtPresentation.CookieAndOneRejection)
                {
                    message.NoResult();
                }
                else if (issuer == _jwtA && presentation == JwtPresentation.DifferentHeader)
                {
                    message.Token = request.Headers["X-Other-Credential"].ToString();
                }
                else if (issuer == _jwtA && presentation == JwtPresentation.RejectedCookieToken)
                {
                    message.Token = request.Cookies["other-token"];
                }
                else if (presentation == JwtPresentation.DuplicateHeader && request.Headers.Authorization.Count > 0)
                {
                    message.Token = request.Headers.Authorization.ToString().Split(',')[0]["Bearer ".Length..];
                }
                else
                {
                    message.Token = request.Query["access_token"].FirstOrDefault();
                }

                if (overlap is not null && request.Headers.Authorization.Count == 0)
                {
                    await overlap.WaitForBothRetries(message.HttpContext.RequestAborted);
                }
            }
        };
    }

    static string PresentCredentials(HttpClient client, IServiceProvider services, JwtPresentation presentation)
    {
        var value = presentation switch
        {
            JwtPresentation.CookieAndRejectedBearer or JwtPresentation.CookieAndOneRejection or JwtPresentation.RejectedBearer or JwtPresentation.SingleUseHeader
                or JwtPresentation.StoredLoginAndRejectedBearer => IssueJwt("https://other.example/", _keyB),
            JwtPresentation.DefaultSchemeToken => IssueJwt(_jwtA, _keyA),
            JwtPresentation.IdentityBearer => services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(_identityBearer)
                .BearerTokenProtector.Protect(JwtTicket(_identityBearer)),
            _ => IssueJwt(_jwtB, _keyB)
        };
        if (presentation is JwtPresentation.CookieAndRejectedBearer or JwtPresentation.CookieAndOneRejection or JwtPresentation.SelectorWithCookie or JwtPresentation.CookieAndRefusedCaller
            or JwtPresentation.StoredLoginAndRejectedBearer)
        {
            var cookie = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(_cookies).TicketDataFormat.Protect(JwtTicket(_cookies));
            client.DefaultRequestHeaders.Add("Cookie", $"spec-session={cookie}");
        }

        if (presentation is JwtPresentation.RejectedCookieToken)
        {
            client.DefaultRequestHeaders.Add("Cookie", "other-token=untrusted");
        }

        if (presentation is JwtPresentation.DifferentHeader)
        {
            client.DefaultRequestHeaders.Add("X-Other-Credential", "untrusted");
        }

        if (presentation != JwtPresentation.Query)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {value}");
        }

        return presentation is JwtPresentation.Query or JwtPresentation.HeaderAndQuery ? $"?access_token={value}" : string.Empty;
    }

    static AuthenticationTicket JwtTicket(string scheme) => new(
        new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", scheme == _cookies ? "cookie-caller" : _jwtCaller)], scheme)),
        new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5) },
        scheme);

    static string IssueJwt(string issuer, SymmetricSecurityKey key) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = issuer,
        Audience = "spec",
        TokenType = "at+jwt",
        Subject = new ClaimsIdentity([new Claim("sub", _jwtCaller)]),
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
    });

    static async Task<HttpStatusCode> InvokeJwtOperation(WebApplication host, HttpClient client, JwtOperation operation, string query, CancellationToken cancellation)
    {
        var json = host.Services.GetRequiredService<IOptions<ArcOptions>>().Value.JsonSerializerOptions;
        switch (operation)
        {
            case JwtOperation.WebSocket:
                using (var socket = new ClientWebSocket())
                {
                    socket.Options.SetRequestHeader("Authorization", client.DefaultRequestHeaders.GetValues("Authorization").Single());
                    var uri = new UriBuilder(client.BaseAddress!) { Scheme = "ws", Path = ObservableQueryDemultiplexerEndpointMapper.WebSocketRoute }.Uri;
                    await socket.ConnectAsync(uri, cancellation);
                    (await Receive(socket, json, cancellation)).Type.ShouldEqual(ObservableQueryHubMessageType.Connected);
                    await SubscribeSocket(socket, _queryId, _jwtSubscription, ObservableQueryHubMessageType.QueryResult, json, cancellation);
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, cancellation);
                    return HttpStatusCode.OK;
                }
            case JwtOperation.SsePost:
            case JwtOperation.SseGet:
                return await InvokeJwtSse(client, operation, json, cancellation);
            default:
                using (var response = operation switch
                {
                    JwtOperation.Command => await client.PostAsJsonAsync(_jwtCommand + query, new { }, cancellation),
                    JwtOperation.CallerQuery => await client.GetAsync(_jwtCallerQuery + query, cancellation),
                    JwtOperation.Mvc => await client.GetAsync(_jwtMvc + query, cancellation),
                    JwtOperation.MvcForm => await client.PostAsync(_jwtMvc + query, new FormUrlEncodedContent([new("value", "submitted")]), cancellation),
                    _ => await client.GetAsync(_jwtQuery + query, cancellation)
                })
                {
                    return response.StatusCode;
                }
        }
    }

    static async Task<HttpStatusCode> InvokeJwtSse(HttpClient client, JwtOperation operation, JsonSerializerOptions json, CancellationToken cancellation)
    {
        var body = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { queryId = _queryId, request = _jwtSubscription }, json));
        var route = ObservableQueryDemultiplexerEndpointMapper.SseRoute + (operation == JwtOperation.SseGet ? $"?subscribe={body}" : string.Empty);
        using var stream = await client.GetAsync(route, HttpCompletionOption.ResponseHeadersRead, cancellation);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(cancellation));
        var connected = await ReadSse(reader, json, cancellation);
        if (operation == JwtOperation.SsePost)
        {
            var connectionId = ((JsonElement)connected.Payload!).GetString()!;
            using var subscribe = await client.PostAsJsonAsync(
                ObservableQueryDemultiplexerEndpointMapper.SseSubscribeRoute,
                new ObservableQuerySSESubscribeRequest(connectionId, _queryId, _jwtSubscription),
                json,
                cancellation);
            subscribe.StatusCode.ShouldEqual(HttpStatusCode.OK);
        }

        (await ReadSse(reader, json, cancellation)).Type.ShouldEqual(ObservableQueryHubMessageType.QueryResult);
        return stream.StatusCode;
    }

    static void RegisterJwtArtifacts(IServiceCollection services, JwtExecutionProbe probe)
    {
        services.AddSingleton(probe);
        services.Configure<ArcOptions>(options => options.Query.SingleRequestSubscribe = true);
        var handler = new ModelBoundCommandHandler(typeof(JwtCommand), typeof(JwtCommand).GetMethod(nameof(JwtCommand.Handle))!);
        var commands = Substitute.For<ICommandHandlerProviders>();
        commands.Handlers.Returns([handler]);
        commands.TryGetHandlerFor(Arg.Any<JwtCommand>(), out Arg.Any<ICommandHandler?>()).Returns(call =>
        {
            call[1] = handler;
            return true;
        });
        services.AddSingleton(commands);
        services.AddSingleton(Substitute.For<ICommandKeys>());
        services.AddSingleton<IQueryPerformerProviders>(provider =>
        {
            var type = typeof(JwtQueries);
            var performers = new[] { nameof(JwtQueries.Ordinary), nameof(JwtQueries.Caller) }.Select(name => new ModelBoundQueryPerformer(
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

    [Path(_jwtCommand), Authorization.Authorize(Policy = _jwtPolicy)]
    public record JwtCommand
    {
        public void Handle(JwtExecutionProbe probe, ICurrentPrincipalAccessor principal) => probe.Record(principal.Current?.FindFirst("sub")?.Value);
    }

    public record JwtQueries
    {
        [Path(_jwtQuery), Authorization.Authorize(Policy = _jwtPolicy)]
        public static string Ordinary(JwtExecutionProbe probe, ICurrentPrincipalAccessor principal) => probe.Record(principal.Current?.FindFirst("sub")?.Value);

        [Path(_jwtCallerQuery), Authorization.Authorize(Policy = _jwtPolicy)]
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

    [Route(_jwtMvc), AspNetResult]
    public class JwtController(JwtExecutionProbe probe) : ControllerBase
    {
        [HttpGet, MvcAuthorize(Policy = _jwtPolicy)]
        public IActionResult Get() => Ok(probe.Record(User.FindFirst("sub")?.Value));

        [HttpPost, MvcAuthorize(Policy = _jwtPolicy)]
        public IActionResult Post([FromForm] string? value)
        {
            probe.Record(User.FindFirst("sub")?.Value);
            return Ok(probe.Record(value));
        }
    }

    sealed class SingleUse
    {
        int _uses;

        internal bool IsFirst() => Interlocked.Increment(ref _uses) == 1;
    }

    sealed class SingleUseHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, SingleUse singleUse)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(singleUse.IsFirst()
            ? AuthenticateResult.Success(JwtTicket(Scheme.Name))
            : AuthenticateResult.Fail("Already used."));
    }

    sealed class StoredLoginHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IHttpContextAccessor accessor)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            accessor.HttpContext?.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Principal is { } principal
                ? AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name))
                : AuthenticateResult.NoResult());
    }

    sealed class PartnerCheck
    {
        internal bool Rejected { get; set; }
    }

    sealed class PartnerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Context.RequestServices.GetRequiredService<PartnerCheck>().Rejected ? AuthenticateResult.Fail("Unknown partner.") : AuthenticateResult.NoResult());
    }

    sealed class RefuseTokenCallers : IClaimsTransformation
    {
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal) =>
            Task.FromResult(principal.HasClaim("iss", _jwtB) ? new ClaimsPrincipal(new ClaimsIdentity()) : principal);
    }

    sealed class FailureFromApplication : IAuthenticateResultFeature
    {
        public AuthenticateResult? AuthenticateResult { get; set; } = AuthenticateResult.Fail("Refused by the application.");
    }

    sealed class RetryOverlap
    {
        readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int _retryCount;

        internal HttpContext Original { get; set; } = null!;

        internal TaskCompletionSource FirstRetry { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal async Task WaitForBothRetries(CancellationToken cancellation)
        {
            if (Interlocked.Increment(ref _retryCount) == 1)
            {
                FirstRetry.SetResult();
                await _both.Task.WaitAsync(cancellation);
            }
            else
            {
                Original.Items[typeof(RetryOverlap)] = true;
                _both.TrySetResult();
            }
        }
    }

    sealed class JwtControllerFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) => feature.Controllers.Add(typeof(JwtController).GetTypeInfo());
    }
}
