// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Http;
using Cratis.Arc.Tenancy;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Transactions;
using Cratis.Execution;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope;

[Collection("UsesCurrentDirectory")]
public class when_after_commit_follows_a_scheme_selected_command : Specification
{
    CommandResult _result;

    async Task Because()
    {
        var availableTypes = Substitute.For<ITypes>();
        availableTypes.All.Returns([typeof(TenantCommand)]);
        var selected = Principal("tenant-B", "Special");
        var authentication = Substitute.For<IAuthenticationService>();
        authentication.AuthenticateAsync(Arg.Any<HttpContext>(), "Special")
            .Returns(Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(selected, "Special"))));
        var schemes = Substitute.For<IAuthenticationSchemeProvider>();
        schemes.GetSchemeAsync("Special")
            .Returns(Task.FromResult<AuthenticationScheme?>(new AuthenticationScheme("Special", "Special", typeof(IAuthenticationHandler))));

        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc(options => options.Tenancy.ResolverType = TenantResolverType.Claim);
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("TenantPolicy", policy => policy.AddAuthenticationSchemes("Special").RequireClaim("tenant_id", "tenant-B"));
        builder.Services.AddSingleton(authentication);
        builder.Services.AddSingleton(schemes);
        builder.Services.AddSingleton<ICommandKeys>(Substitute.For<ICommandKeys>());
        builder.Services.AddSingleton<IInstancesOf<ICommandContextValuesProvider>>(new KnownInstancesOf<ICommandContextValuesProvider>([]));
        builder.Services.AddSingleton<IInstancesOf<ICommandExecutionScope>>(
            new KnownInstancesOf<ICommandExecutionScope>([new TransactionalCommandScope()]));
        builder.Services.AddSingleton<ICommandHandlerProviders>(_ => new CommandHandlerProviders(
            new KnownInstancesOf<ICommandHandlerProvider>([new CommandHandlerProvider(availableTypes)])));
        var eventTypes = Substitute.For<IEventTypes>();
        eventTypes.HasFor(typeof(TenantBoundWorkRecorded)).Returns(true);
        builder.Services.AddSingleton(eventTypes).AddSingleton(Substitute.For<IEventSources>());
        var concurrency = Substitute.For<IConcurrencyScopeStrategies>();
        builder.Services.AddSingleton(concurrency);
        builder.Services.AddSingleton(Substitute.For<IEventStore>());
        builder.Services.AddScoped<IUnitOfWorkManager>(_ =>
        {
            var manager = Substitute.For<IUnitOfWorkManager>();
            manager.HasCurrent.Returns(false);
            manager.Begin(Arg.Any<CorrelationId>()).Returns(_ =>
            {
                var unit = Substitute.For<UnitOfWorkWithNamedTags>();
                unit.GetEvents().Returns([new object()]);
                return unit;
            });
            return manager;
        });
        builder.Services.AddScoped<IEventLog>(_ =>
        {
            var eventLog = Substitute.For<IEventLog>();
            eventLog.Id.Returns(EventSequenceId.Log);
            return eventLog;
        });

        await using var app = builder.Build();
        await using var requestScope = app.Services.CreateAsyncScope();
        var native = new DefaultHttpContext { RequestServices = requestScope.ServiceProvider, User = Principal("tenant-A", "Default") };
        var aspContextAccessor = app.Services.GetRequiredService<IHttpContextAccessor>();
        aspContextAccessor.HttpContext = native;
        var arcContextAccessor = app.Services.GetRequiredService<IHttpRequestContextAccessor>();
        arcContextAccessor.Current = new Cratis.Arc.AspNetCore.Http.AspNetCoreHttpRequestContext(native);
        try
        {
            AfterCommitTenant = null;
            _result = await app.Services.GetRequiredService<ICommandPipeline>().Execute(new TenantCommand());
        }
        finally
        {
            arcContextAccessor.Current = null;
            aspContextAccessor.HttpContext = null;
        }
    }

    [Fact] void should_succeed() => Assert.True(_result.IsSuccess, string.Join(Environment.NewLine, _result.ExceptionMessages));
    [Fact] void should_report_committed_facts() => _result.Recovery.CommitDisposition.ShouldEqual(CommandCommitDisposition.Committed);
    [Fact] void should_complete_after_commit() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Completed);
    [Fact] void should_run_after_commit_in_the_committing_tenant() => AfterCommitTenant.ShouldEqual("tenant-B");

    static ClaimsPrincipal Principal(string tenant, string scheme) => new(new ClaimsIdentity([new Claim("tenant_id", tenant)], scheme));

    public static string? AfterCommitTenant { get; set; }

    [Command]
    [Cratis.Arc.Authorization.Authorize(Policy = "TenantPolicy")]
    public record TenantCommand
    {
        public (TenantBoundWorkRecorded Event, RecordTenant Operation) Handle(ITenantIdAccessor tenants) =>
            (new(tenants.Current.Value), new());
    }

    [EventType("5b0c7c1e-2f3a-4e0b-9a43-7d2f4c8e1a90")]
    public record TenantBoundWorkRecorded(string Tenant);

    public record RecordTenant : ICommandOperation
    {
        public void Execute()
        {
        }

        public void AfterCommit(ITenantIdAccessor tenants) => AfterCommitTenant = tenants.Current.Value;
    }
}
