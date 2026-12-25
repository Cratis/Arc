// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MvcAllowAnonymous = Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace Cratis.Arc.Authorization.for_UnprotectedControllerActionsStartupWarning;

[Collection("UsesCurrentDirectory")]
public class when_starting_a_host
{
    public enum Setup
    {
        Nothing = 0,
        FallbackPolicy = 1,
        FailingPolicyProvider = 2,
        AuthorizedEndpoints = 3,
        GlobalAuthorizeFilter = 4,
        GlobalCustomAuthorizationFilter = 5
    }

    [Theory]
    [InlineData(typeof(OpenController), nameof(OpenController.Change), nameof(OpenController.Read))]
    [InlineData(typeof(PartlyProtectedController), nameof(PartlyProtectedController.Open))]
    [InlineData(typeof(ArcAuthorizedController), nameof(ArcAuthorizedController.Change))]
    public async Task should_warn_once_naming_only_the_open_commands_and_queries(Type controller, params string[] expected)
    {
        var warnings = await WarningsFor(controller, true, Setup.Nothing);
        warnings.Length.ShouldEqual(1);
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .Where(name => warnings[0].Contains($"{controller.FullName}.{name}", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ShouldContainOnly(expected);
    }

    [Theory]
    [InlineData(typeof(OpenController), null, Setup.Nothing)]
    [InlineData(typeof(OpenController), false, Setup.Nothing)]
    [InlineData(typeof(OpenController), true, Setup.FallbackPolicy)]
    [InlineData(typeof(OpenController), true, Setup.FailingPolicyProvider)]
    [InlineData(typeof(OpenController), true, Setup.AuthorizedEndpoints)]
    [InlineData(typeof(OpenController), true, Setup.GlobalAuthorizeFilter)]
    [InlineData(typeof(OpenController), true, Setup.GlobalCustomAuthorizationFilter)]
    [InlineData(typeof(AuthorizedController), true, Setup.Nothing)]
    [InlineData(typeof(AnonymousController), true, Setup.Nothing)]
    [InlineData(typeof(ArcAnonymousController), true, Setup.Nothing)]
    [InlineData(typeof(PlainController), true, Setup.Nothing)]
    [InlineData(null, true, Setup.Nothing)]
    public async Task should_start_without_warning(Type? controller, bool? requireAuthentication, Setup setup) =>
        (await WarningsFor(controller, requireAuthentication, setup)).ShouldBeEmpty();

    static async Task<string[]> WarningsFor(Type? controller, bool? requireAuthentication, Setup setup)
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc(options => options.RequireAuthenticationByDefault = requireAuthentication);
        var logs = new CapturedWarnings();
        builder.Logging.AddProvider(logs);

        // The endpoints are what matters here, so no port is opened.
        var server = Substitute.For<IServer>();
        server.Features.Returns(new FeatureCollection());
        builder.Services.AddSingleton(server);
        builder.Services.AddControllers(options =>
        {
            if (setup == Setup.GlobalAuthorizeFilter) options.Filters.Add(new AuthorizeFilter());
            if (setup == Setup.GlobalCustomAuthorizationFilter) options.Filters.Add<CustomAuthorizationFilter>();
        }).ConfigureApplicationPartManager(parts => parts.FeatureProviders.Add(new OnlyController(controller)));

        if (setup == Setup.FallbackPolicy)
        {
            builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        }
        if (setup == Setup.FailingPolicyProvider)
        {
            builder.Services.AddSingleton<IAuthorizationPolicyProvider, FailingPolicyProvider>();
        }

        await using var app = builder.Build();
        app.UseCratisArc();
        var endpoints = app.MapControllers();
        if (setup == Setup.AuthorizedEndpoints)
        {
            endpoints.RequireAuthorization();
        }

        await app.StartAsync(global::Xunit.TestContext.Current.CancellationToken);
        await app.StopAsync(global::Xunit.TestContext.Current.CancellationToken);
        return [.. logs.Messages];
    }

    [Route("open")]
    public class OpenController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;

        [HttpGet]
        public string Read() => "read";

        [HttpDelete]
        public Task NotRecognizedByArc() => Task.CompletedTask;
    }

    [Route("partly-protected")]
    public class PartlyProtectedController : ControllerBase
    {
        [HttpPost("open")]
        public Task Open() => Task.CompletedTask;

        [HttpPost("protected")]
        [MvcAuthorize]
        public Task Protected() => Task.CompletedTask;

        [HttpPost("public")]
        [MvcAllowAnonymous]
        public Task Public() => Task.CompletedTask;
    }

    [Route("arc-authorized")]
    [Authorize]
    public class ArcAuthorizedController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;
    }

    [Route("authorized")]
    [MvcAuthorize]
    public class AuthorizedController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;
    }

    [Route("anonymous")]
    [MvcAllowAnonymous]
    public class AnonymousController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;
    }

    [Route("arc-anonymous")]
    [AllowAnonymous]
    public class ArcAnonymousController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;
    }

    [Route("plain")]
    [AspNetResult]
    public class PlainController : ControllerBase
    {
        [HttpPost]
        public Task Change() => Task.CompletedTask;
    }

    public class CustomAuthorizationFilter : IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context) => Task.CompletedTask;
    }

    public class PolicyStoreUnavailable : Exception;

    public class FailingPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options), IAuthorizationPolicyProvider
    {
        Task<AuthorizationPolicy?> IAuthorizationPolicyProvider.GetFallbackPolicyAsync() => throw new PolicyStoreUnavailable();
    }

    sealed class OnlyController(Type? controller) : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
        {
            feature.Controllers.Clear();
            if (controller is not null)
            {
                feature.Controllers.Add(controller.GetTypeInfo());
            }
        }
    }

    sealed class CapturedWarnings : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) =>
            categoryName == typeof(UnprotectedControllerActionsStartupWarning).FullName ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue(formatter(state, exception));

        public void Dispose()
        {
        }
    }
}
