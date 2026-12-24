// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Security.Claims;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ControllerBased;
using Cratis.Execution;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization.for_AuthorizationEvaluator;

[Collection("UsesCurrentDirectory")]
public class when_aspnet_host_requires_authentication_by_default : Specification
{
    bool _missingCaller;
    bool _unauthenticatedCaller;
    bool _authenticatedCaller;
    bool _system;
    bool _anonymousQuery;

    async Task Because()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc(options => options.RequireAuthenticationByDefault = true);
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var execution = scope.ServiceProvider.GetRequiredService<ISystemExecution>();
        _missingCaller = await IsAuthorized(scope.ServiceProvider, nameof(UndeclaredController.Undeclared));
        _anonymousQuery = await IsAuthorized(scope.ServiceProvider, nameof(UndeclaredController.Public));
        using (execution.As(new ClaimsPrincipal(new ClaimsIdentity())))
        {
            _unauthenticatedCaller = await IsAuthorized(scope.ServiceProvider, nameof(UndeclaredController.Undeclared));
        }

        using (execution.As(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "someone")], "test"))))
        {
            _authenticatedCaller = await IsAuthorized(scope.ServiceProvider, nameof(UndeclaredController.Undeclared));
        }

        using (execution.AsSystem())
        {
            _system = await IsAuthorized(scope.ServiceProvider, nameof(UndeclaredController.Undeclared));
        }
    }

    [Fact] void should_refuse_a_missing_caller() => _missingCaller.ShouldBeFalse();
    [Fact] void should_refuse_an_unauthenticated_caller() => _unauthenticatedCaller.ShouldBeFalse();
    [Fact] void should_allow_an_authenticated_caller() => _authenticatedCaller.ShouldBeTrue();
    [Fact] void should_allow_the_system() => _system.ShouldBeTrue();
    [Fact] void should_allow_an_explicitly_anonymous_query() => _anonymousQuery.ShouldBeTrue();

    static Task<bool> IsAuthorized(IServiceProvider services, string action)
    {
        var performer = new ControllerQueryPerformer(
            new ControllerActionDescriptor
            {
                ControllerTypeInfo = typeof(UndeclaredController).GetTypeInfo(),
                MethodInfo = typeof(UndeclaredController).GetMethod(action)!,
                ActionName = action
            },
            services.GetRequiredService<IServiceProviderIsService>(),
            services.GetRequiredService<IAuthorizationEvaluator>());
        var context = new QueryContext(performer.FullyQualifiedName, CorrelationId.New(), Paging.NotPaged, Sorting.None);
        return services.GetRequiredService<AuthorizationEvaluation>().IsAuthorized(performer.AuthorizationMethod, context, services, CancellationToken.None, () => performer.IsAuthorized(context));
    }

    public class UndeclaredController : ControllerBase
    {
        public string Undeclared() => "undeclared";

        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public string Public() => "public";
    }
}
