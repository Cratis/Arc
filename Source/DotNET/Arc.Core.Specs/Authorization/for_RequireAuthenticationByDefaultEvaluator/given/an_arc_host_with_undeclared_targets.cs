// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Security.Claims;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Authorization.for_RequireAuthenticationByDefaultEvaluator.given;

public abstract class an_arc_host_with_undeclared_targets : Specification
{
    protected static readonly ClaimsPrincipal _unauthenticated = new(new ClaimsIdentity());
    protected static readonly ClaimsPrincipal _member = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "someone")], "test"));

    protected ArcApplication _app;
    protected ISystemExecution _execution;
    protected List<string> _warnings;

    protected virtual bool? RequireAuthenticationByDefault => null;

    protected virtual IEnumerable<Type> CommandTypes => [typeof(UndeclaredCommand), typeof(PublicCommand), typeof(AdminCommand), typeof(ApplicationBaselineCommand)];

    protected async Task<bool> Execute(object command, ClaimsPrincipal? caller = null)
    {
        using var identity = caller is null ? null : _execution.As(caller);
        await using var scope = _app.Services.CreateAsyncScope();
        return (await _app.Services.GetRequiredService<ICommandPipeline>().Execute(command, scope.ServiceProvider)).IsAuthorized;
    }

    protected async Task<bool> Perform(string query, ClaimsPrincipal? caller = null)
    {
        using var identity = caller is null ? null : _execution.As(caller);
        await using var scope = _app.Services.CreateAsyncScope();
        var name = new FullyQualifiedQueryName($"{typeof(Model).FullName}.{query}");
        return (await _app.Services.GetRequiredService<IQueryPipeline>().Perform(name, QueryArguments.Empty, Paging.NotPaged, Sorting.None, scope.ServiceProvider)).IsAuthorized;
    }

    protected Task ValidateAtStartup() => _app.Services.GetRequiredService<AuthorizationConfigurationValidator>().Validate();

    void Establish()
    {
        _warnings = [];
        var builder = ArcApplication.CreateBuilder();
        builder.AddCratisArc(options =>
        {
            if (RequireAuthenticationByDefault is { } requireAuthentication)
            {
                options.RequireAuthenticationByDefault = requireAuthentication;
            }
        });
        builder.Services.AddSingleton(Substitute.For<ICommandKeys>());
        builder.Services.AddSingleton<ILogger<UndeclaredAuthorizationWarnings>>(new LoggerForSpecs<UndeclaredAuthorizationWarnings>(new RecordingLogger(_warnings)));
        var available = Substitute.For<ITypes>();
        available.All.Returns([.. CommandTypes, typeof(Model), typeof(ShippedModel), typeof(QueryHealth)]);
        builder.Services.AddSingleton<ICommandHandlerProviders>(_ =>
        {
            var providers = Substitute.For<IInstancesOf<ICommandHandlerProvider>>();
            providers.GetEnumerator().Returns(call => new ICommandHandlerProvider[] { new CommandHandlerProvider(available) }.AsEnumerable().GetEnumerator());
            return new CommandHandlerProviders(providers);
        });
        builder.Services.AddSingleton<IQueryPerformerProviders>(services =>
        {
            var metadata = Substitute.For<IQueryMetadataRegistry>();
            metadata.All.Returns(new Dictionary<string, Type>
            {
                [$"{typeof(Model).FullName}.{nameof(Model.Undeclared)}"] = typeof(Model),
                [$"{typeof(Model).FullName}.{nameof(Model.Public)}"] = typeof(Model),
                [$"{typeof(ShippedModel).FullName}.{nameof(ShippedModel.Shipped)}"] = typeof(ShippedModel),
                [$"{typeof(QueryHealth).FullName}.{nameof(QueryHealth.ObserveHealth)}"] = typeof(QueryHealth)
            });
            var provider = new QueryPerformerProvider(
                available,
                metadata,
                services.GetRequiredService<IServiceProviderIsService>(),
                services.GetRequiredService<IAuthorizationEvaluator>());
            var providers = Substitute.For<IInstancesOf<IQueryPerformerProvider>>();
            providers.GetEnumerator().Returns(call => new IQueryPerformerProvider[] { provider }.AsEnumerable().GetEnumerator());
            return new QueryPerformerProviders(providers);
        });
        _app = builder.Build();
        _execution = _app.Services.GetRequiredService<ISystemExecution>();
    }

    async Task Destroy() => await _app.DisposeAsync();

    [Command]
    public record UndeclaredCommand
    {
        public void Handle()
        {
        }
    }

    [Command]
    [AllowAnonymous]
    public record PublicCommand
    {
        public void Handle()
        {
        }
    }

    [Command]
    [Authorize(Roles = "Admin")]
    public record AdminCommand
    {
        public void Handle()
        {
        }
    }

    [Command]
    public record ApplicationBaselineCommand
    {
        public void Handle()
        {
        }
    }

    [ReadModel]
    public record Model(string Value)
    {
        public static Model Undeclared() => new("undeclared");

        [AllowAnonymous]
        public static Model Public() => new("public");
    }

    [ReadModel]
    [ExemptFromAuthenticationByDefault]
    public record ShippedModel(string Value)
    {
        public static ShippedModel Shipped() => new("shipped");
    }

    public class ApplicationBaseline : IFallbackAuthorizationEvaluator
    {
        public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(Type type) =>
            type == typeof(ApplicationBaselineCommand) ? [AuthorizationRequirement.FromRoles("Member")] : [];

        public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(MethodInfo method) => [];
    }
}
