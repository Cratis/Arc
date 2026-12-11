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

    void Establish()
    {
        _recorded = [];
        _audit = Substitute.For<IAudit>();
        _audit.Record(Arg.Do<AuditRecord>(_recorded.Add)).Returns(ValueTask.CompletedTask);
        var tenant = Substitute.For<ITenantIdAccessor>();
        tenant.Current.Returns(new TenantId("acme"));
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IAudit)).Returns(_audit);
        services.GetService(typeof(ITenantIdAccessor)).Returns(tenant);
        _request = Substitute.For<IHttpRequestContext>();
        _request.RequestServices.Returns(services);
        _request.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "specs")));
        _activity = new Activity("request").Start();
    }

    void Destroy() => _activity.Dispose();
}
