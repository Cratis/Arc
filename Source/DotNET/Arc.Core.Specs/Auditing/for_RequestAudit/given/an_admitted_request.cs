// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Security.Claims;
using Cratis.Arc.Http;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Auditing.for_RequestAudit.given;

public class an_admitted_request : Specification
{
    protected IHttpRequestContext _request;
    protected IAudit _audit;
    protected List<AuditRecord> _recorded;
    protected Activity _activity;
    protected TenantIdAccessor _tenants;

    /// <summary>
    /// Runs work in a request whose tenant is already known, the way the tenancy pipeline leaves it.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <returns>A task for continuation.</returns>
    protected async Task InTenant(Func<Task> work)
    {
        using var scope = _tenants.Begin(new TenantId("acme"));
        await work();
    }

    void Establish()
    {
        _recorded = [];
        _audit = Substitute.For<IAudit>();
        _audit.Record(Arg.Do<AuditRecord>(_recorded.Add)).Returns(ValueTask.CompletedTask);
        _tenants = new TenantIdAccessor(Substitute.For<ITenantIdResolver>());
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IAudit)).Returns(_audit);
        services.GetService(typeof(ITenantIdAccessor)).Returns(_tenants);
        _request = Substitute.For<IHttpRequestContext>();
        _request.RequestServices.Returns(services);
        _request.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "specs")));
        _activity = new Activity("request").Start();
    }

    void Destroy() => _activity.Dispose();
}
