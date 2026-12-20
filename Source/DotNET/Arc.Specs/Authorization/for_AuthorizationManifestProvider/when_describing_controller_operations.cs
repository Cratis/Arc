// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ControllerBased;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MvcAllowAnonymous = Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace Cratis.Arc.Authorization.for_AuthorizationManifestProvider;

public class when_describing_controller_operations : Specification
{
    [Theory]
    [InlineData(typeof(PublicReportsController), nameof(PublicReportsController.Create), OperationAuthorization.CommandKind)]
    [InlineData(typeof(ReportsController), nameof(ReportsController.Create), OperationAuthorization.CommandKind)]
    [InlineData(typeof(InheritedPublicReportsController), nameof(InheritedPublicReportsController.Import), OperationAuthorization.CommandKind)]
    [InlineData(typeof(PublicReportsController), nameof(PublicReportsController.Preview), OperationAuthorization.QueryKind)]
    public async Task should_describe_anonymous_operations_without_rejecting_them_at_startup(Type controller, string action, string kind)
    {
        await using var services = ServicesFor(controller, action);
        await services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken);

        var operation = services.GetRequiredService<IAuthorizationManifest>().Current.Operations.Single();
        operation.ShouldEqual(new OperationAuthorization(kind, $"{controller.FullName}.{action}", [], [], [], true));
    }

    [Theory]
    [InlineData(typeof(ReportsController), nameof(ReportsController.Edit), OperationAuthorization.CommandKind, "Editor", new[] { "EditReports" })]
    [InlineData(typeof(FilteredReportsController), nameof(FilteredReportsController.Filtered), OperationAuthorization.QueryKind, "Filterer", new[] { "FilterReports", "ReadReports" })]
    [InlineData(typeof(FilteredReportsController), nameof(FilteredReportsController.Inherited), OperationAuthorization.QueryKind, "Reader", new[] { "InheritedReports", "ReadReports" })]
    [InlineData(typeof(FilteredReportsController), nameof(FilteredReportsController.Archived), OperationAuthorization.QueryKind, "Archivist", new[] { "ReadReports" })]
    [InlineData(typeof(PublicReportsController), nameof(PublicReportsController.All), OperationAuthorization.QueryKind, null, new[] { "ReadReports" })]
    [InlineData(typeof(PublicReportsController), nameof(PublicReportsController.Audit), OperationAuthorization.QueryKind, "Auditor", new string[] { })]
    public async Task should_describe_requirements_from_both_transports(Type controller, string action, string kind, string? role, string[] policies)
    {
        await using var services = ServicesFor(controller, action);
        await services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken);

        var operation = services.GetRequiredService<IAuthorizationManifest>().Current.Operations.Single();
        operation.ShouldEqual(new OperationAuthorization(kind, $"{controller.FullName}.{action}", role is null ? [] : [role], policies, [], false));
    }

    [Fact]
    public async Task should_keep_mvc_controller_roles_on_a_command_with_arc_roles()
    {
        await using var services = ServicesFor(typeof(ReviewsController), nameof(ReviewsController.Approve));
        await services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken);

        var operation = services.GetRequiredService<IAuthorizationManifest>().Current.Operations.Single();
        operation.ShouldEqual(new OperationAuthorization(OperationAuthorization.CommandKind, $"{typeof(ReviewsController).FullName}.{nameof(ReviewsController.Approve)}", ["Drafter", "Reviewer"], [], [], false));
    }

    [Fact]
    public async Task should_reject_anonymous_and_authorize_on_the_same_query_action_at_startup()
    {
        await using var services = ServicesFor(typeof(ReportsController), nameof(ReportsController.Open));

        var failure = await Catch.Exception(() => services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<AmbiguousAuthorizationLevel>();
    }

    [Fact]
    public async Task should_reject_an_inherited_query_anonymous_on_the_base_and_restricted_on_the_controller_at_startup()
    {
        await using var services = ServicesFor(typeof(GuardedArchiveController), nameof(GuardedArchiveController.Listed));

        var failure = await Catch.Exception(() => services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<AmbiguousAuthorizationLevel>();
    }

    [Fact]
    public async Task should_reject_an_unknown_query_policy_even_when_mvc_allows_anonymous()
    {
        await using var services = ServicesFor(typeof(PublicReportsController), nameof(PublicReportsController.All), registerReadPolicy: false);

        var failure = await Catch.Exception(() => services.GetRequiredService<AuthorizationConfigurationValidator>().Validate(Xunit.TestContext.Current.CancellationToken));
        failure.ShouldBeOfExactType<InvalidAuthorizationConfiguration>();
    }

    static ServiceProvider ServicesFor(Type controller, string action, bool registerReadPolicy = true)
    {
        var descriptor = new ControllerActionDescriptor
        {
            ActionName = action,
            ControllerName = controller.Name,
            ControllerTypeInfo = controller.GetTypeInfo(),
            MethodInfo = controller.GetMethod(action)!
        };
        var actions = Substitute.For<IActionDescriptorCollectionProvider>();
        actions.ActionDescriptors.Returns(new ActionDescriptorCollection([descriptor], 1));
        var discovered = new QueryPerformerProvider(
            actions,
            Substitute.For<IServiceProviderIsService>(),
            Substitute.For<IAuthorizationEvaluator>()).Performers.ToArray();
        var performers = Substitute.For<IQueryPerformerProviders>();
        performers.Performers.Returns(discovered);

        var anonymous = Substitute.For<IInstancesOf<IAnonymousEvaluator>>();
        anonymous.GetEnumerator().Returns(_ => new IAnonymousEvaluator[] { new AnonymousEvaluator(), new AspNetAnonymousEvaluator() }.AsEnumerable().GetEnumerator());
        var attributes = Substitute.For<IInstancesOf<IAuthorizationAttributeEvaluator>>();
        attributes.GetEnumerator().Returns(_ => new IAuthorizationAttributeEvaluator[] { new AuthorizationAttributeEvaluator(), new AspNetAuthorizationAttributeEvaluator() }.AsEnumerable().GetEnumerator());

        return new ServiceCollection()
            .AddSingleton(actions)
            .AddSingleton(performers)
            .AddSingleton(Substitute.For<ICommandHandlerProviders>())
            .AddAuthorization(options =>
            {
                options.AddPolicy("FilterReports", policy => policy.RequireAuthenticatedUser());
                options.AddPolicy("InheritedReports", policy => policy.RequireAuthenticatedUser());
                if (registerReadPolicy)
                {
                    options.AddPolicy("ReadReports", policy => policy.RequireAuthenticatedUser());
                }
            })
            .AddSingleton<IAuthorizationPolicyRuntime>(new AspNetAuthorizationPolicyRuntime(new ArcAuthorizationPolicyRuntime([])))
            .AddSingleton(new AuthorizationDeclarations(anonymous, attributes))
            .AddSingleton<IOperationAuthorizationSource, CommandAndQueryAuthorizationSource>()
            .AddSingleton<IOperationAuthorizationSource, ControllerCommandAuthorizationSource>()
            .AddSingleton<IAuthorizationManifest>(provider => new AuthorizationManifestProvider(provider.GetRequiredService<IServiceScopeFactory>(), [], () => [], () => []))
            .AddSingleton<AuthorizationConfigurationValidator>()
            .BuildServiceProvider();
    }

    [MvcAllowAnonymous]
    public class PublicReportsController : ControllerBase
    {
        [HttpPost]
        [MvcAuthorize]
        public void Create()
        {
        }

        [HttpGet]
        [MvcAuthorize(Policy = "ReadReports")]
        public string All() => "all";

        [HttpGet]
        [Roles("Auditor")]
        public string Audit() => "audit";

        [HttpGet]
        public string Preview() => "preview";
    }

    [MvcAllowAnonymous]
    public abstract class PublicReportCommands : ControllerBase
    {
        [HttpPost]
        [MvcAuthorize]
        public void Import()
        {
        }
    }

    [MvcAuthorize]
    public class InheritedPublicReportsController : PublicReportCommands;

    [MvcAuthorize]
    [MvcAuthorize(Policy = "EditReports")]
    public class ReportsController : ControllerBase
    {
        [HttpPost]
        [MvcAuthorize(Roles = "Editor")]
        public void Edit()
        {
        }

        [HttpPost]
        [MvcAllowAnonymous]
        [MvcAuthorize]
        public void Create()
        {
        }

        [HttpGet]
        [MvcAllowAnonymous]
        [MvcAuthorize(Policy = "ReadReports")]
        public string Open() => "open";
    }

    [MvcAllowAnonymous]
    public abstract class PublicArchiveQueries : ControllerBase
    {
        [HttpGet]
        public string Listed() => "listed";
    }

    [MvcAuthorize]
    public class GuardedArchiveController : PublicArchiveQueries;

    [MvcAuthorize(Roles = "Reviewer")]
    public class ReviewsController : ControllerBase
    {
        [HttpPost]
        [Roles("Drafter")]
        public void Approve()
        {
        }
    }

    public abstract class ReportQueries : ControllerBase
    {
        [HttpGet]
        [MvcAuthorize(Policy = "InheritedReports")]
        public string Inherited() => "inherited";
    }

    [MvcAuthorize(Policy = "ReadReports", Roles = "Reader")]
    public class FilteredReportsController : ReportQueries
    {
        [HttpGet]
        [MvcAuthorize(Policy = "FilterReports", Roles = "Filterer")]
        public string Filtered() => "filtered";

        [HttpGet]
        [Roles("Archivist")]
        public string Archived() => "archived";
    }
}
